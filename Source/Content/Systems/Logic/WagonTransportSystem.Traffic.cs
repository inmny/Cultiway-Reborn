using System;
using System.Collections.Generic;
using Cultiway.Content.Railways;

namespace Cultiway.Content.Systems.Logic;

/// <summary>行驶中的马车按地格互让，停在站点的空车不占用道路。</summary>
public sealed partial class WagonTransportSystem
{
    /// <summary>记录本轮车辆驶向的格子，防止同一帧多辆车同时抢入道口。</summary>
    private readonly Dictionary<int, Route> traffic = new();
    /// <summary>只供选择临时停车位使用，正常跟车仍按实际占位通行。</summary>
    private readonly HashSet<int> approaches = new();
    /// <summary>提前发现迎面车辆的距离。</summary>
    private const int LookAhead = 3;

    /// <summary>只保护正在横穿的马车，不因停运或损坏的商路拦停列车。</summary>
    /// <param name="tile">本轮列车即将经过的格子。</param>
    internal static bool CrossingInUse(WorldTile tile)
        => instance != null && instance.map == World.world.map_stats &&
           instance.traffic.TryGetValue(tile.tile_id, out var route) && route.InTransit && !route.NeedsRepair &&
           route.Wagon?.current_tile == tile && tile.top_type == TopTileTypes.TrainTrack;

    /// <summary>每轮只看现有商路，不遍历居民或整条线路。</summary>
    private void IndexTraffic()
    {
        traffic.Clear();
        approaches.Clear();
        foreach (var route in routes.Values)
            if (route.InTransit && !route.NeedsRepair && route.Wagon is { } wagon &&
                wagon.isAlive() && wagon.current_tile != null)
            {
                traffic[wagon.current_tile.tile_id] = route;
                if (route.YieldTo != 0) continue;
                // 最远三格开始会车，再多看一格，覆盖对方经过本车后立刻转弯的情况。
                int step = route.Outbound ? 1 : -1;
                int index = NextIndex(route, wagon.current_tile);
                for (int i = 0; i <= LookAhead && index >= 0 && index < route.Tiles.Length; i++, index += step)
                    approaches.Add(route.Tiles[index]);
            }
    }

    /// <summary>刚开始移动时地格已变，路线序号要等到抵达后才更新。</summary>
    /// <param name="route">未靠边的商路。</param>
    /// <param name="tile">车辆已占用的地格。</param>
    private static int NextIndex(Route route, WorldTile tile) =>
        route.Position + (route.Outbound ? 1 : -1) * (GetTile(route, route.Position) == tile ? 1 : 2);

    /// <summary>原版开始走向相邻格时就改变所在地，同时更新本轮占位。</summary>
    /// <param name="route">所在商路。</param>
    /// <param name="wagon">开始移动的车辆。</param>
    /// <param name="next">目的地。</param>
    private void Move(Route route, Actor wagon, WorldTile next)
    {
        int old = wagon.current_tile.tile_id;
        if (traffic.TryGetValue(old, out var occupying) && occupying == route) traffic.Remove(old);
        wagon.moveTo(next);
        traffic[wagon.current_tile.tile_id] = route;
    }

    /// <summary>先看前方三格。同向跟车，迎面时优先找侧方空地，保持道口出口畅通。</summary>
    /// <param name="route">本车商路。</param>
    /// <param name="wagon">准备前进的车辆。</param>
    /// <param name="next">紧邻的下一格。</param>
    /// <param name="direction">本次沿商路行驶的方向。</param>
    private bool WaitForWagon(Route route, Actor wagon, WorldTile next, int direction)
    {
        var here = wagon.current_tile;
        for (int gap = 1; gap <= LookAhead; gap++)
        {
            int index = route.Position + gap * direction;
            if (index < 0 || index >= route.Tiles.Length) break;
            var tile = GetTile(route, index);
            if (!traffic.TryGetValue(tile.tile_id, out var other) || other == route) continue;
            bool mustWait = gap == 1 || gap == 2 && next.top_type == TopTileTypes.TrainTrack;
            if (other.YieldTo != 0) return mustWait;
            int ahead = NextIndex(other, tile);
            if (ahead < 0 || ahead >= other.Tiles.Length ||
                GetTile(other, ahead) != GetTile(route, index - direction)) return mustWait;

            // 两车迎面。先执行的车让到路边，另一车看到路心已空即可通过。
            var side = Turnout(here, next, route.Home.kingdom);
            if (side != null)
            {
                route.YieldTo = other.Vehicle;
                Move(route, wagon, side);
                return true;
            }
            if (!mustWait) return false;
            // 两侧都太窄时由一辆车倒回上一格寻找让车处，不倒入铁轨。
            int back = route.Position - direction;
            if (wagon.id > other.Vehicle && back >= 0 && back < route.Tiles.Length)
            {
                var previous = GetTile(route, back);
                if (IsOpenGround(previous) && !traffic.ContainsKey(previous.tile_id) &&
                    CanTraverse(previous, route.Home.kingdom))
                {
                    route.Position = back;
                    Move(route, wagon, previous);
                }
            }
            return true;
        }
        return false;
    }

    /// <summary>靠边只借用可通行的安全地面，不拆除建筑、占农田或另铺道路。</summary>
    /// <param name="here">当前道路格。</param>
    /// <param name="next">车头朝向。</param>
    /// <param name="owner">本车所属国家。</param>
    private WorldTile Turnout(WorldTile here, WorldTile next, Kingdom owner)
    {
        bool horizontal = here.y == next.y;
        var first = horizontal ? here.tile_up : here.tile_right;
        var second = horizontal ? here.tile_down : here.tile_left;
        return CanPullOver(first, owner) ? first : CanPullOver(second, owner) ? second : null;
    }

    /// <summary>空地还得避开各方向来车马上要用的弯道和路口。</summary>
    /// <param name="tile">候选地格。</param>
    /// <param name="owner">本车所属国家。</param>
    private bool CanPullOver(WorldTile tile, Kingdom owner) => IsSafeShoulder(tile, owner) && !IsBusy(tile);

    /// <summary>地格已占用或有车即将经过。</summary>
    /// <param name="tile">准备借用的地格。</param>
    private bool IsBusy(WorldTile tile) => traffic.ContainsKey(tile.tile_id) || approaches.Contains(tile.tile_id);

    /// <summary>区分临时有车和地形已不允许借道。</summary>
    /// <param name="tile">候选地格。</param>
    /// <param name="owner">本车所属国家。</param>
    private static bool IsSafeShoulder(WorldTile tile, Kingdom owner) =>
        tile != null && IsOpenGround(tile) && tile.building == null && !tile.main_type.mountains && !tile.main_type.summit &&
        !tile.isTemporaryFrozen() && (tile.zone?.city?.kingdom is not { } land ||
            RailTrackRoutePlanner.HasPermission(owner, land));

    /// <summary>等对方车尾通过，再回到原商路。借道期间路毁则从实际位置重新寻路。</summary>
    /// <param name="route">让行车辆的原路线。</param>
    /// <param name="wagon">让行车辆。</param>
    /// <param name="owner">通行权限所属国家。</param>
    /// <param name="now">当前模拟时刻。</param>
    private bool ResumeAfterPassing(Route route, Actor wagon, Kingdom owner, double now)
    {
        var lane = GetTile(route, route.Position);
        var here = wagon.current_tile;
        if (here == lane) { route.YieldTo = 0; return false; }
        int Distance(WorldTile t) => Math.Abs(t.x - lane.x) + Math.Abs(t.y - lane.y);
        int distance = Distance(here);
        if (distance > 2 || lane.top_type == TopTileTypes.TrainTrack || !CanTraverse(lane, owner))
        {
            route.YieldTo = 0;
            DelayForRepair(route, wagon, now);
            return true;
        }
        // 旧存档或新汇入的车可能正要经过停车位。再让一格，保留原路线和乘客。
        if (IsBusy(lane))
        {
            if (distance == 1 && approaches.Contains(here.tile_id))
                foreach (var side in here.neighbours)
                    if (side != lane && CanPullOver(side, owner))
                    {
                        Move(route, wagon, side);
                        break;
                    }
            return true;
        }
        // 从第二格逐步归位，不能跳过其他车辆、建筑或铁轨。
        if (distance == 2)
        {
            bool canWait = false;
            foreach (var via in here.neighbours)
            {
                if (Distance(via) != 1 || !IsSafeShoulder(via, owner)) continue;
                canWait = true;
                if (IsBusy(via)) continue;
                Move(route, wagon, via);
                return true;
            }
            if (!canWait)
            {
                route.YieldTo = 0;
                DelayForRepair(route, wagon, now);
            }
            return true;
        }
        route.YieldTo = 0;
        Move(route, wagon, lane);
        return true;
    }
}
