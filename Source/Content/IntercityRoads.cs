using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Systems.Logic;
using Cultiway.Content.Railways;
using Cultiway.Utils;
using Newtonsoft.Json;

namespace Cultiway.Content;

/// <summary>官道和马车共用选线。先走现成道路，新铺路段按沿途地形和旧路共同选线。</summary>
internal static class IntercityRoads
{
    /// <summary>两村之间实际建成的官道中心线，随发起城市保存。</summary>
    private const string SaveKey = "cw.content.city.official_road";
    /// <summary>按村庄编号缓存官道两端和连续地格。</summary>
    private static readonly Dictionary<long, Corridor> corridors = new();
    /// <summary>选线时用于优先通行官道的地格编号。</summary>
    private static readonly HashSet<int> marked = new();
    /// <summary>缓存所属的存档。</summary>
    private static MapStats map;
    /// <summary>城市列表有增减时，再核对保存的路线及两端城市。</summary>
    private static int cityVersion;

    /// <summary>一条村际官道的目的地与沿线地格。</summary>
    internal sealed class Corridor
    {
        /// <summary>官道的另一端城市。</summary>
        public long Destination;
        /// <summary>实际车道顺序。</summary>
        public int[] Tiles;
    }

    /// <summary>换地图时重新读取真实路线；老存档没有标记时，仍可沿现成路面选线。</summary>
    private static void Bind()
    {
        if (map == World.world.map_stats && cityVersion == World.world.cities.version) return;
        map = World.world.map_stats;
        cityVersion = World.world.cities.version;
        corridors.Clear();
        marked.Clear();
        foreach (var city in World.world.cities)
        {
            city.data.get(SaveKey, out string json, null);
            if (string.IsNullOrEmpty(json)) continue;
            var route = JsonConvert.DeserializeObject<Corridor>(json);
            if (route?.Tiles == null || route.Tiles.Length < 2 || World.world.cities.get(route.Destination) == null ||
                route.Tiles.Any(id => id < 0 || id >= World.world.tiles_list.Length)) continue;
            corridors[city.id] = route;
            marked.UnionWith(route.Tiles);
        }
    }

    /// <summary>记录完工的官道，通知旧商路在下一次发车前检查新路。</summary>
    /// <param name="city">保存线路的城市。</param>
    /// <param name="other">另一端城市。</param>
    /// <param name="path">已核实连通的中心格。</param>
    /// <param name="discovered">通过地面发现的旧官道，仅在缺少记录时补记。</param>
    internal static void Remember(City city, City other, List<WorldTile> path, bool discovered = false)
    {
        Bind();
        if (path.Count < 2 || corridors.TryGetValue(city.id, out var old) &&
            (discovered || old.Destination == other.id && old.Tiles.SequenceEqual(path.Select(t => t.tile_id)))) return;
        var route = new Corridor { Destination = other.id, Tiles = path.Select(t => t.tile_id).ToArray() };
        corridors[city.id] = route;
        city.data.set(SaveKey, JsonConvert.SerializeObject(route));
        if (old != null) { marked.Clear(); foreach (var item in corridors.Values) marked.UnionWith(item.Tiles); }
        else marked.UnionWith(route.Tiles);
        WagonTransportSystem.OfficialRoadChanged();
    }

    /// <summary>给铺装系统提供有明确起终点的官道。</summary>
    internal static IEnumerable<(City from, City to, int[] tiles)> OfficialRoutes()
    {
        Bind();
        foreach (var route in WagonTransportSystem.TradeRoutes(local: true)) yield return route;
        foreach (var pair in corridors.ToArray())
            if (World.world.cities.get(pair.Key) is { } from && World.world.cities.get(pair.Value.Destination) is { } to)
                yield return (from, to, pair.Value.Tiles);
    }

    /// <summary>已登记官道仍承担村际运输，街道回收时保留这段。</summary>
    /// <param name="tile">准备回收的路格。</param>
    internal static bool MaintainsRoad(WorldTile tile)
    {
        Bind();
        return marked.Contains(tile.tile_id);
    }

    /// <summary>优先使用已连通的道路。缺口和新线一并考虑沿途地形，避免只按新铺格数拉直。</summary>
    /// <param name="start">实际起点。</param>
    /// <param name="end">实际终点。</param>
    /// <param name="result">从起点到终点逐格相邻的路线。</param>
    /// <param name="allowed">本次通行权、地形和两端建筑的限制。</param>
    internal static IEnumerable Plan(WorldTile start, WorldTile end, List<WorldTile> result, Func<WorldTile, bool> allowed)
    {
        result.Clear();
        if (start == null || end == null || !allowed(start) || !allowed(end) ||
            start.region?.island == null || end.region?.island == null) yield break;
        Bind();
        var reuse = new List<WorldTile>();
        bool anyRoad = TopTileLibrary.road.hashset.Count != 0 || TopTileTypes.BrickRoad.hashset.Count != 0 ||
                       TopTileTypes.BrickRoadShoulder.hashset.Count != 0 ||
                       TopTileTypes.AsphaltRoadJunction.hashset.Count != 0 ||
                       TopTileTypes.AsphaltRoadHorizontal.hashset.Count != 0 || TopTileTypes.AsphaltRoadVertical.hashset.Count != 0;
        if (anyRoad && (RoadConstruction.IsRoad(start) || start.neighbours.Any(RoadConstruction.IsRoad)) &&
            (RoadConstruction.IsRoad(end) || end.neighbours.Any(RoadConstruction.IsRoad)))
        {
            foreach (var step in FindReuse(start, end, reuse, allowed, 0)) yield return step;
            if (reuse.Count > 0) { result.AddRange(reuse); yield break; }
        }

        foreach (var step in ElevationRoutePlanner.Plan(start, end, result, allowed, 3, splitAcrossFrames: true,
                     canStep: RoadBridge.CanStep, roadCost: RoadCost)) yield return step;
        // 仅在地形选线未接通时，保留原有的逐格补路方案。
        if (result.Count == 0 && anyRoad)
            foreach (var step in FindReuse(start, end, result, allowed, int.MaxValue)) yield return step;
    }

    /// <summary>以一格现成官道为基准。允许适当绕行，路窄时仍可穿林、过田或架桥。</summary>
    /// <param name="tile">已通过施工和通行权检查的地块。</param>
    private static double RoadCost(WorldTile tile)
    {
        if (ExistingLane(tile))
        {
            if (marked.Contains(tile.tile_id)) return 1;
            return CitySurfaceSystem.IsCenter(tile) ? 1.05 : 1.25;
        }
        if (tile.main_type.liquid) return 4;
        if (tile.Type.farm_field) return 6;
        if (tile.building != null) return tile.building.asset.flora ? 2.1 : 12;
        return 1.6;
    }

    /// <summary>道口无需补路。能否实际通行仍由各自的选线条件决定。</summary>
    /// <param name="tile">候选路段。</param>
    private static bool ExistingLane(WorldTile tile) => RoadConstruction.IsRoad(tile) || RailwayCrossing.IsDeck(tile);

    /// <summary>按新铺格数、偏离已登记官道的格数、行驶距离排序；地形和通行权始终逐格检查。</summary>
    /// <param name="start">路线起点。</param>
    /// <param name="end">路线终点。</param>
    /// <param name="result">接收连续车道的地格列表。</param>
    /// <param name="allowed">通行及施工条件。</param>
    /// <param name="maxMissing">允许补铺的格数。</param>
    private static IEnumerable FindReuse(WorldTile start, WorldTile end, List<WorldTile> result,
        Func<WorldTile, bool> allowed, int maxMissing)
    {
        result.Clear();
        var order = Comparer<(WorldTile tile, int fresh, int local, int distance, int estimate)>.Create((a, b) =>
        {
            int score = a.fresh.CompareTo(b.fresh);
            if (score == 0) score = a.local.CompareTo(b.local);
            if (score == 0) score = a.estimate.CompareTo(b.estimate);
            return score != 0 ? score : b.distance.CompareTo(a.distance);
        });
        var open = new PriorityQueuePreview<(WorldTile tile, int fresh, int local, int distance, int estimate)>(128, order);
        var best = new Dictionary<WorldTile, (int fresh, int local, int distance, WorldTile prev)> { [start] = (0, 0, 0, null) };
        open.Enqueue((start, 0, 0, 0, 0));
        int work = 0;
        while (open.Count > 0)
        {
            if (++work % 256 == 0) yield return null;
            var p = open.Dequeue();
            var saved = best[p.tile];
            if (saved.fresh != p.fresh || saved.local != p.local || saved.distance != p.distance) continue;
            if (p.tile == end)
            {
                for (var t = end; t != null; t = best[t].prev) result.Add(t);
                result.Reverse();
                if (!result.All(allowed) || result.Count(t => t != start && t != end && !ExistingLane(t)) > maxMissing) result.Clear();
                yield break;
            }
            foreach (var next in p.tile.neighbours)
            {
                if (!RoadBridge.CanStep(p.tile, next)) continue;
                bool road = ExistingLane(next);
                int fresh = p.fresh + (road || next == end ? 0 : 1);
                if (fresh > maxMissing) continue;
                int local = p.local + (marked.Count != 0 && !marked.Contains(next.tile_id) ? 1 : 0);
                // 马车可以穿过路肩接入官道，直行优先留在路心。
                int distance = p.distance + (road && !CitySurfaceSystem.IsCenter(next) ? 2 : 1);
                if (best.TryGetValue(next, out var prior) &&
                    (prior.fresh, prior.local, prior.distance).CompareTo((fresh, local, distance)) <= 0) continue;
                if (!allowed(next)) continue;
                best[next] = (fresh, local, distance, p.tile);
                open.Enqueue((next, fresh, local, distance, distance + Math.Abs(next.x - end.x) + Math.Abs(next.y - end.y)));
            }
        }
    }
}
