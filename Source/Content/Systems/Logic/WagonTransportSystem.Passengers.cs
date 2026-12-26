using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.BuildingComponents;
using Cultiway.Core.Pathfinding;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Systems.Logic;

public sealed partial class WagonTransportSystem
{
    /// <summary>每趟最多载四人，空间不足时留待下一趟。</summary>
    private const int PassengerCapacity = 4;
    /// <summary>在途乘客下车后要接着去的地块，随原版单位存档。</summary>
    private const string PassengerGoalKey = "cw.wagon.goal";
    /// <summary>导入寻路的站点，线路停运时从登记表撤下。</summary>
    private readonly HashSet<long> publishedStops = new();

    /// <summary>发布各停靠点能直达的商路，两条商路共用篝火时合并连接。</summary>
    private void PublishStops()
    {
        var stops = new Dictionary<Building, List<PortalConnection>>();
        foreach (var route in routes.Values.Where(candidate => candidate.Serving))
        {
            var from = route.Start;
            var to = route.End;
            if (from == null || to == null) continue;
            if (!stops.TryGetValue(from, out var outward)) stops[from] = outward = new List<PortalConnection>();
            if (!stops.TryGetValue(to, out var inward)) stops[to] = inward = new List<PortalConnection>();
            long country = route.Home.kingdom.id;
            float speed = route.Wagon._current_combined_movement_speed;
            if (speed <= 0) speed = Actors.Wagon.base_stats[strings.S.speed] * .4f;
            float travelTime = (route.Tiles.Length - 1) / Math.Max(1f, speed);
            outward.Add(new PortalConnection(to.id, travelTime, country, passengerKind: 1));
            inward.Add(new PortalConnection(from.id, travelTime, country, passengerKind: 1));
        }

        foreach (long id in publishedStops) PortalRegistry.Instance.Remove(id);
        publishedStops.Clear();
        foreach (var pair in stops)
        {
            var building = pair.Key;
            var portal = building.GetBuildingComponent<Portal>();
            PortalRegistry.Instance.RegisterOrUpdate(
                new PortalDefinition(portal, building.id, StopTile(building), 3, 0, pair.Value));
            publishedStops.Add(building.id);
        }
        connectionsDirty = false;
    }

    /// <summary>本国普通旅客可以搭乘仍在营业的商路。</summary>
    internal static bool CanRequest(Actor passenger, Portal from, Portal to)
    {
        var route = instance?.StationRoute(from?.building, to?.building);
        return route != null &&
               CanRide(passenger, route.Home.kingdom);
    }

    /// <summary>同一原版城市可以有多个站点，候车时必须匹配实际起终点。</summary>
    private Route StationRoute(Building from, Building to)
    {
        if (from?.city == null || to?.city == null || from == to) return null;
        if (from.city != to.city)
            return Stop(from.city) == from && Stop(to.city) == to ? ActiveRoute(from.city, to.city) : null;
        if (!CanUseCity(from.city)) return null;
        if (routes.TryGetValue(~from.id, out var route) && route.Serving && route.End == to) return route;
        return routes.TryGetValue(~to.id, out route) && route.Serving && route.End == from ? route : null;
    }

    /// <summary>原版入口处理城际出行时，有可用商路才交给支持马车的寻路。</summary>
    internal static bool CanOfferTrip(Actor passenger, WorldTile target)
    {
        var start = passenger?.current_tile;
        var from = start?.zone?.city;
        var to = target?.zone?.city;
        if (from == null || to == null ||
            Math.Abs(start.x - target.x) + Math.Abs(start.y - target.y) <= PathfindingConfig.Default.ShortRangeTiles)
            return false;

        if (from == to)
            return instance != null && instance.districtCities.Contains(from.id) && CanRide(passenger, from.kingdom);
        var route = instance?.ActiveRoute(from, to);
        return route != null && CanRide(passenger, route.Home.kingdom);
    }

    /// <summary>马车直接连接两城，各段独立上下车。</summary>
    internal static IReadOnlyList<Portal> ResolveRoute(Portal from, Portal to, Actor passenger)
        => new[] { from, to };

    /// <summary>核对站点之间仍可发车的商路。</summary>
    private Route ActiveRoute(City from, City to)
    {
        if (from == null || to == null) return null;
        var route = FindRoute(from, to);
        return route?.Serving == true && CanOperate(route.Home, route.Other) ? route : null;
    }

    /// <summary>不能带走处于战斗、建筑或其他载具内的单位。</summary>
    private static bool CanRide(Actor passenger, Kingdom country) =>
        passenger?.data != null && passenger.isAlive() && passenger.isSapient() &&
        ModClass.I.SubWorldManager?.IsAway(passenger) != true && passenger.kingdom == country && passenger.army == null && !passenger.is_inside_boat &&
        !passenger.is_inside_building && !passenger.isFighting() && !ControllableUnit.isControllingUnit(passenger);

    /// <summary>仅检查马车候车请求，其他运输方式继续由原系统处理。</summary>
    private static List<PortalRequest> WagonRequests() => PortalManager.SnapshotRequests()
        .Where(request => request.PortalType == Portals.WagonStop && !request.IsCompleted()).ToList();

    /// <summary>当前寻路还在等这一趟车，才允许上下客或接回原目标。</summary>
    private static bool IsWaiting(Actor passenger, PortalRequest request) =>
        passenger?.tile_target != null &&
        PathFinder.Instance.PeekReadyStep(passenger, out var ready).Kind == PathPollKind.StepReady &&
        ready.Step.Method == MovementMethod.Portal && ready.Step.Entry?.Id == request.Portals[0].PortalBuilding.id &&
        ready.Step.Exit?.Id == request.Portals[1].PortalBuilding.id;

    /// <summary>线路停止服务时撤销候车；单位改做别的工作时清掉旧的候车记录。</summary>
    private void CancelUnavailableRequests(List<PortalRequest> waiting)
    {
        foreach (var request in waiting)
        {
            var pickup = request.Portals[0];
            var dropoff = request.Portals[1];
            var route = StationRoute(pickup.PortalBuilding, dropoff.PortalBuilding);
            bool available = route != null;
            foreach (var passenger in pickup.ToLoad.ToArray())
            {
                bool stillWaiting = IsWaiting(passenger, request);
                if (available && stillWaiting && CanRide(passenger, route.Home.kingdom)) continue;
                request.RemovePassenger(passenger);
                if (!available && stillWaiting && passenger.isAlive() && !passenger.is_inside_boat && !passenger.is_inside_building)
                    ResumeWalk(passenger, passenger.tile_target);
            }
            if (pickup.ToLoad.Count == 0) request.Finish(PortalCompletionReason.Unavailable);
        }
    }

    /// <summary>判断停靠点另一侧是否已有旅客等待接送。</summary>
    private static bool HasWaiting(Building from, Building to, List<PortalRequest> waiting) =>
        waiting.Any(request => Matches(request, from, to) && request.Portals[0].ToLoad.Any(p => IsWaiting(p, request)));

    /// <summary>匹配候车请求所使用的两个篝火与乘车方向。</summary>
    private static bool Matches(PortalRequest request, Building from, Building to) =>
        !request.IsCompleted() && request.Portals[0].PortalBuilding == from &&
        request.Portals[1].PortalBuilding == to;

    /// <summary>只装载实际抵达、仍在等车的旅客，原版承载关系负责保存乘客位置。</summary>
    private static bool TryBoard(Actor wagon, Building from, Building to, List<PortalRequest> waiting)
    {
        var carrier = wagon.getSimpleComponent<Boat>();
        foreach (var request in waiting)
        {
            if (!Matches(request, from, to)) continue;
            foreach (var passenger in request.Portals[0].ToLoad.OrderBy(actor => actor.id).ToArray())
            {
                if (carrier.countPassengers() == PassengerCapacity) return true;
                if (!CanRide(passenger, wagon.kingdom) || !IsWaiting(passenger, request) ||
                    Toolbox.SquaredDistTile(passenger.current_tile, wagon.current_tile) > 4) continue;
                passenger.data.set(PassengerGoalKey, passenger.tile_target.tile_id);
                request.RemovePassenger(passenger);
                PathFinder.Instance.Cancel(passenger);
                passenger.embarkInto(carrier);
            }
            if (request.Portals[0].ToLoad.Count == 0) request.Finish(PortalCompletionReason.Arrived);
        }
        return carrier.hasPassengers();
    }

    /// <summary>车辆到站、受阻或损坏时让实际乘客安全离车。</summary>
    internal static void ReleasePassengers(Actor wagon)
    {
        var carrier = wagon?.getSimpleComponent<Boat>();
        if (carrier?.hasPassengers() != true) return;
        var tile = wagon.current_tile;
        if (!IsOpenGround(tile)) tile = tile.neighboursAll.FirstOrDefault(IsOpenGround) ?? tile;
        foreach (var passenger in carrier.getPassengers().ToArray())
        {
            carrier.removePassenger(passenger);
            if (!passenger.isAlive()) continue;
            passenger.disembarkTo(carrier, tile);
            passenger.data.get(PassengerGoalKey, out int goal, -1);
            passenger.data.removeInt(PassengerGoalKey);
            if (goal >= 0 && goal < World.world.tiles_list.Length) ResumeWalk(passenger, World.world.tiles_list[goal]);
        }
    }

    /// <summary>使用原来的寻路条件走完剩余路段，读档后也能从实际下车点继续。</summary>
    private static void ResumeWalk(Actor passenger, WorldTile target)
    {
        PathFinder.Instance.Cancel(passenger);
        passenger.setTileTarget(target);
        if (passenger.current_tile != target && !PathFinder.Instance.TryRequestRecover(passenger, target))
            passenger.goTo(target);
    }
}
