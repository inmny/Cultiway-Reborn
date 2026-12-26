using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Railways;

namespace Cultiway.Content.Systems.Logic;

/// <summary>失去通行权时，马车沿来路撤回发起城。撤离不修路、不拆房，也不开放新的商路。</summary>
public sealed partial class WagonTransportSystem
{
    /// <summary>只召回在途或停在对方城市的车。普通停运、人口减少不触发撤离。</summary>
    /// <param name="route">现有商路。</param>
    /// <param name="wagon">仍存活的车辆。</param>
    private static bool ShouldReturn(Route route, Actor wagon)
    {
        if (route.Returning || wagon.current_tile == null || !route.InTransit && route.Outbound) return false;
        var owner = route.Home.kingdom;
        return !RailTrackRoutePlanner.HasPermission(owner, route.Other.kingdom) ||
               !HasAccess(wagon.current_tile, owner);
    }

    /// <summary>按照车辆实际位置掉头，原版开始移动时就已经换格。</summary>
    /// <param name="route">失去通行权的商路。</param>
    /// <param name="wagon">需要返回发起城的车辆。</param>
    private static void BeginReturn(Route route, Actor wagon)
    {
        var here = wagon.current_tile;
        int next = route.Position + (route.Outbound ? 1 : -1);
        if (next >= 0 && next < route.Tiles.Length && GetTile(route, next) == here)
            route.Position = next;
        route.NeedsRepair = route.Tiles.Length == 0 || GetTile(route, route.Position) != here;
        route.Returning = true;
        route.Outbound = false;
        route.InTransit = true;
        route.ReviewAtStop = true;
        route.YieldTo = 0;
        route.ReadyAt = 0;
    }

    /// <summary>返程只借用可安全通过的地面、已建桥梁和铁路道口。</summary>
    /// <param name="tile">候选地块。</param>
    private static bool SafeReturnTile(WorldTile tile) =>
        RoadBridge.IsDeck(tile) ? !tile.isOnFire() :
        RailwayCrossing.IsDeck(tile) ? RailTrackRoutePlanner.IsSafeGround(tile) :
        IsOpenGround(tile) && !tile.main_type.mountains && !tile.main_type.summit && !tile.isTemporaryFrozen();

    /// <summary>只有返程车可以沿已确定的撤离路线退出封闭领土。</summary>
    /// <param name="route">当前行程。</param>
    /// <param name="tile">路线上的下一格。</param>
    /// <param name="owner">发起城所属国家。</param>
    private static bool CanDrive(Route route, WorldTile tile, Kingdom owner) =>
        route.Returning ? SafeReturnTile(tile) : CanTraverse(tile, owner);

    /// <summary>原路已断时先让出桥面，再从实际位置分帧寻找安全的返程路线。</summary>
    /// <param name="route">等待绕行的返程车。</param>
    /// <param name="now">开始寻找路线的模拟时刻。</param>
    private IEnumerator PlanReturn(Route route, double now)
    {
        var wagon = route.Wagon;
        var home = route.Home;
        var start = wagon?.current_tile;
        if (start == null || home == null || !route.Returning) yield break;
        route.ReadyAt = now + 15;
        var owner = home.kingdom;
        var target = StopTile(Stop(home));
        var path = new List<WorldTile>();
        if (start == target) path.Add(start);
        else if (RoadBridge.IsDeck(start)) FindBank(start, path);
        if (path.Count == 0)
        {
            if (target == null || !SafeReturnTile(target)) yield break;
            // 允许离开所在国，或沿原路通过中间国家，不能借绕行进入新的封闭领土。
            var current = start.zone?.city?.kingdom;
            var original = new HashSet<int>(route.Tiles.Take(route.Position + 1));
            bool Allowed(WorldTile tile) => tile == start || SafeReturnTile(tile) &&
                (tile.zone?.city?.kingdom == current || original.Contains(tile.tile_id) || HasAccess(tile, owner));
            foreach (var _ in ElevationRoutePlanner.Plan(start, target, path, Allowed, 0,
                         splitAcrossFrames: true, canStep: RoadBridge.CanStep))
            {
                yield return null;
                if (!route.Returning || route.Home != home || home.kingdom != owner || !owner.isAlive()) yield break;
            }
        }

        // 车辆和城市可能在分帧搜索时被移除。临时路径仍按发起城在前的顺序保存。
        if (path.Count == 0 || !route.Returning || route.Home != home || home.kingdom != owner ||
            route.Wagon != wagon || wagon.current_tile != start || !wagon.isAlive()) yield break;
        path.Reverse();
        route.Tiles = path.Select(t => t.tile_id).ToArray();
        route.Position = route.Tiles.Length - 1;
        route.YieldTo = 0;
        route.NeedsRepair = false;
        route.ReadyAt = 0;
        RequestRefresh();
    }

    /// <summary>沿桥的两个方向逐格试探，选择最近的安全桥头，不横穿水面。</summary>
    /// <param name="start">车所在的桥面。</param>
    /// <param name="path">从车到岸边的路线。</param>
    private static void FindBank(WorldTile start, List<WorldTile> path)
    {
        bool horizontal = RoadBridge.IsHorizontal(start.top_type);
        foreach (bool forward in new[] { true, false })
        {
            var side = new List<WorldTile> { start };
            var here = start;
            while (side.Count <= RoadBridge.Limit)
            {
                var next = horizontal ? (forward ? here.tile_right : here.tile_left) :
                    (forward ? here.tile_up : here.tile_down);
                if (next == null || !SafeReturnTile(next) || !RoadBridge.CanStep(here, next)) break;
                side.Add(next);
                if (!RoadBridge.IsDeck(next))
                {
                    if (next.top_type != TopTileTypes.TrainTrack && (path.Count == 0 || side.Count < path.Count))
                    {
                        path.Clear();
                        path.AddRange(side);
                    }
                    break;
                }
                here = next;
            }
        }
    }
}
