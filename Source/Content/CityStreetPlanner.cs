using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Railways;
using Cultiway.Content.Systems.Logic;
using Cultiway.Utils;

namespace Cultiway.Content;

/// <summary>找两栋建筑可以共用的现有街道，必要时为路网补上短段。</summary>
internal static class CityStreetPlanner
{
    /// <summary>从建筑地基外步行接入街道的最远距离。</summary>
    private const int WalkingDistance = 4;
    /// <summary>一次街道工程最多补铺的格数。</summary>
    internal const int MaximumRoadSteps = 19;

    /// <summary>能正常通行、登记并连接道路的建筑。</summary>
    /// <param name="building">正在检查的建筑。</param>
    internal static bool CanServe(Building building) => building?.asset?.build_road_to == true &&
        building.isUsable() && !building.isOnRemove() && !building.isRuin() &&
        building.current_tile?.zone?.city is { } city && city.isAlive() &&
        building.current_tile.region?.island != null && !building.current_tile.Type.liquid;

    /// <summary>各类桥梁按桥面通行，普通道路的底层变成水域时断开。</summary>
    /// <param name="tile">准备经过的路格。</param>
    internal static bool IsPassableRoad(WorldTile tile) => RoadConstruction.IsRoad(tile) &&
        tile.Type?.road == true && CanWalk(tile);

    /// <summary>读取建筑门外四格内的可达地面，包括用来复查入口的非道路格。</summary>
    /// <param name="building">步行起点建筑。</param>
    /// <param name="city">管理街道的村庄。</param>
    /// <param name="blocked">准备被新建筑占用的地格。</param>
    internal static HashSet<WorldTile> Approaches(Building building, City city, Predicate<WorldTile> blocked = null)
    {
        var seen = new HashSet<WorldTile>();
        var open = new Queue<WorldTile>();
        foreach (var (access, _) in RoadConstruction.Frontages(building))
            if (!RoadBridge.IsDeck(access)) Add(access);
        for (int distance = 1; distance < WalkingDistance && open.Count != 0; distance++)
        {
            int count = open.Count;
            while (count-- > 0)
            {
                var current = open.Dequeue();
                foreach (var tile in current.neighbours) Add(tile, current);
            }
        }
        return seen;

        void Add(WorldTile tile, WorldTile previous = null)
        {
            if (InTownOrOutside(tile, city) && CanWalk(tile) && blocked?.Invoke(tile) != true &&
                (previous == null || RoadBridge.CanStep(previous, tile)) && seen.Add(tile))
                open.Enqueue(tile);
        }
    }

    /// <summary>普通街巷最多抵消两格路程，避免远处的街道压过村中心空地。</summary>
    internal const int LocalStreetBonus = 2;
    /// <summary>贴近官道、商路的地基按离中心多四格比较，缺地时仍能选用。</summary>
    private const int IntercityRoadPenalty = 4;

    /// <summary>检查地基四边能步行接入的道路，路口同时临街和临城际道路时按城际道路处理。</summary>
    /// <param name="anchor">候选房屋的中心格。</param>
    /// <param name="footprint">候选房屋的地基。</param>
    /// <param name="city">正在选址的村庄。</param>
    /// <returns>选址时加到中心距离上的格数。</returns>
    internal static int HouseRoadAdjustment(WorldTile anchor, BuildingFundament footprint, City city)
    {
        bool nearStreet = false;
        foreach (var (access, street) in RoadConstruction.Frontages(anchor, footprint))
        {
            if (!InTownOrOutside(access, city) || !CanWalk(access)) continue;
            if (IsPassableRoad(access))
            {
                if (IsIntercityFrontage(access)) return IntercityRoadPenalty;
                nearStreet = true;
            }
            if (!InTownOrOutside(street, city) || !IsPassableRoad(street)) continue;
            if (IsIntercityFrontage(street)) return IntercityRoadPenalty;
            nearStreet = true;
        }
        return nearStreet ? -LocalStreetBonus : 0;
    }

    /// <summary>官道和商路按登记路线识别。加宽后的路肩也要查相邻路心，包括拐角。</summary>
    /// <param name="tile">地基外可以通行的道路格。</param>
    private static bool IsIntercityFrontage(WorldTile tile)
    {
        if (IntercityRoads.MaintainsRoad(tile) || WagonTransportSystem.MaintainsRoad(tile)) return true;
        if (CitySurfaceSystem.IsCenter(tile)) return false;
        foreach (var next in tile.neighboursAll)
            if (CitySurfaceSystem.IsCenter(next) &&
                (IntercityRoads.MaintainsRoad(next) || WagonTransportSystem.MaintainsRoad(next)))
                return true;
        return false;
    }

    /// <summary>试走现有道路，核对新房落地后原本用路的两栋建筑能否绕行。</summary>
    /// <param name="from">沿线起点建筑。</param>
    /// <param name="to">沿线终点建筑。</param>
    /// <param name="city">管理街道的村庄。</param>
    /// <param name="blocked">新建筑将占用的地格。</param>
    internal static bool HasRoadConnection(Building from, Building to, City city, Predicate<WorldTile> blocked)
    {
        var ends = Approaches(to, city, blocked);
        var visited = Approaches(from, city, blocked);
        var open = new Queue<WorldTile>(visited.Where(IsPassableRoad));
        while (open.Count != 0)
        {
            var tile = open.Dequeue();
            if (ends.Contains(tile)) return true;
            foreach (var next in tile.neighbours)
                if (InTownOrOutside(next, city) && !blocked(next) && IsPassableRoad(next) &&
                    RoadBridge.CanStep(tile, next) && visited.Add(next))
                    open.Enqueue(next);
        }
        return false;
    }

    /// <summary>取新路可以接到的门前位置，给三格宽路面预留空间。</summary>
    /// <param name="building">需要连路的建筑。</param>
    /// <param name="city">管理街道的村庄。</param>
    internal static IEnumerable<WorldTile> ConstructionEntrances(Building building, City city)
    {
        foreach (var (access, street) in RoadConstruction.Frontages(building))
            if (CanWalk(access) && CanPave(street, building, city)) yield return street;
    }

    /// <summary>取大厅或篝火附近已铺最多的连续路网，已经排队的接缝也可共用。</summary>
    /// <param name="hub">用来选择主街的公共建筑。</param>
    /// <param name="city">街道所属村庄。</param>
    /// <param name="pending">已交给筑路工的地格。</param>
    /// <param name="main">写入同一片相连的路格。</param>
    internal static IEnumerable FindMainStreets(Building hub, City city, IReadOnlyDictionary<int, long> pending,
        HashSet<WorldTile> main)
    {
        main.Clear();
        if (!CanServe(hub) || hub.city != city) yield break;
        var origin = (hub.id, hub.current_tile, hub.asset.fundament);
        var seen = new HashSet<WorldTile>();
        var component = new List<WorldTile>();
        int mostPaved = 0, checkedTiles = 0;
        foreach (var root in Approaches(hub, city).OrderBy(tile => tile.tile_id))
        {
            if (!IsPassableRoad(root) || !seen.Add(root)) continue;
            component.Clear();
            component.Add(root);
            int paved = 0;
            for (int i = 0; i < component.Count; i++)
            {
                var tile = component[i];
                if (IsPassableRoad(tile)) paved++;
                foreach (var next in tile.neighbours)
                    if (InTownOrOutside(next, city) && (IsPassableRoad(next) ||
                        pending.ContainsKey(next.tile_id) && CanPave(next, hub, city)) &&
                        RoadBridge.CanStep(tile, next) && seen.Add(next))
                        component.Add(next);
                if (++checkedTiles % 192 == 0)
                {
                    yield return null;
                    if (!CanContinueFrom(hub, origin, city))
                    {
                        main.Clear();
                        yield break;
                    }
                }
            }
            if (paved <= mostPaved) continue;
            mostPaved = paved;
            main.Clear();
            main.UnionWith(component);
        }
    }

    /// <summary>先放入可步行到达的路口，再按新铺格数和路长扩展，找到任一目标后反推路线。</summary>
    /// <param name="from">要接入道路的建筑。</param>
    /// <param name="city">管理街道的村庄。</param>
    /// <param name="targets">可接受的终点路格。</param>
    /// <param name="allowPaving">是否可以补铺道路。</param>
    /// <param name="route">写入从起点到终点的连续路段。</param>
    /// <param name="existingStarts">接断头路时，从实际旧路出发。</param>
    internal static IEnumerable Search(Building from, City city, ICollection<WorldTile> targets, bool allowPaving,
        List<WorldTile> route, ICollection<WorldTile> existingStarts = null)
    {
        route.Clear();
        if (targets.Count == 0 || !CanServe(from) || from.city != city) yield break;
        var origin = (from.id, from.current_tile, from.asset.fundament);
        var grade = CitySurfaceSystem.BridgeFor(city);
        var best = new Dictionary<WorldTile, (int fresh, int steps, WorldTile previous)>();
        var open = new PriorityQueuePreview<(WorldTile tile, int fresh, int steps)>(64, SearchOrder);
        foreach (var t in existingStarts ?? Approaches(from, city))
            if (IsPassableRoad(t)) Visit(t, null, 0, 0);
        if (allowPaving && existingStarts == null)
            foreach (var t in ConstructionEntrances(from, city))
                Visit(t, null, IsPassableRoad(t) ? 0 : 1, 0);

        int scanned = 0;
        while (open.Count != 0)
        {
            if (++scanned % 192 == 0)
            {
                yield return null;
                if (!CanContinueFrom(from, origin, city)) yield break;
            }
            var current = open.Dequeue();
            var known = best[current.tile];
            if (known.fresh != current.fresh || known.steps != current.steps) continue;
            if (targets.Contains(current.tile))
            {
                for (var t = current.tile; t != null; t = best[t].previous) route.Add(t);
                route.Reverse();
                yield break;
            }
            foreach (var next in current.tile.neighbours)
            {
                if (!InTownOrOutside(next, city)) continue;
                bool road = IsPassableRoad(next);
                // 水面只在选线时借用，桥向和两岸由共用架桥规则检查。每格桥面也计入施工额度。
                if (!road && (!allowPaving || current.fresh >= MaximumRoadSteps + 1 ||
                    !CanPlan(next, from, city, grade))) continue;
                if (!RoadBridge.CanStep(current.tile, next)) continue;
                Visit(next, current.tile, current.fresh + (road ? 0 : 1), current.steps + 1);
            }
        }

        void Visit(WorldTile tile, WorldTile previous, int fresh, int steps)
        {
            if (best.TryGetValue(tile, out var prior) &&
                (prior.fresh, prior.steps).CompareTo((fresh, steps)) <= 0) return;
            best[tile] = (fresh, steps, previous);
            open.Enqueue((tile, fresh, steps));
        }
    }

    /// <summary>每次恢复暂停的寻路前，确认建筑和门前位置仍有效。</summary>
    /// <param name="building">本次寻路使用的起点建筑。</param>
    /// <param name="origin">寻路开始时的建筑编号、位置和地基。</param>
    /// <param name="city">管理街道的村庄。</param>
    private static bool CanContinueFrom(Building building, (long id, WorldTile tile, BuildingFundament footprint) origin,
        City city) => CanServe(building) && building.id == origin.id && building.current_tile == origin.tile &&
        building.asset.fundament == origin.footprint && building.city == city;

    /// <summary>新铺路格少的路线优先，同分时选路程更短的一条。</summary>
    private static readonly IComparer<(WorldTile tile, int fresh, int steps)> SearchOrder =
        Comparer<(WorldTile tile, int fresh, int steps)>.Create((left, right) =>
            (left.fresh, left.steps).CompareTo((right.fresh, right.steps)));

    /// <summary>先复核两端和沿途地形，再为选定的街道一次架好整跨桥梁。只查旧路时不施工。</summary>
    /// <param name="from">路线的起点建筑。</param>
    /// <param name="to">路线的终点建筑。</param>
    /// <param name="city">管理街道的村庄。</param>
    /// <param name="path">已经排好顺序的道路。</param>
    /// <param name="allowPaving">是否接受等候施工的路格。</param>
    internal static bool TryConnect(Building from, Building to, City city, List<WorldTile> path, bool allowPaving)
    {
        if (path.Count == 0 || !ReachesDoor(from, path[0]) || !ReachesDoor(to, path[path.Count - 1])) return false;
        bool needsBridge = false;
        var grade = CitySurfaceSystem.BridgeFor(city);
        WorldTile last = null;
        foreach (var tile in path)
        {
            if (!InTownOrOutside(tile, city) || !IsPassableRoad(tile) &&
                (!allowPaving || !CanPlan(tile, from, city, grade)) ||
                last != null && (!last.neighbours.Contains(tile) || !RoadBridge.CanStep(last, tile))) return false;
            needsBridge |= tile.Type.liquid;
            last = tile;
        }
        return !needsBridge ||
               allowPaving && city.hasCulture() && city.culture.canUseRoads() && RoadBridge.BuildRoute(path, grade);

        bool ReachesDoor(Building building, WorldTile tile) => Approaches(building, city).Contains(tile) ||
            allowPaving && ConstructionEntrances(building, city).Contains(tile);
    }

    /// <summary>桥只能在路线中间，建筑门口和工人的铺路位置仍须是陆地。</summary>
    /// <param name="tile">已检查归属的沿途地格。</param>
    /// <param name="from">街道起点建筑。</param>
    /// <param name="city">施工村庄。</param>
    /// <param name="grade">本次街道施工可用的桥面材料。</param>
    private static bool CanPlan(WorldTile tile, Building from, City city, BridgeGrade grade) => tile.Type.liquid
        ? !RoadConstruction.CoversDestination(tile, from) && RoadBridge.CanSpan(tile, grade)
        : CanPave(tile, from, city);

    /// <summary>构造新支路时保护这栋建筑和前方已有的其他设施。</summary>
    /// <param name="tile">拟铺地格。</param>
    /// <param name="from">要接入的建筑。</param>
    /// <param name="city">管理街道的村庄。</param>
    private static bool CanPave(WorldTile tile, Building from, City city) =>
        InTownOrOutside(tile, city) && RoadConstruction.CanLay(tile) && !RoadConstruction.CoversDestination(tile, from) &&
        (tile.building == null || tile.building.asset.flora);

    /// <summary>村庄和它附近的无主地可接入同一个街道。</summary>
    /// <param name="tile">正在检查的地格。</param>
    /// <param name="city">管理街道的村庄。</param>
    private static bool InTownOrOutside(WorldTile tile, City city) =>
        tile?.zone != null && (tile.zone.city == null || tile.zone.city == city);

    /// <summary>普通行人能经过的地面，不穿过房屋和城墙。</summary>
    /// <param name="tile">正在检查的地格。</param>
    private static bool CanWalk(WorldTile tile) =>
        (RailTrackRoutePlanner.IsSafeGround(tile) || RoadBridge.IsDeck(tile) && !tile.isOnFire()) &&
        !tile.Type.wall && (tile.building == null || tile.building.asset.flora);
}
