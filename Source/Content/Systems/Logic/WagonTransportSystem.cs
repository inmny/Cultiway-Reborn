using Cultiway.Content.Exploration;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.Railways;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Performance;
using Friflo.Engine.ECS.Systems;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.Systems.Logic;

/// <summary>在铁路开通前，用小型马车沿固定陆路连接城市。</summary>
public sealed partial class WagonTransportSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>马车及商路进度写入发起城市的原版数据。</summary>
    private const string SaveKey = "cw.content.city.wagon_route";
    /// <summary>小城具备基本人口后可造车探索商路。</summary>
    private const int MinimumPopulation = 10;
    /// <summary>每辆马车由发起城市支付木材和金币。</summary>
    private static readonly ConstructionCost VehicleCost = new(6, 0, 0, 4);
    /// <summary>每个起点至多经营一条商路。</summary>
    private readonly Dictionary<long, Route> routes = new();
    /// <summary>短期内尝试过的城市对，等下一轮再检查。</summary>
    private readonly HashSet<(long, long)> failedPairs = new();
    /// <summary>建成的商路由经营城市维护，避免郊外路面被当作废弃道路。</summary>
    private readonly HashSet<int> maintainedRoads = new();
    /// <summary>供建造、政策和存档入口访问当前调度器。</summary>
    private static WagonTransportSystem instance;
    /// <summary>路网所属地图。</summary>
    private MapStats map;
    /// <summary>每帧只推进一次的选线工作。</summary>
    private IEnumerator planning;
    /// <summary>上次推进选线的画面帧。</summary>
    private int planningFrame = -1;
    /// <summary>轮流给各村检查商路的机会。</summary>
    private int cityCursor;
    /// <summary>下次维护车辆、客运和商路的模拟时刻。</summary>
    private double nextRefresh;
    /// <summary>下次可以重试失败城市对的模拟时刻。</summary>
    private double retryPairsAt;
    /// <summary>商路的站点或服务状态已变化，需要更新寻路连接。</summary>
    private bool connectionsDirty;

    /// <summary>描述一辆车和同一条可双向使用的商路。</summary>
    private sealed class Route
    {
        /// <summary>县内线路用实际篝火编号区分同城的多个站点。旧商路保留默认值。</summary>
        public long StartFire, EndFire;
        [JsonIgnore] public bool Local => StartFire != 0;
        [JsonIgnore] public long Key => Local ? ~StartFire : Origin;
        [JsonIgnore] public Building Start => Local ? World.world.buildings.get(StartFire) : Stop(Home);
        [JsonIgnore] public Building End => Local ? World.world.buildings.get(EndFire) : Stop(Other);
        /// <summary>发起城以外的另一端城市。</summary>
        public long Destination;
        /// <summary>存档中实际存在的车辆编号。</summary>
        public long Vehicle;
        /// <summary>按发起城到目标城顺序保存的地块。</summary>
        public int[] Tiles = Array.Empty<int>();
        /// <summary>车辆当前沿路线走到的地块序号。</summary>
        public int Position;
        /// <summary>当前行程或下一趟车从发起城开往目标城。</summary>
        public bool Outbound = true;
        /// <summary>车辆已出发，读档后继续这一趟。</summary>
        public bool InTransit;
        /// <summary>通行权中断后只回发起城，读档时继续撤离，不再接客装货。</summary>
        public bool Returning;
        /// <summary>靠边让行时记录来车，原路线位置仍指向回到路心的格子。</summary>
        public long YieldTo;
        /// <summary>已经走完全线，常态无需求时可以停靠。</summary>
        public bool Opened;
        /// <summary>记录发起城市编号，城市销毁后仍可清理这条商路。</summary>
        [JsonIgnore] public long Origin;
        /// <summary>当前允许在此路段接受新货物或乘客。</summary>
        [JsonIgnore] public bool Serving;
        /// <summary>路段或停靠点受损，等待重新选线。</summary>
        [JsonIgnore] public bool NeedsRepair;
        /// <summary>线路撤销时若全城满仓，暂停调度，等待余货入库。</summary>
        public bool Retiring;
        /// <summary>已有商路或新建官道在下一次发车前重新比对，途中乘客继续到站。</summary>
        [JsonIgnore] public bool ReviewAtStop;
        /// <summary>停靠、故障和重造车辆时的最早重试时间。</summary>
        [JsonIgnore] public double ReadyAt;
        /// <summary>按编号查找现存的发起城市。</summary>
        [JsonIgnore] public City Home => World.world.cities.get(Origin);
        /// <summary>按编号查找现存的目的城市。</summary>
        [JsonIgnore] public City Other => World.world.cities.get(Destination);
        /// <summary>跟踪真实单位，车辆毁坏后按城市造价补车。</summary>
        [JsonIgnore] public Actor Wagon => Vehicle == 0 ? null : World.world.units.get(Vehicle);
    }

    /// <summary>记录调度器实例。</summary>
    public WagonTransportSystem() => instance = this;

    /// <summary>在政策变化或篝火完工后重新发布可用站点。</summary>
    internal static void RequestRefresh()
    {
        if (instance == null) return;
        instance.nextRefresh = 0;
        instance.connectionsDirty = true;
    }

    /// <summary>原版道路衰退只处理已失去商路用途的路面。</summary>
    internal static bool MaintainsRoad(WorldTile tile)
        => instance != null && instance.map == World.world.map_stats && instance.maintainedRoads.Contains(tile.tile_id);

    /// <summary>公布官道后让车辆在停靠时选用新的连续路面。</summary>
    internal static void OfficialRoadChanged()
    {
        if (instance == null || instance.map != World.world.map_stats) return;
        foreach (var route in instance.routes.Values) if (!route.Local) route.ReviewAtStop = true;
        RequestRefresh();
    }

    /// <summary>用于升级路面的实际商道，按站点和行驶顺序提供。</summary>
    internal static IEnumerable<(City from, City to, int[] tiles)> TradeRoutes(bool local = false)
    {
        if (instance == null || instance.map != World.world.map_stats) yield break;
        foreach (var route in instance.routes.Values.ToArray())
            if (route.Local == local && route.Home is { } home && home.isAlive() && route.Other is { } other && other.isAlive() &&
                !route.Returning && !route.NeedsRepair && route.Tiles.Length >= 2)
                yield return (home, other, route.Tiles);
    }

    /// <summary>按当前选中城市枚举实际商路，不在读取期间启动调度或复算路线。</summary>
    /// <param name="city">发车、到站或本地转运城市。</param>
    internal static IEnumerable<(long key, City from, City to, int[] path, Actor vehicle, bool repair, bool moving)> Inspect(City city)
    {
        if (instance == null || instance.map != World.world.map_stats || city == null) yield break;
        foreach (var line in instance.routes.Values)
        {
            if (line.Origin != city.id && line.Destination != city.id || line.Home == null || line.Other == null) continue;
            yield return (line.Key, line.Home, line.Other, line.Tiles, line.Wagon, line.NeedsRepair, line.InTransit);
        }
    }

    /// <summary>切换世界时释放选线和站点引用。</summary>
    public void ClearWorldState()
    {
        (planning as IDisposable)?.Dispose();
        planning = null;
        map = null;
        routes.Clear();
        nextDistrictCheck = 0;
        districtCities.Clear();
        traffic.Clear();
        approaches.Clear();
        failedPairs.Clear();
        maintainedRoads.Clear();
        publishedStops.Clear();
        planningFrame = -1;
        cityCursor = 0;
        nextRefresh = retryPairsAt = 0;
        connectionsDirty = true;
    }

    /// <summary>写入车辆和完整路线，实际乘客和货物仍由原版保存。</summary>
    /// <param name="city">正在写入存档的城市。</param>
    internal static void Save(City city)
    {
        if (instance == null || instance.map != World.world.map_stats) return;
        if (instance.routes.TryGetValue(city.id, out var route))
            city.data.set(SaveKey, JsonConvert.SerializeObject(route));
        else city.data.removeString(SaveKey);
        var local = instance.routes.Values.Where(r => r.Local && r.Origin == city.id).ToArray();
        if (local.Length > 0) city.data.set(LocalKey, JsonConvert.SerializeObject(local));
        else city.data.removeString(LocalKey);
    }

    /// <summary>先恢复世界，再按模拟时间管理站点和车辆，末尾分帧检查新路线。</summary>
    protected override void OnUpdateGroup()
    {
        if (!Config.game_loaded || World.world?.tiles_list == null) return;
        if (map != World.world.map_stats) LoadRoutes();
        double now = SimulationTime.Now;
        if (now >= nextRefresh) RefreshRoutes(now);
        IndexTraffic();
        foreach (var route in routes.Values)
        {
            if (route.InTransit && !route.NeedsRepair && route.Wagon is { } wagon && wagon.isAlive() && !wagon.is_moving)
                Advance(route, wagon, now);
        }
        if (planning == null || planningFrame == Time.frameCount) return;
        planningFrame = Time.frameCount;
        if (planning.MoveNext()) return;
        (planning as IDisposable)?.Dispose();
        planning = null;
    }

    /// <summary>从本世界城市数据恢复路线和车辆引用。</summary>
    internal void LoadRoutes()
    {
        ClearWorldState();
        map = World.world.map_stats;
        foreach (var city in World.world.cities.list)
        {
            city.data.get(LocalKey, out string districtJson, null);
            if (!string.IsNullOrEmpty(districtJson))
                foreach (var local in JsonConvert.DeserializeObject<Route[]>(districtJson))
                    if (local.Local && local.Destination == city.id) Restore(city, local);
            city.data.get(SaveKey, out string json, null);
            if (json == null) continue;
            var route = JsonConvert.DeserializeObject<Route>(json);
            if (route == null) continue;
            Restore(city, route);
        }
        RefreshMaintainedRoads();

        void Restore(City city, Route route)
        {
            route.Origin = city.id;
            route.ReviewAtStop = !route.Local;
            if (route.Tiles == null || route.Tiles.Length < 2 || route.Position < 0 || route.Position >= route.Tiles.Length ||
                route.Tiles.Any(id => id < 0 || id >= World.world.tiles_list.Length))
            {
                route.Tiles = Array.Empty<int>();
                route.NeedsRepair = true;
            }
            routes[route.Key] = route;
        }
    }

    /// <summary>定期判断能否发车，然后更新乘客可用的站点和选线工作。</summary>
    /// <param name="now">当前模拟时刻。</param>
    private void RefreshRoutes(double now)
    {
        nextRefresh = now + 2;
        if (now >= retryPairsAt)
        {
            retryPairsAt = now + 30;
            failedPairs.Clear();
        }

        if (now >= nextDistrictCheck) SyncDistrictRoutes(now);
        var waiting = WagonRequests();
        bool removedRoute = false;
        foreach (var route in routes.Values.ToArray())
        {
            var home = route.Home;
            var other = route.Other;
            var wagon = route.Wagon;
            if (home?.isAlive() != true || other?.isAlive() != true)
            {
                if (wagon?.isAlive() == true) wagon.die(true);
                routes.Remove(route.Key);
                removedRoute = true;
                connectionsDirty = true;
                continue;
            }

            if (route.Retiring) continue;
            // 途中失车后，不能再沿用在途车辆延后检查车站的规则。
            bool missingVehicle = wagon?.isAlive() != true;
            if (missingVehicle)
            {
                route.Returning = false;
                route.InTransit = false;
            }
            var start = route.Start;
            var end = route.End;
            bool stopsMatch = route.Tiles.Length > 1 && ValidStation(start, home) && ValidStation(end, other) &&
                              GetTile(route, 0) == StopTile(start) &&
                              GetTile(route, route.Tiles.Length - 1) == StopTile(end);
            if (!stopsMatch && !route.InTransit) route.NeedsRepair = true;
            bool permitted = CanOperate(home, other) && (route.Local ? OfficialRoadSystem.HasOfficialRoads(home) : !HasRailService(home, other));
            if (permitted && route.ReviewAtStop && !route.InTransit)
            {
                route.ReviewAtStop = false;
                route.NeedsRepair = true;
            }
            if (missingVehicle)
            {
                if (permitted && stopsMatch && !route.NeedsRepair && now >= route.ReadyAt)
                    wagon = TryBuild(route, start);
            }
            else if (wagon.kingdom != home.kingdom)
            {
                wagon.setKingdom(home.kingdom);
                connectionsDirty = true;
            }
            // 既处理途中断交，也处理停在对方城里和旧存档中已被标为待修的车。
            if (!route.Local && wagon?.isAlive() == true && ShouldReturn(route, wagon))
                BeginReturn(route, wagon);
            bool serving = !route.Returning && permitted && stopsMatch && !route.NeedsRepair && wagon?.isAlive() == true;
            if (serving && route.Local) districtCities.Add(home.id);
            if (serving != route.Serving)
            {
                route.Serving = serving;
                connectionsDirty = true;
            }
            if (serving && !route.InTransit && now >= route.ReadyAt)
                TryDepart(route, wagon, other, waiting);
        }
        if (removedRoute) RefreshMaintainedRoads();
        if (connectionsDirty) PublishStops();
        CancelUnavailableRequests(waiting);
        if (planning == null) ScheduleRoute(now);
    }

    /// <summary>只安排一条分帧选线，受阻路线优先。</summary>
    /// <param name="now">当前模拟时刻。</param>
    private void ScheduleRoute(double now)
    {
        foreach (var route in routes.Values)
        {
            if (!route.Returning || !route.NeedsRepair || now < route.ReadyAt || route.Wagon?.is_moving != false) continue;
            planning = PlanReturn(route, now);
            return;
        }
        foreach (var route in routes.Values)
        {
            if (route.Returning || route.Retiring || !route.NeedsRepair || now < route.ReadyAt ||
                !RailTrackRoutePlanner.HasPermission(route.Home?.kingdom, route.Other?.kingdom)) continue;
            if (route.Local ? !OfficialRoadSystem.HasOfficialRoads(route.Home) || !ValidStations(route) :
                !route.InTransit && !CanOperate(route.Home, route.Other)) continue;
            planning = PlanRoute(route, now);
            return;
        }

        var cities = World.world.cities.list;
        for (int i = 0; i < cities.Count; i++)
        {
            var from = cities[cityCursor++ % cities.Count];
            if (routes.ContainsKey(from.id) || !CanUseCity(from) || !from.hasEnoughResourcesFor(VehicleCost)) continue;
            var start = StopTile(Stop(from));
            if (start?.region?.island == null) continue;
            var target = cities.Where(city => city != from && CanOperate(from, city) && SightSystem.CanStartTrade(from.kingdom, city.kingdom) &&
                    !failedPairs.Contains(Pair(from, city)) && FindRoute(from, city) == null &&
                    StopTile(Stop(city))?.region?.island != null && !HasRailService(from, city))
                .OrderBy(city => Toolbox.SquaredDistTile(start, StopTile(Stop(city)))).ThenBy(city => city.id)
                .FirstOrDefault();
            if (target != null)
                planning = PlanRoute(new Route { Origin = from.id, Destination = target.id }, now, newRoute: true);
            return;
        }
    }

    /// <summary>先确定两端停靠点，再分帧寻找陆路。修复时从车辆实际所在地接回路线。</summary>
    /// <param name="route">新建或等待修复的商路。</param>
    /// <param name="now">本轮开始时刻。</param>
    /// <param name="newRoute">新建时检查两国通行许可，交付时重新检查。</param>
    private IEnumerator PlanRoute(Route route, double now, bool newRoute = false)
    {
        var home = route.Home;
        var other = route.Other;
        if (home?.isAlive() != true || other?.isAlive() != true ||
            newRoute && !SightSystem.CanStartTrade(home.kingdom, other.kingdom)) yield break;
        var fromStop = route.Start;
        var toStop = route.End;
        var start = StopTile(fromStop);
        var target = StopTile(toStop);
        route.ReadyAt = now + 15;
        if (!route.Local) failedPairs.Add(Pair(home, other));
        var wagon = route.Wagon;
        var owner = home.kingdom;
        var ownerData = owner?.data;
        if (ownerData == null || !owner.isAlive() ||
            start?.region?.island == null || target?.region?.island == null)
        {
            ReleasePassengers(wagon);
            yield break;
        }
        var middle = wagon?.isAlive() == true ? wagon.current_tile : null;
        var grade = CitySurfaceSystem.BridgeFor(home, other);
        var path = new List<WorldTile>();
        bool HasRouteOwner() => !route.Returning && home.kingdom == owner && owner.isAlive() && owner.data == ownerData &&
            (!route.Local || !route.Retiring && routes.TryGetValue(route.Key, out var current) && current == route);
        bool Allowed(WorldTile tile) => HasRouteOwner() && (CanTraverse(tile, owner) ||
            RoadBridge.CanSpan(tile, grade) && (tile.zone?.city?.kingdom is not { } landlord ||
                RailTrackRoutePlanner.HasPermission(owner, landlord))) &&
            !RoadConstruction.CoversDestination(tile, fromStop) && !RoadConstruction.CoversDestination(tile, toStop);
        bool repairFromRoad = middle != null && middle != start && middle != target;
        int wagonIndex = 0;
        foreach (object _ in IntercityRoads.Plan(start, repairFromRoad ? middle : target, path, Allowed))
        {
            yield return null;
            if (route.Returning) yield break;
        }
        if (path.Count == 0)
        {
            ReleasePassengers(route.Wagon);
            yield break;
        }

        if (repairFromRoad)
        {
            var onward = new List<WorldTile>();
            foreach (object _ in IntercityRoads.Plan(middle, target, onward, Allowed))
            {
                yield return null;
                if (route.Returning) yield break;
            }
            if (onward.Count == 0)
            {
                ReleasePassengers(route.Wagon);
                yield break;
            }
            wagonIndex = path.Count - 1;
            path.AddRange(onward.Skip(1));
        }
        else if (middle == target) wagonIndex = path.Count - 1;

        // 分帧期间城市可能被销毁并被原版复用，先按原编号确认两端仍在。
        if (path.Count < 2 || route.Home != home || route.Other != other ||
            !home.isAlive() || !other.isAlive() || !HasRouteOwner() ||
            newRoute && !SightSystem.CanStartTrade(owner, other.kingdom) ||
            (route.Local ? !OfficialRoadSystem.HasOfficialRoads(home) || !ValidStations(route) :
                route.InTransit ? !RailTrackRoutePlanner.HasPermission(owner, other.kingdom) : !CanOperate(home, other)) ||
            start != StopTile(route.Start) || target != StopTile(route.End) || !path.All(Allowed) ||
            !RoadBridge.BuildRoute(path, CitySurfaceSystem.BridgeFor(home, other)))
        {
            ReleasePassengers(route.Wagon);
            yield break;
        }

        // 官道无需等到造车。分批铺设，避免一帧内施工过多。
        if (route.Local)
        {
            int paved = 0;
            foreach (var tile in path)
            {
                if (!Allowed(tile) || tile.Type.liquid || !OfficialRoadSystem.HasOfficialRoads(home) ||
                    !ValidStations(route)) yield break;
                Pave(tile);
                if (++paved % 16 == 0) yield return null;
            }
            if (!HasRouteOwner()) yield break;
        }
        route.Tiles = path.Select(tile => tile.tile_id).ToArray();
        route.Position = wagonIndex;
        route.YieldTo = 0;
        if (!route.InTransit) route.Outbound = wagonIndex != path.Count - 1;
        route.NeedsRepair = false;
        route.ReadyAt = 0;
        routes[route.Key] = route;
        RefreshMaintainedRoads();
        RequestRefresh();
    }

    /// <summary>路线新增、修复或退役时更新需要维护的路面。</summary>
    private void RefreshMaintainedRoads()
    {
        maintainedRoads.Clear();
        foreach (var route in routes.Values) maintainedRoads.UnionWith(route.Tiles);
    }

    /// <summary>在起点支付一次造价并创建真实车辆。</summary>
    /// <param name="route">已经规划完成的商路。</param>
    /// <param name="station">本轮已确认与路线入口一致的起点建筑。</param>
    private static Actor TryBuild(Route route, Building station)
    {
        var start = GetTile(route, 0);
        if (!CanTraverse(start, route.Home.kingdom) || !route.Home.hasEnoughResourcesFor(VehicleCost)) return null;
        var wagon = World.world.units.createNewUnit(Actors.Wagon.id, start, pSpawnWithItems: false, pAdultAge: true);
        if (wagon == null) return null;
        wagon.setCity(route.Home);
        wagon.setHomeBuilding(station);
        route.Home.spendResourcesForBuildingAsset(VehicleCost);
        route.Vehicle = wagon.id;
        route.YieldTo = 0;
        route.Outbound = true;
        route.Position = 0;
        return wagon;
    }

    /// <summary>在停靠点优先载客，空车收货。初次勘路和对端有需求时允许空驶。</summary>
    /// <param name="route">已经到站的商路。</param>
    /// <param name="wagon">实际车辆。</param>
    /// <param name="other">目标端城市。</param>
    /// <param name="waiting">本轮已登记的候车需求。</param>
    private static void TryDepart(Route route, Actor wagon, City other, List<PortalRequest> waiting)
    {
        var from = route.Outbound ? route.Home : other;
        var to = route.Outbound ? other : route.Home;
        var pickup = route.Outbound ? route.Start : route.End;
        var dropoff = route.Outbound ? route.End : route.Start;
        bool carryingPassengers = wagon.getSimpleComponent<Boat>().hasPassengers();
        if (!route.Local) Autonomy.SettlementStock.Arrive(wagon, from, false);
        if (!carryingPassengers)
        {
            if (wagon.inventory.hasResources()) Deliver(route, wagon, from, pickup);
            if (!wagon.inventory.hasResources())
            {
                carryingPassengers = TryBoard(wagon, pickup, dropoff, waiting);
                if (!carryingPassengers)
                {
                    if (route.Local) DistrictFreight(pickup, dropoff, wagon);
                    else
                    {
                        LoadCargo(wagon, from, to);
                        if (wagon.inventory.hasResources()) Autonomy.SettlementStock.Depart(wagon, from, to);
                    }
                }
            }
            else if (!wagon.inventory.getResources().Any(cargo => cargo.Value.amount > 0 &&
                         RailwayFreightService.IsCargoResource(cargo.Key) && RailwayFreightService.HasRoom(to, cargo.Key)))
                return;
        }

        if (route.Opened && !carryingPassengers && !wagon.inventory.hasResources() &&
            !HasWaiting(dropoff, pickup, waiting) &&
            !(route.Local ? DistrictFreight(dropoff, pickup, null) : HasCargo(to, from))) return;

        // 等本轮所有发车决定完成后，统一登记占位并推进第一格。
        route.InTransit = true;
    }

    /// <summary>按保存的顺序单格移动，经过后才逐段铺路。</summary>
    /// <param name="route">正在执行的商路。</param>
    /// <param name="wagon">已经走完当前一格的车辆。</param>
    /// <param name="now">当前模拟时刻。</param>
    private void Advance(Route route, Actor wagon, double now)
    {
        var home = route.Home;
        var other = route.Other;
        if (home?.isAlive() != true || other?.isAlive() != true)
        {
            RequestRefresh();
            return;
        }
        var here = wagon.current_tile;
        var owner = home.kingdom;
        int end = route.Outbound ? route.Tiles.Length - 1 : 0;
        int direction = route.Outbound ? 1 : -1;
        if (route.YieldTo != 0 && ResumeAfterPassing(route, wagon, owner, now)) return;
        if (!route.Returning && !CanTraverse(here, owner))
        {
            DelayForRepair(route, wagon, now);
            return;
        }
        // 原版完成移动后才推进路线，存档可以停在一格开始或结束的位置。
        if (here != GetTile(route, route.Position))
        {
            int reached = route.Position + direction;
            if (route.Position == end || here != GetTile(route, reached))
            {
                DelayForRepair(route, wagon, now);
                return;
            }
            route.Position = reached;
        }
        if (!route.Returning) Pave(here);
        if (route.Position == end)
        {
            if (route.Returning && here != StopTile(Stop(home)))
            {
                DelayForRepair(route, wagon, now);
                return;
            }
            var city = route.Outbound ? other : home;
            ReleasePassengers(wagon);
            Deliver(route, wagon, city, route.Outbound ? route.End : route.Start);
            route.InTransit = false;
            route.Outbound = !route.Outbound;
            if (!route.Returning) route.Opened = true;
            route.Returning = false;
            route.ReadyAt = now + 3;
            return;
        }

        var next = GetTile(route, route.Position + direction);
        if (!CanDrive(route, next, owner) || !here.neighbours.Contains(next) || !RoadBridge.CanStep(here, next))
        {
            DelayForRepair(route, wagon, now);
            return;
        }
        // 进入前先确认另一侧能驶出，已在轨道上的车优先离开。
        if (next.top_type == TopTileTypes.TrainTrack)
        {
            int exitIndex = route.Position + 2 * direction;
            var exit = exitIndex >= 0 && exitIndex < route.Tiles.Length ? GetTile(route, exitIndex) : null;
            if (exit == null || exit.x + here.x != 2 * next.x || exit.y + here.y != 2 * next.y ||
                !CanDrive(route, exit, owner) || exit.top_type == TopTileTypes.TrainTrack)
            {
                DelayForRepair(route, wagon, now);
                return;
            }
            if (TrainTransportSystem.CrossingClosed(next)) return;
        }
        if (here.top_type != TopTileTypes.TrainTrack &&
            (WaitForForeignWagon(route, wagon, next) || WaitForWagon(route, wagon, next, direction))) return;
        // 先清理挡路的墙和建筑，车辆才有路可以驶入。
        if (!route.Returning && (next.Type.wall || next.building != null)) Pave(next);
        Move(route, wagon, next);
    }

    /// <summary>从车辆所在位置尝试绕行。撤离中或仍在桥上的乘客留在车内。</summary>
    /// <param name="route">被截断的商路。</param>
    /// <param name="wagon">停在受阻路段的车辆。</param>
    /// <param name="now">当前模拟时刻。</param>
    private static void DelayForRepair(Route route, Actor wagon, double now)
    {
        route.NeedsRepair = true;
        route.Serving = false;
        route.ReadyAt = now;
        if (!route.Returning && !RoadBridge.IsDeck(wagon.current_tile) && !IsOpenGround(wagon.current_tile))
            ReleasePassengers(wagon);
        RequestRefresh();
    }

    /// <summary>把车辆路线铺成路，沿用普通筑路的拆占规则。</summary>
    /// <param name="tile">车辆刚走完的一格。</param>
    private static void Pave(WorldTile tile)
    {
        if (tile.top_type != TopTileTypes.TrainTrack && (!RoadConstruction.IsRoad(tile) || tile.building != null))
            MapAction.createRoadTile(tile);
    }

    /// <summary>读取保存路线中的一格。</summary>
    /// <param name="route">所属商路。</param>
    /// <param name="index">路线中的顺序编号。</param>
    private static WorldTile GetTile(Route route, int index) => World.world.tiles_list[route.Tiles[index]];

    /// <summary>在有通行权的陆地上选择可以铺路的地格。</summary>
    /// <param name="tile">待通行的地块。</param>
    /// <param name="country">实际发车国家。</param>
    private static bool CanTraverse(WorldTile tile, Kingdom country) =>
        (RailwayCrossing.IsDeck(tile) ? RailTrackRoutePlanner.IsSafeGround(tile) : OfficialRoadSystem.CanTraverse(tile, country)) &&
        HasAccess(tile, country);

    /// <summary>常规运输经过外国领地时需要双向友好。</summary>
    /// <param name="tile">车辆所在或即将进入的地块。</param>
    /// <param name="country">发车国。</param>
    private static bool HasAccess(WorldTile tile, Kingdom country) =>
        tile.zone?.city?.kingdom is not { } owner || RailTrackRoutePlanner.HasPermission(country, owner);

    /// <summary>停车与普通通行共用陆地安全条件。</summary>
    /// <param name="tile">准备检查的地块。</param>
    private static bool IsOpenGround(WorldTile tile) => RailTrackRoutePlanner.IsSafeGround(tile) &&
        tile.top_type != TopTileTypes.TrainTrack &&
        tile.top_type?.wall != true && tile.top_type?.farm_field != true && (tile.building == null || tile.building.asset.flora);

    /// <summary>取已完工的篝火作为早期城市的停靠标记。</summary>
    /// <param name="city">要找站点的城市。</param>
    private static Building Stop(City city) => AdministrativeStop(city) ?? city?.getBuildingOfType("type_bonfire");

    /// <summary>在篝火外选停靠点，为路肩留出空间。</summary>
    /// <param name="stop">作为站点的篝火。</param>
    internal static WorldTile StopTile(Building stop) => stop?.current_tile == null ? null : RoadConstruction.Entrance(stop, stop.current_tile);

    /// <summary>只有开启政策且至少十人的城市参与自动开辟与运营。</summary>
    /// <param name="city">接受服务的城市。</param>
    private static bool CanUseCity(City city) => city != null && city.isAlive() &&
        Autonomy.PopulationRegister.Residents(city) >= MinimumPopulation && KingdomPolicyService.AllowsLogistics(city.kingdom);

    /// <summary>两端有物流政策并允许彼此通行时可以发车。</summary>
    /// <param name="from">商路起点。</param>
    /// <param name="to">商路另一端。</param>
    private static bool CanOperate(City from, City to) => CanUseCity(from) && CanUseCity(to) &&
        RailTrackRoutePlanner.HasPermission(from.kingdom, to.kingdom);

    /// <summary>有可承担客运的铁路服务后，马车停靠等待。</summary>
    /// <param name="from">原商路起点。</param>
    /// <param name="to">原商路另一端。</param>
    private static bool HasRailService(City from, City to)
    {
        var first = from.getBuildingOfType(Buildings.TrainStation.type);
        var last = to.getBuildingOfType(Buildings.TrainStation.type);
        return first != null && last != null &&
            !float.IsPositiveInfinity(TrainTransportSystem.Instance.EstimatePickup(first.id, from.kingdom.id)) &&
            RailwayRouteService.Find(first.id, last.id, from.kingdom.id, false,
                RailwayFleetService.PassengerLength(from.kingdom.id), forService: true) != null;
    }

    /// <summary>一对城市共同使用一条双向商路。</summary>
    /// <param name="from">任意一端的城市。</param>
    /// <param name="to">另一端的城市。</param>
    private Route FindRoute(City from, City to)
    {
        if (routes.TryGetValue(from.id, out var forward) && forward.Destination == to.id) return forward;
        return routes.TryGetValue(to.id, out var back) && back.Destination == from.id ? back : null;
    }

    /// <summary>按编号排序，两个方向按同一条商路处理。</summary>
    /// <param name="from">任意一端的城市。</param>
    /// <param name="to">另一端的城市。</param>
    private static (long, long) Pair(City from, City to) =>
        from.id < to.id ? (from.id, to.id) : (to.id, from.id);
}
