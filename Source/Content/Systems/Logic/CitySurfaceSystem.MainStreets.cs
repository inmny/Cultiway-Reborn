using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Railways;

namespace Cultiway.Content.Systems.Logic;

internal sealed partial class CitySurfaceSystem
{
    /// <summary>用同样的规则确认尚未铺砖的主路，供扩建检查。</summary>
    /// <param name="city">准备升级建筑的城市。</param>
    internal static HashSet<WorldTile> GetMainStreets(City city)
    {
        var streets = new HashSet<WorldTile>();
        var hall = FindCompletedHall(city);
        if (hall != null)
            foreach (var _ in SelectMainStreets(city, hall, streets)) { }
        return streets;
    }

    /// <summary>以大厅为起点，只选通向公共设施和两个对外出口的既有街道，共线段只铺一次。</summary>
    /// <param name="city">拥有三级或四级大厅的城市。</param>
    /// <param name="hall">本次选线的已完工大厅。</param>
    /// <param name="selected">全图已选的主车道。</param>
    private static IEnumerable SelectMainStreets(City city, Building hall, HashSet<WorldTile> selected)
    {
        var root = FrontRoad(hall, city, null);
        if (root == null) yield break;

        var previous = new Dictionary<WorldTile, WorldTile> { [root] = null };
        var open = new Queue<WorldTile>();
        var exits = new List<WorldTile>();
        open.Enqueue(root);
        int count = 0;
        while (open.Count != 0 && city.isAlive())
        {
            var tile = open.Dequeue();
            bool exit = false;
            foreach (var next in tile.neighbours)
            {
                if (!IsCenter(next) || !RoadBridge.CanStep(tile, next) ||
                    !RoadBridge.IsDeck(next) && !RoadConstruction.CanLay(next)) continue;
                if (next.zone.city != city) { exit = true; continue; }
                if (previous.ContainsKey(next)) continue;
                previous[next] = tile;
                open.Enqueue(next);
            }
            if (exit && Math.Abs(tile.x-root.x) + Math.Abs(tile.y-root.y) >= 8) exits.Add(tile);
            if (++count % 256 == 0) yield return null;
        }
        if (!city.isAlive()) yield break;

        // 同类设施共用一条主街，多座普通住宅不会给主干增加分支。
        foreach (string type in new[] { "type_bonfire", "type_market", "type_barracks", "type_docks", Buildings.TrainStation.type })
        {
            var facilities = city.getBuildingListOfType(type);
            if (facilities == null) continue;
            foreach (var building in facilities.Where(b => b.isUsable()).OrderBy(b => Toolbox.SquaredDistTile(root, b.current_tile)))
            {
                var end = FrontRoad(building, city, previous);
                if (end == null || end == root) continue;
                Select(end);
                break;
            }
        }
        if (exits.Count == 0) yield break;
        var first = exits.OrderByDescending(t => Toolbox.SquaredDistTile(root, t)).First();
        Select(first);
        var opposite = exits.Where(t => (long)(t.x-root.x)*(first.x-root.x) + (long)(t.y-root.y)*(first.y-root.y) < 0)
            .OrderByDescending(t => Toolbox.SquaredDistTile(first, t)).FirstOrDefault();
        if (opposite != null) Select(opposite);

        void Select(WorldTile end)
        {
            for (var t = end; t != null; t = previous[t]) selected.Add(t);
        }
    }

    /// <summary>找从实际地基四边步行可达的最近车道，公共设施只接入大厅所在的路网。</summary>
    private static WorldTile FrontRoad(Building building, City city, Dictionary<WorldTile, WorldTile> network)
    {
        var seen = new HashSet<WorldTile>();
        var open = new Queue<WorldTile>();
        foreach (var (access, _) in RoadConstruction.Frontages(building)) Add(access);
        for (int distance = 1; distance <= 4 && open.Count != 0; distance++)
        {
            int count = open.Count;
            while (count-- > 0)
            {
                var tile = open.Dequeue();
                if (IsCenter(tile) && (network == null || network.ContainsKey(tile))) return tile;
                if (distance < 4) foreach (var next in tile.neighbours) Add(next);
            }
        }
        return null;

        void Add(WorldTile tile)
        {
            if (tile?.zone.city != city || !RailTrackRoutePlanner.IsSafeGround(tile) ||
                tile.building != null && !tile.building.asset.flora || !seen.Add(tile)) return;
            open.Enqueue(tile);
        }
    }
}
