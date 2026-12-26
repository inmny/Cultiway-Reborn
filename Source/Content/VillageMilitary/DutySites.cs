using System.Collections.Generic;
using Cultiway.Content.Railways;
using Cultiway.Content.Systems.Logic;

namespace Cultiway.Content.VillageMilitary;

/// <summary>按村庄共用一份军营、门岗和巡逻地点，换班时分散到不同位置。</summary>
internal sealed class DutySites
{
    /// <summary>可以操练和休整的军营。</summary>
    private readonly List<WorldTile> camps = new();
    /// <summary>哨塔和城墙开口处的道路。</summary>
    private readonly List<WorldTile> posts = new();
    /// <summary>城墙和村庄外围。</summary>
    private readonly List<WorldTile> perimeter = new();
    /// <summary>本村小队轮流借用的短程巡逻搜索队列，只在换点时使用。</summary>
    private readonly Queue<(WorldTile tile, int steps)> pending = new();
    /// <summary>本次已经检查过的地格，避免绕圈重复搜索。</summary>
    private readonly HashSet<int> visited = new();
    /// <summary>下次需要重新检查建筑和城墙的模拟时刻。</summary>
    private double refreshAt;
    /// <summary>分别轮流分配驻守和巡逻任务。</summary>
    private int guardIndex, patrolIndex;

    /// <summary>只在首次派班或缓存到期时检查一次全村，记录地点时不改变道路和城墙。</summary>
    /// <param name="city">正在安排勤务的村庄。</param>
    private void Refresh(City city)
    {
        double now = World.world.getCurWorldTime();
        if (now < refreshAt) return;
        refreshAt = now + 20;
        camps.Clear();
        posts.Clear();
        perimeter.Clear();
        foreach (var building in city.buildings)
        {
            if (building.asset.type is not ("type_barracks" or "type_watch_tower") ||
                !building.isUsable() || building.isUnderConstruction() || building.isAbandoned()) continue;
            (building.asset.type == "type_barracks" ? camps : posts).Add(building.current_tile);
        }
        var tiles = World.world.tiles_list;
        int count = 0;
        foreach (int id in Plots.GetWallFootprint(city))
        {
            if ((uint)id >= (uint)tiles.Length) continue;
            var wall = tiles[id];
            if (wall.zone?.city != city || wall.top_type?.wall != true) continue;
            if (count++ % 8 == 0) perimeter.Add(wall);
            foreach (var tile in wall.neighbours)
                if (tile.zone?.city == city && CitySurfaceSystem.IsCenter(tile) && !posts.Contains(tile))
                    posts.Add(tile);
        }
        foreach (var zone in city.border_zones) perimeter.Add(zone.centerTile);
    }

    /// <summary>操练就近回营，驻守优先选门岗，巡逻轮流覆盖门岗和外围。</summary>
    /// <param name="city">小队所属村庄。</param>
    /// <param name="squad">待分配任务的小队。</param>
    /// <param name="leader">本次带队者。</param>
    internal WorldTile Select(City city, VillageSquad squad, Actor leader)
    {
        var here = leader.current_tile;
        var state = VillageMilitaryService.FindCachedState(city.id);
        if (state?.DistrictArmy == true)
        {
            foreach (var entry in state.Districts.Guards)
            {
                if (entry.Value != squad.Id || state.Districts.Get(entry.Key) is not { } village) continue;
                var grid = World.world.zone_calculator;
                int index = squad.Routine == 1 ? patrolIndex++ % village.Parts.Count : -1;
                var zone = grid.getZoneByID(index < 0 ? village.Center : village.Parts[index]);
                foreach (var tile in zone.tiles)
                    if (CanStand(city, tile, here) && InGuardArea(city, squad, tile)) return tile;
            }
        }
        Refresh(city);
        WorldTile camp = null;
        foreach (var site in camps)
            if (site.isSameIsland(here) && (camp == null ||
                Toolbox.SquaredDistTile(site, here) < Toolbox.SquaredDistTile(camp, here))) camp = site;
        if (squad.Routine == 0 && camp == null) squad.Routine = 2;
        if (squad.Routine == 1)
        {
            int index = patrolIndex++;
            var first = index % 2 == 0 ? perimeter : posts;
            var second = first == posts ? perimeter : posts;
            var patrol = Pick(first, index / 2) ?? Pick(second, index / 2);
            if (patrol != null) return patrol;
        }
        if (squad.Routine == 2 && Pick(posts, guardIndex++) is { } guard) return guard;
        return Near(city, camp ?? city.getTile(), here, 8) ?? here;

        WorldTile Pick(List<WorldTile> sites, int start)
        {
            for (int i = 0; i < sites.Count && i < 8; i++)
            {
                var tile = Near(city, sites[(start + i) % sites.Count], here, 4);
                if (tile != null) return tile;
            }
            return null;
        }
    }

    /// <summary>从队长脚下沿可走地面找下一站，优先顺着城墙、道路和边境前进。</summary>
    /// <param name="city">本次巡逻所属村庄。</param>
    /// <param name="here">队长实际站立的位置。</param>
    /// <param name="stops">本班已到过的岗点，首站决定巡区。</param>
    internal WorldTile NextPatrol(City city, WorldTile here, List<WorldTile> stops)
    {
        // 只检查八步内连通的地格，不穿墙选点，也不在每次行动更新时重新寻路。
        pending.Clear();
        visited.Clear();
        pending.Enqueue((here, 0));
        visited.Add(here.tile_id);
        WorldTile best = null;
        int bestScore = int.MinValue;
        while (pending.Count > 0)
        {
            var (tile, steps) = pending.Dequeue();
            if (steps < 8)
                foreach (var next in tile.neighbours)
                    if (visited.Add(next.tile_id) && CanStand(city, next, here))
                        pending.Enqueue((next, steps + 1));

            // 不贴着旧岗点折返，也不让一班巡逻逐步偏离原来的防区。
            int distance = Toolbox.SquaredDistTile(tile, here);
            if (distance < 25 || Toolbox.SquaredDistTile(tile, stops[0]) > 18 * 18) continue;
            bool recent = false;
            foreach (var stop in stops)
                if (Toolbox.SquaredDistTile(tile, stop) < 25) { recent = true; break; }
            if (recent) continue;

            // 在同类地形上优先延续上段方向，转弯处仍能沿墙或沿路继续。
            int score = distance - steps;
            if (stops.Count > 1)
            {
                var previous = stops[stops.Count - 2];
                score += (here.x - previous.x) * (tile.x - here.x) + (here.y - previous.y) * (tile.y - here.y);
            }
            // 巡区内没有下一段道路、城墙或边境时留在原岗，不向村内空地漫游。
            int priority = city.border_zones.Contains(tile.zone) ? 60 : 0;
            if (CitySurfaceSystem.IsCenter(tile)) priority += 100;
            foreach (var side in tile.neighbours)
                if (side.top_type?.wall == true || side.zone?.city != city) { priority += 100; break; }
            if (priority == 0) continue;
            score += priority;
            if (score <= bestScore) continue;
            best = tile;
            bestScore = score;
        }
        return best;
    }

    /// <summary>地方巡逻只在本队的守区内续选下一站。</summary>
    internal static bool InGuardArea(City city, VillageSquad team, WorldTile tile)
    {
        var data = VillageMilitaryService.FindCachedState(city.id);
        return data?.DistrictArmy != true || data.Local.Owners.TryGetValue(tile.zone.id, out var v) &&
            data.Districts.Guards.TryGetValue(v.Id, out int id) && id == team.Id;
    }

    /// <summary>执勤点必须在本村同岛的安全地面，避开城墙、铁轨和建筑。</summary>
    /// <param name="city">负责该地点的村庄。</param>
    /// <param name="tile">候选地格。</param>
    /// <param name="here">带队者当前所在位置。</param>
    private static bool CanStand(City city, WorldTile tile, WorldTile here) =>
        tile?.zone?.city == city && tile.top_type != TopTileTypes.TrainTrack && tile.top_type?.wall != true &&
        RailTrackRoutePlanner.IsSafeGround(tile) && tile.isSameIsland(here) &&
        (tile.building == null || tile.building.asset.flora);

    /// <summary>在指定中心附近选择安全的执勤点。</summary>
    /// <param name="city">负责该地点的村庄。</param>
    /// <param name="center">执勤区域中心。</param>
    /// <param name="here">带队者当前所在位置。</param>
    /// <param name="radius">可接受的横纵偏移格数。</param>
    private static WorldTile Near(City city, WorldTile center, WorldTile here, int radius)
    {
        if (center == null) return null;
        for (int i = 0; i < 16; i++)
        {
            var tile = World.world.GetTile(center.x + Randy.randomInt(-radius, radius + 1),
                center.y + Randy.randomInt(-radius, radius + 1));
            if (CanStand(city, tile, here)) return tile;
        }
        return null;
    }
}
