using System;
using Cultiway.Content.Autonomy;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.Railways;

namespace Cultiway.Content.VillageDuties;

/// <summary>利用原版蜂巢、蜜蜂和花朵生产蜂蜜。蜂群与采收状态归原版管理。</summary>
internal static class VillageApiary
{
    /// <summary>原版会被蜜蜂访问的各地花种。</summary>
    private static readonly string[] Flowers = { "flower", "jungle_flower", "wasteland_flower", "flame_flower" };

    /// <summary>从分工到实际采收都要有接收蜂蜜的货位。</summary>
    private static bool CanDeliver(City city) => city != null && city.hasStorageBuilding() &&
        city.hasSpaceForResourceInStockpile(ResourceLibrary.honey);

    /// <summary>清点成熟蜂巢，缺蜂或需要建巢时只额外安排一个人。</summary>
    /// <param name="city">原版村庄。</param>
    internal static int Jobs(City city)
    {
        if (!CanDeliver(city)) return 0;
        int ready = 0, total = 0;
        bool maintenance = false;
        foreach (var zone in city.zones)
        {
            var hives = zone.getHashset(BuildingList.Hives);
            if (hives == null) continue;
            foreach (var hive in hives)
            {
                if (!Usable(hive, city)) continue;
                total++;
                if (hive.hasResourcesToCollect()) ready++;
                else if (!maintenance && ready == 0 && NeedsCare(city, hive)) maintenance = true;
            }
        }
        if (ready > 0) return ready;
        return maintenance || CanExpand(city, total) && FindSite(city, null) != null ? 1 : 0;
    }

    /// <summary>只统计本村仍在使用的原版蜂巢。</summary>
    private static bool Usable(Building hive, City city) => hive?.component_beehive != null &&
        hive.isUsable() && !hive.isAbandoned() && hive.current_tile?.zone?.city == city;

    /// <summary>每八十人多养一群，最多四群。新巢需两份未预订的木材。</summary>
    private static bool CanExpand(City city, int total) =>
        total < Math.Min(4, 1 + PopulationRegister.Residents(city) / 80) && SettlementStock.CanBuild(city, 2, 0);

    /// <summary>只使用未被建筑、田地、道路及铁路占用的安全地块。</summary>
    private static bool Free(WorldTile tile, City city) => tile?.zone?.city == city && tile.Type.ground &&
        !tile.Type.liquid && !tile.Type.block && !tile.Type.wall && !tile.Type.damage_units &&
        !tile.Type.road && !tile.Type.farm_field && !tile.isTemporaryFrozen() && !tile.isOnFire() &&
        !tile.hasBuilding() && !RailTrackRoutePlanner.IsReservedForTrack(tile) && !FamilyFarmService.IsReserved(tile);

    /// <summary>原版蜂巢允许覆盖建筑，人工养蜂须逐格检查整个占地。</summary>
    private static bool Site(City city, WorldTile tile)
    {
        var asset = AssetManager.buildings.get("beehive");
        var area = asset.fundament;
        for (int x = -area.left; x <= area.right; x++)
        for (int y = -area.bottom; y <= area.top; y++)
            if (!Free(World.world.GetTile(tile.x + x, tile.y + y), city)) return false;
        return World.world.buildings.canBuildFrom(tile, asset, null) && Nectar(city, tile, false);
    }

    /// <summary>优先利用现有花朵，缺少时在巢边补种适合当地的花种。</summary>
    private static bool Nectar(City city, WorldTile center, bool plant, bool existingOnly = false)
    {
        int flowers = 0;
        for (int x = -4; x <= 4; x++)
        for (int y = -4; y <= 4; y++)
        {
            var tile = World.world.GetTile(center.x + x, center.y + y);
            if (tile?.zone?.city != city || Math.Max(Math.Abs(x), Math.Abs(y)) < 2) continue;
            if (tile.building?.asset.type == "type_flower" && tile.building.isUsable())
            {
                if (!plant || ++flowers >= 3) return true;
                continue;
            }
            if (existingOnly || !Free(tile, city) || !tile.canGrow()) continue;
            foreach (string id in Flowers)
            {
                var flower = AssetManager.buildings.get(id);
                if (!flower.isOverlaysBiomeTags(tile.Type) || !World.world.buildings.canBuildFrom(tile, flower, null)) continue;
                if (!plant) return true;
                if (World.world.buildings.addBuilding(flower, tile, pCheckForBuild: true) != null && ++flowers >= 3) return true;
                break;
            }
        }
        return flowers > 0;
    }

    private static bool NeedsCare(City city, Building hive) =>
        (!hive.hasResidents() || !Nectar(city, hive.current_tile, false, true)) &&
        Nectar(city, hive.current_tile, false);

    /// <summary>派工与出发时按同一天的顺序抽查至多 32 格，不保留跨世界的地块引用。</summary>
    private static WorldTile FindSite(City city, WorldTile from)
    {
        if (city.zones.Count == 0) return null;
        var sample = new System.Random(unchecked((int)city.id * 397 ^ (int)Core.WorldCalendar.Today));
        for (int i = 0; i < 32; i++)
        {
            var tiles = city.zones[sample.Next(city.zones.Count)].tiles;
            var tile = tiles[sample.Next(tiles.Length)];
            if (tile != null && !tile.isTargeted() && (from == null || tile.isSameIsland(from)) && Site(city, tile))
                return tile;
        }
        return null;
    }

    /// <summary>先采成熟蜂蜜，再补空巢，最后才考虑在本岛新建。</summary>
    /// <param name="worker">领取原版采蜜任务的居民。</param>
    internal static WorldTile Choose(Actor worker)
    {
        var city = worker.city;
        if (!CanDeliver(city)) return null;
        Building ready = null, empty = null;
        int total = 0;
        foreach (var zone in city.zones)
        {
            var hives = zone.getHashset(BuildingList.Hives);
            if (hives == null) continue;
            foreach (var hive in hives)
            {
                if (!Usable(hive, city)) continue;
                total++;
                var tile = hive.current_tile;
                if (tile.isTargeted() || !tile.isSameIsland(worker.current_tile)) continue;
                if (hive.hasResourcesToCollect())
                {
                    if (ready == null || Toolbox.SquaredDistTile(worker.current_tile, tile) <
                        Toolbox.SquaredDistTile(worker.current_tile, ready.current_tile)) ready = hive;
                }
                else if (empty == null && NeedsCare(city, hive)) empty = hive;
            }
        }
        worker.beh_building_target = ready ?? empty;
        if (worker.beh_building_target != null) return worker.beh_building_target.current_tile;
        return CanExpand(city, total) ? FindSite(city, worker.current_tile) : null;
    }

    /// <summary>只收取仍在本村、工人够得到且已经成熟的蜂蜜。</summary>
    internal static bool Ready(Actor worker) => CanDeliver(worker.city) && Usable(worker.beh_building_target, worker.city) &&
        worker.beh_building_target.current_tile == worker.beh_tile_target &&
        Toolbox.SquaredDistTile(worker.current_tile, worker.beh_tile_target) <= 2 &&
        worker.beh_building_target.hasResourcesToCollect();

    /// <summary>到场重新检查原件和用地。只有成熟蜂巢才可继续原版采收。</summary>
    /// <param name="worker">已走到蜂巢或预定空地的村民。</param>
    internal static bool Tend(Actor worker)
    {
        var city = worker.city;
        var tile = worker.beh_tile_target;
        if (city == null || tile?.zone?.city != city || Toolbox.SquaredDistTile(worker.current_tile, tile) > 2 ||
            !CanDeliver(city)) return false;
        var hive = worker.beh_building_target;
        if (hive != null)
        {
            if (!Usable(hive, city) || hive.current_tile != tile) return false;
            if (hive.hasResourcesToCollect()) return true;
            if (hive.hasResidents() && !NeedsCare(city, hive)) return false;
        }
        else
        {
            int total = 0;
            foreach (var zone in city.zones) total += zone.countBuildingsType(BuildingList.Hives);
            if (!CanExpand(city, total) || !Site(city, tile)) return false;
            hive = SettlementStock.Construct(city, tile, AssetManager.buildings.get("beehive"), 2, 0, checkSite: true);
            if (hive == null) return false;
        }
        if (!Nectar(city, tile, true) || hive.hasResidents()) return false;
        for (int i = 0; i < Math.Min(3, hive.asset.housing_slots); i++)
        {
            var bee = World.world.units.spawnNewUnit("bee", tile, pSpawnHeight: 0f);
            if (bee == null) break;
            bee.setHomeBuilding(hive);
        }
        return false;
    }
}
