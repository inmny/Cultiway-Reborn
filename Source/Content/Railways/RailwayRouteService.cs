using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Core.BuildingComponents;
using Cultiway.Core.Pathfinding;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Railways;

/// <summary>按国家和运兵许可计算同一份估时与实际站序。</summary>
internal static class RailwayRouteService
{
    /// <summary>已检查真实轨道的直连图，不复制全世界地形。</summary>
    private static Dictionary<long, List<PortalConnection>> direct = new();
    /// <summary>当前图中的车站。</summary>
    private static Dictionary<long, Building> stations = new();

    /// <summary>一次网络更新替换整个小型站点图。</summary>
    /// <param name="graph">真实区间和纯行驶时间。</param>
    /// <param name="points">可上下客的正常车站。</param>
    internal static void Update(Dictionary<long, List<PortalConnection>> graph, IEnumerable<Building> points)
    {
        direct = graph;
        stations = points.ToDictionary(p => p.id);
    }

    /// <summary>对外发布同国现有车辆能够承担的民用和运兵路线。</summary>
    /// <param name="origin">当前上车站。</param>
    internal static List<PortalConnection> BuildConnections(long origin)
    {
        var result = new List<PortalConnection>();
        if (!stations.TryGetValue(origin, out var source) || !KingdomPolicyService.AllowsLogistics(source.kingdom))
            return result;
        var countries = RailwayFleetService.Vehicles.Where(v => v.Body.PassengerCapacity > 0 &&
            v.Country > 0 && v.Mode != RailwayVehicleMode.Stopped && v.Mode != RailwayVehicleMode.Repairing &&
            v.Actor.getHealth() >= v.Actor.getMaxHealth() * .8f).Select(v => v.Country).Distinct().ToArray();
        foreach (long country in countries)
        {
            var owner = World.world.kingdoms.get(country);
            if (!KingdomPolicyService.AllowsLogistics(owner)) continue;
            float wait = TrainTransportSystem.Instance.EstimatePickup(origin, country);
            if (float.IsPositiveInfinity(wait)) continue;
            float length = RailwayFleetService.PassengerLength(country);
            foreach (bool military in new[] { false, true })
            {
                if (!AllowedStation(source, owner, military, forService: true)) continue;
                foreach (var route in Search(origin, null, owner, military, length, forService: true).OrderBy(p => p.Key))
                    if (route.Key != origin)
                        result.Add(new PortalConnection(route.Key, route.Value + wait, country, military ? 2 : 1));
            }
        }
        return result;
    }

    /// <summary>按实际车站、通行许可、健康车身和空座折算一次城册客运量。</summary>
    internal static int SeatsBetween(City origin, City destination) =>
        FindSeats(origin, destination, 0, out _);

    /// <summary>出发指定实际列车。到达时只承认原车和原线，核验时归还本批自己的预留。</summary>
    internal static int FindSeats(City origin, City destination, long reservedTrain, out long train)
    {
        train = 0;
        if (stations.Count < 2 || origin.kingdom == null) return 0;
        foreach (var vehicle in RailwayFleetService.Vehicles)
        {
            if (vehicle.Country != origin.kingdom.id || vehicle.Actor == null || !vehicle.Actor.isAlive() ||
                (reservedTrain == 0 ? vehicle.Mode != RailwayVehicleMode.Idle : vehicle.Actor.id != reservedTrain) ||
                vehicle.Body.PassengerCapacity == 0 || vehicle.Actor.getHealth() < vehicle.Actor.getMaxHealth() * .8f ||
                !stations.TryGetValue(vehicle.Home, out var station) || station.city != origin) continue;
            int seats = vehicle.Body.PassengerCapacity - vehicle.Body.Carrier.countPassengers();
            if (reservedTrain == 0) seats -= Autonomy.PopulationRegister.ReservedSeats(vehicle.Actor.id);
            if (seats <= 0) continue;
            foreach (var stop in stations.Values)
                if (stop.city == destination && Find(vehicle.Home, stop.id, vehicle.Country, false, vehicle.Body.TrainLength) != null)
                {
                    train = vehicle.Actor.id;
                    return seats;
                }
        }
        return 0;
    }

    /// <summary>运输请求沿用与该国、该批次许可相同的最短时间路线。</summary>
    /// <param name="start">上车站。</param>
    /// <param name="target">下车站。</param>
    /// <param name="passenger">请求人。</param>
    internal static IReadOnlyList<Portal> GetRoute(Portal start, Portal target, Actor passenger)
    {
        var route = Find(start.building.id, target.building.id, passenger.kingdom.id, passenger.army != null,
            RailwayFleetService.PassengerLength(passenger.kingdom.id), forService: true);
        return route?.Stops.Select(id => stations[id].GetBuildingComponent<Portal>()).ToArray();
    }

    /// <summary>找到满足实际车长、国家和军队规则的完整路线。</summary>
    /// <param name="origin">真实始发站。</param>
    /// <param name="target">真实终点站。</param>
    /// <param name="country">车队所属国家。</param>
    /// <param name="military">是否承运军队。</param>
    /// <param name="length">实际车长。</param>
    /// <param name="forService">新客运只使用开放的站点，在途车辆仍可按原路线抵达。</param>
    internal static RailwayRoute Find(long origin, long target, long country, bool military, float length,
        bool forService = false)
    {
        if (!stations.TryGetValue(origin, out var source) || !stations.TryGetValue(target, out var destination)) return null;
        var owner = World.world.kingdoms.get(country);
        if (owner == null || (forService && !KingdomPolicyService.AllowsLogistics(owner)) ||
            !AllowedStation(source, owner, military, forService) || !AllowedStation(destination, owner, military, forService)) return null;
        if (origin == target) return new RailwayRoute { Stops = new[] { origin }, Time = 0 };
        var previous = new Dictionary<long, long>();
        var costs = Search(origin, target, owner, military, length, forService, previous);
        if (!costs.TryGetValue(target, out float time)) return null;
        var path = new List<long> { target };
        while (target != origin) { target = previous[target]; path.Add(target); }
        path.Reverse();
        return new RailwayRoute { Stops = path.ToArray(), Time = time };
    }

    /// <summary>共用最短时间搜索，刷新服务时一次得出起站到所有可达站的耗时。</summary>
    /// <param name="origin">起站。</param>
    /// <param name="target">需要提前结束的目标站，查所有站时留空。</param>
    /// <param name="owner">列车归属国家。</param>
    /// <param name="military">是否按运兵许可查路。</param>
    /// <param name="length">整列车的长度。</param>
    /// <param name="forService">是否只使用开放客运的车站。</param>
    /// <param name="previous">需要还原停站顺序时记录每站的前一站。</param>
    private static Dictionary<long, float> Search(long origin, long? target, Kingdom owner, bool military, float length,
        bool forService, Dictionary<long, long> previous = null)
    {
        var costs = new Dictionary<long, float> { [origin] = 0 };
        var open = new HashSet<long> { origin };
        var visited = new HashSet<long>();
        while (open.Count > 0)
        {
            long current = open.OrderBy(id => costs[id]).ThenBy(id => id).First();
            open.Remove(current);
            if (current == target) break;
            visited.Add(current);
            foreach (var connection in direct[current].OrderBy(c => c.TargetId))
            {
                long next = connection.TargetId;
                if (visited.Contains(next) || !AllowedStation(stations[next], owner, military, forService) ||
                    !TrainTrackRepairSystem.CanUseInterval(current, next, owner.id, military, length)) continue;
                float time = costs[current] + connection.TravelTime + length / TrainConfig.TrackSpeed +
                             (current == origin ? 0 : TrainConfig.StopBaseWait);
                if (costs.TryGetValue(next, out float old) && old <= time) continue;
                costs[next] = time;
                if (previous != null) previous[next] = current;
                open.Add(next);
            }
        }
        return costs;
    }

    /// <summary>根据列车归属和用途核对本站通行与客运政策。</summary>
    /// <param name="station">需要核对的车站。</param>
    /// <param name="owner">列车归属国家。</param>
    /// <param name="military">是否按运兵许可查路。</param>
    /// <param name="forService">是否检查本站的客运政策。</param>
    private static bool AllowedStation(Building station, Kingdom owner, bool military, bool forService)
        => (!forService || KingdomPolicyService.AllowsLogistics(station.kingdom)) &&
           (military ? station.kingdom == owner : RailTrackRoutePlanner.HasPermission(owner, station.kingdom));

    /// <summary>清除旧世界或旧网络引用。</summary>
    internal static void Clear() { direct.Clear(); stations.Clear(); }
}

/// <summary>同一运输选择的实际停站序列和模拟耗时。</summary>
internal sealed class RailwayRoute
{
    /// <summary>包含始发和终点的站序。</summary>
    internal long[] Stops;
    /// <summary>行驶、车尾清空与中途基础停站时间。</summary>
    internal float Time;
}
