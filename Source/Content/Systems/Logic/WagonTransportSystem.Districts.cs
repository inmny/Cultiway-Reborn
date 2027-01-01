using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Administration;
using Cultiway.Content.Railways;
using Cultiway.Content.VillageMilitary;

namespace Cultiway.Content.Systems.Logic;

/// <summary>同城不同站的官道复用原商路的分帧选线、过桥、会车和上下客。</summary>
public sealed partial class WagonTransportSystem
{
    private const string LocalKey = "cw.content.city.district_routes";
    private double nextDistrictCheck;
    private readonly HashSet<long> districtCities = new();

    /// <summary>只使用仍在原城、已完工且有实际位置的车站。</summary>
    /// <param name="station">准备停靠的建筑。</param>
    /// <param name="city">该站所属城市。</param>
    private static bool ValidStation(Building station, City city) => city != null && station?.current_tile != null &&
        station.city == city && station.isUsable() && !station.isUnderConstruction();

    /// <summary>在官道施工之前确认两座篝火仍然可用。</summary>
    /// <param name="route">准备施工的线路。</param>
    private static bool ValidStations(Route route) =>
        ValidStation(route.Start, route.Home) && ValidStation(route.End, route.Other);

    /// <summary>对外线路固定接入最高一级驻地，避免随建筑登记顺序更换站点。</summary>
    internal static Building AdministrativeStop(City city)
    {
        if (city == null) return null;
        var state = VillageMilitaryService.FindCachedState(city.id);
        return state?.Policy.Administration.Enabled == true && state.Districts.Root() is { } root
            ? Station(city, state, root) : null;
    }

    /// <summary>在已有村火中选最靠近驻地的一个。旧城多余的篝火不设重复车站。</summary>
    private static Building Station(City city, VillageMilitaryData state, District office)
    {
        var fires = city.getBuildingListOfType("type_bonfire");
        if (fires == null || !state.Local.Owners.ContainsKey(office.Center)) return null;
        var center = World.world.zone_calculator.getZoneByID(office.Center).centerTile;
        Building best = null;
        int distance = int.MaxValue;
        foreach (var fire in fires)
        {
            if (!fire.isUsable() || fire.isUnderConstruction() || fire.current_tile == null ||
                !state.Local.Owners.TryGetValue(fire.current_tile.zone.id, out var village) ||
                state.Districts.Manager(village) != office) continue;
            int d = Toolbox.SquaredDistTile(fire.current_tile, center);
            if (d < distance || d == distance && fire.id < best.id) { best = fire; distance = d; }
        }
        return best;
    }

    /// <summary>只登记已有两处不同站点的线路。行政变化时先放客和退货，再撤销旧线。</summary>
    private void SyncDistrictRoutes(double now)
    {
        nextDistrictCheck = now + 8;
        var expected = new Dictionary<long, (City city, long end)>();
        districtCities.Clear();
        foreach (var city in World.world.cities.list)
        {
            if (!OfficialRoadSystem.HasOfficialRoads(city)) continue;
            var state = VillageMilitaryService.FindCachedState(city.id);
            if (state?.Policy.Administration.Enabled != true || state.Local.Owners.Count == 0) continue;
            var stops = state.Districts.Settlements().ToDictionary(a => a, a => Station(city, state, a));
            foreach (var (from, to) in state.Districts.Links())
            {
                if (stops[from] is not { } start || stops[to] is not { } end || start == end) continue;
                expected[start.id] = (city, end.id);
            }
        }
        bool changed = false;
        foreach (var route in routes.Values.Where(r => r.Local).ToArray())
        {
            var city = route.Home;
            if (city == null || !city.isAlive()) continue;
            var state = VillageMilitaryService.FindCachedState(city.id);
            // 载入世界后，等待原存档的村界和户籍恢复。
            if (state == null || state.Policy.Administration.Enabled && state.Local.Month < 0) continue;
            if (expected.TryGetValue(route.StartFire, out var link) && link.city == city && link.end == route.EndFire)
            {
                expected.Remove(route.StartFire);
                if (route.Retiring) { route.Retiring = false; route.NeedsRepair = true; }
                if (route.Serving) districtCities.Add(city.id);
                if (!route.InTransit && !route.NeedsRepair &&
                    route.Tiles.Any(i => !RoadConstruction.IsRoad(World.world.tiles_list[i]) &&
                        World.world.tiles_list[i].top_type != TopTileTypes.TrainTrack))
                    route.NeedsRepair = true;
                continue;
            }
            if (route.Wagon is { } wagon && wagon.isAlive())
            {
                route.Serving = route.InTransit = false;
                route.NeedsRepair = true;
                connectionsDirty = true;
                ReleasePassengers(wagon);
                UnloadCargo(wagon, city);
                if (wagon.inventory.hasResources())
                {
                    route.Retiring = true;
                    expected.Remove(route.StartFire);
                    continue;
                }
                wagon.die(true);
            }
            routes.Remove(route.Key);
            changed = true;
        }
        foreach (var pair in expected)
        {
            var city = pair.Value.city;
            var route = new Route { Origin = city.id, Destination = city.id, StartFire = pair.Key,
                EndFire = pair.Value.end, NeedsRepair = true };
            if (routes.ContainsKey(route.Key)) continue;
            routes.Add(route.Key, route);
            changed = true;
        }
        if (!changed) return;
        connectionsDirty = true;
        RefreshMaintainedRoads();
    }

    /// <summary>使用本驻地内的正式仓库，未建仓库时由村火代管。所有库存仍统一计入全县。</summary>
    private static Building Store(Building fire)
    {
        if (fire?.city is not { } city || !fire.isUsable() || fire.isUnderConstruction()) return null;
        var state = VillageMilitaryService.FindCachedState(city.id);
        if (state == null || !state.Local.Owners.TryGetValue(fire.current_tile.zone.id, out var village)) return null;
        var office = state.Districts.Manager(village);
        foreach (var store in city.stockpiles)
            if (store.isUsable() && !store.isUnderConstruction() && store.resources != null &&
                state.Local.Owners.TryGetValue(store.current_tile.zone.id, out var home) &&
                state.Districts.Manager(home) == office) return store;
        fire.data.resources ??= new CityResources();
        if (!city.storages.Contains(fire)) city.storages.Add(fire);
        return fire;
    }

    /// <summary>比较两站实存粮食和建材，只从多的一侧调往少的一侧。空车参数仅查询需求。</summary>
    private static bool DistrictFreight(Building from, Building to, Actor wagon)
    {
        var source = Store(from);
        var target = Store(to);
        if (source == null || target == null || source == target || source.city != target.city) return false;
        int left = CargoCapacity;
        foreach (var key in source.resources.getKeys().ToArray())
        {
            if (!RailwayFreightService.IsCargoResource(key)) continue;
            int before = source.getResourcesAmount(key);
            int amount = Math.Min(left, (before - target.getResourcesAmount(key)) / 2);
            amount = Math.Min(amount, Autonomy.SettlementStock.Available(source.city, key));
            amount = Math.Min(amount, AssetManager.resources.get(key).maximum - target.getResourcesAmount(key));
            if (amount < 2) continue;
            if (wagon == null) return true;
            source.takeResource(key, amount);
            int loaded = before - source.getResourcesAmount(key);
            if (loaded <= 0) continue;
            wagon.addToInventory(key, loaded);
            left -= loaded;
            if (left == 0) break;
        }
        if (left < CargoCapacity) source.city._storage_version++;
        return left < CargoCapacity;
    }

    /// <summary>本地货物按到站仓库实际增加量扣除。站点失效或满仓则交回统一仓储。</summary>
    private static void Deliver(Route route, Actor wagon, City city, Building stop)
    {
        if (route.Returning) Autonomy.SettlementStock.Arrive(wagon, city, false);
        if (!wagon.inventory.hasResources()) return;
        if (route.Local && stop?.city == city && Store(stop) is { } store)
        {
            foreach (var item in wagon.inventory.getResources().ToArray())
            {
                if (item.Value.amount <= 0 || !RailwayFreightService.IsCargoResource(item.Key)) continue;
                int received = Autonomy.SettlementStock.Deliver(store, item.Key, item.Value.amount,
                    AssetManager.resources.get(item.Key).maximum);
                if (received <= 0) continue;
                wagon.takeFromInventory(item.Key, received);
                city._storage_version++;
            }
        }
        if (UnloadCargo(wagon, city) && route.InTransit && !route.Local && !route.Returning)
            Autonomy.SettlementStock.Arrive(wagon, city, true);
    }
}
