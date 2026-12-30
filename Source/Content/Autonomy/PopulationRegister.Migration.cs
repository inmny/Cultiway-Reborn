using System;
using ai.behaviours;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Railways;
using Cultiway.Core;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>本地和援建均只能对实际开工且仍属本城的项目交付劳动。</summary>
    private static bool AdvanceSite(City city, Building site, int months)
    {
        if (site == null || months <= 0 || !site.isAlive() || !site.isUnderConstruction() ||
            !VillageDuties.VillageDutyService.SafeWorkSite(city, site.current_tile)) return false;
        if (site.updateBuild(months))
        {
            if (city.under_construction_building == site) city.under_construction_building = null;
            city.setStatusDirty();
        }
        return true;
    }

    /// <summary>沿用流民在册与保存逻辑。出发后只在途中计人口，返航或到站才交回一座城市。</summary>
    private sealed partial class Census
    {
        /// <summary>迁居的原城、目的地和预计到站月份。普通流民三项为空。</summary>
        public long Departure, DestinationCity, ArrivalMonth;
        /// <summary>从村庄出发的运输方式。</summary>
        public Passage Transport;
        /// <summary>运力跟随在途批次存读。旧档零值保留通路复查。</summary>
        public long Carrier;
        /// <summary>同月只接受一支施工队。</summary>
        public long Assisted;
        /// <summary>首批家庭安家期间不立即反向外迁。</summary>
        public long SettlingUntil;
    }

    /// <summary>有陆路时允许步行，长程优先使用有余座的运营线路。</summary>
    internal enum Passage { None, Road, Rail, Sea }

    /// <summary>直接由在途成员推导，途中死亡、抵达、撤销或换档均不需要额外释放计数。</summary>
    internal static int ReservedSeats(long carrier)
    {
        if (carrier <= 0) return 0;
        int reserved = Organizations.Registry.Current.Chartered(carrier) ? 32 : 0;
        foreach (var group in Refugees())
            if (group.Carrier == carrier && group.DestinationCity != 0)
                foreach (var row in group.Residents) reserved += row.People;
        return reserved;
    }

    /// <summary>两个完工港口须连接同一水域，只有运输船可以接人。</summary>
    private static bool SeaLink(City source, City target) => SeaCarrier(source, target, 0) != 0;

    /// <summary>批次整船包用，排除已有渡运任务、乘客和不同水域的船。返回长期保存的原版编号。</summary>
    private static long SeaCarrier(City source, City target, long booked) =>
        FindVessel(source,target,booked,out _,out _,out _,out _);

    internal static long FindVessel(City source, City target, long booked, out Building from, out Building to,
        out WorldTile start, out WorldTile end, Func<WorldTile,WorldTile,bool> usable = null)
    {
        from = to = null;
        start = end = null;
        if (!source.hasTransportBoats()) return 0;
        foreach (var port in source.buildings)
        {
            if (!port.asset.docks || !port.isUsable() || port.isUnderConstruction() || port.component_docks?.tiles_ocean == null) continue;
            foreach (var pier in target.buildings)
            {
                if (!pier.asset.docks || !pier.isUsable() || pier.isUnderConstruction() || pier.component_docks?.tiles_ocean == null) continue;
                foreach (var a in port.component_docks.tiles_ocean)
                foreach (var b in pier.component_docks.tiles_ocean)
                {
                    if (a.region?.island == null || b.region?.island != a.region.island || !a.Type.ocean || !b.Type.ocean) continue;
                    if (usable != null && !usable(a,b)) continue;
                    foreach (var ship in source._boats)
                    {
                        if (!ship.isAlive() || !ship.asset.is_boat_transport || ship.city != source ||
                            ship.current_tile?.region?.island != a.region.island ||
                            (booked > 0 ? ship.id != booked : ReservedSeats(ship.id) > 0)) continue;
                        var boat = ship.getSimpleComponent<Boat>();
                        if (boat != null && boat.taxi_request == null && !boat.hasPassengers() &&
                            Core.Pathfinding.PortalManager.GetRequestForDriver(ship) == null)
                        {
                            from = port;
                            to = pier;
                            start = a;
                            end = b;
                            return ship.id;
                        }
                    }
                }
            }
        }
        return 0;
    }

    /// <summary>本月可用民用运力。相同起点一次只派出一队，途中再次检查通路。</summary>
    private static Passage Connection(City source, City target, out int capacity)
    {
        capacity = 0;
        if (source?.kingdom == null || source == target || source.kingdom != target?.kingdom ||
            source.getTile() is not { } start || target.getTile() is not { } end) return Passage.None;
        capacity = RailwayRouteService.SeatsBetween(source, target);
        if (capacity > 0) return Passage.Rail;
        if (start.isSameIsland(end) && start.reachableFrom(end))
        {
            capacity = int.MaxValue;
            return Passage.Road;
        }
        if (!SeaLink(source, target)) return Passage.None;
        capacity = 32;
        return Passage.Sea;
    }

    /// <summary>新城初建缺乏仓库时先送实物，住宅可用后按普通迁居装载。</summary>
    internal static void FoundSettlement(City source, City target)
    {
        if (source == null || target == null || !WorldLawLibrary.world_law_civ_migrants.isEnabled() ||
            Connection(source, target, out _) == Passage.None) return;
        var book = Local(source);
        double supply = Math.Min(32, Math.Floor(book.Flour - 3 * LocalNeed(source, book)));
        if (supply <= 0) return;
        var town = Local(target);
        if (town.Count == 0) town.Month = book.Month;
        book.Flour -= supply;
        book.Shipped += supply;
        town.Flour += supply;
        town.Received += supply;
        int space = Math.Min(12, Beds(target) - Residents(target));
        if (space > 0 && town.Month == book.Month) Depart(source, book, target, space);
        Store(source, book);
        Store(target, town);
    }

    /// <summary>母城派空闲劳工帮助同国新聚落完成首批建筑。选址和建造仍经过原版建筑订单。</summary>
    private static void AssistOutpost(City source, Census book)
    {
        if (source.kingdom == null || book.Adults - book.Jobs < 4 || source.isInDanger() ||
            !WorldLawLibrary.world_law_civ_migrants.isEnabled() || !WorldLawLibrary.world_law_kingdom_expansion.isEnabled()) return;
        foreach (var city in source.kingdom.getCities())
        {
            if (city == source || !city.isAlive() || city.isInDanger() || city.zones.Count == 0 ||
                Residents(city) > 30 || city.getTile() == null || city.getActorAsset() == null ||
                Connection(source, city, out _) == Passage.None) continue;
            var target = Local(city);
            if (target.Assisted == book.Month) continue;
            bool housing = Beds(city) - Residents(city) < 4;
            bool processing = target.Grain + city.getResourcesAmount(FamilyFarming.FamilyFarmService.RawGrainId) > 0 &&
                city.countBuildingsType("type_windmill", false) == 0;
            var site = city.under_construction_building;
            if (site == null || !site.isAlive() || !site.isUnderConstruction())
            {
                if (!housing && !processing && city.storages.Count > 0) continue;
                var orders = AssetManager.city_build_orders.get(city.getActorAsset().build_order_template_id);
                if (orders == null) continue;
                foreach (var order in orders.list)
                {
                    if (order.upgrade) continue;
                    var asset = order.getBuildingAsset(city);
                    if (asset == null || asset.docks || (processing ? !asset.needs_farms_ground : housing ? asset.housing_slots <= 0 : !asset.storage) ||
                        !CityBehBuild.canUseBuildAsset(order,city) || !source.hasEnoughResourcesFor(asset.cost)) continue;
                    var zones = new List<TileZone>();
                    CityBehBuild.fillPossibleZones(asset, city, zones);
                    if (zones.Count == 0) continue;
                    var tile = CityBehBuild.tryToBuildInZones(zones, asset, city);
                    if (tile == null || asset.needs_farms_ground && !CityBehBuild.checkFarmGround(tile, asset, city)) continue;
                    site = World.world.buildings.addBuilding(asset, tile);
                    if (site == null) continue;
                    site.setUnderConstruction();
                    city.under_construction_building = site;
                    source.spendResourcesForBuildingAsset(asset.cost);
                    break;
                }
            }
            if (!AdvanceSite(city, site, 4)) continue;
            target.Assisted = book.Month;
            book.Jobs += 4;
            break;
        }
    }

    /// <summary>国王沿用原版选址和开拓行为。城镇能否自立由全部居民和实际成年劳力共同决定。</summary>
    internal static bool NeedsSettlers(City city) => Residents(city) <= 30 || city.status.population_adults < 12;

    /// <summary>离开母城后按经过的月份消耗路粮。原城、目的地和运力在抵达时复核。</summary>
    private static bool Land(Census group, long month)
    {
        if (group.DestinationCity == 0) return false;
        if (group.Month != month || month < group.ArrivalMonth) return true;
        var source = World.world.cities.get(group.Departure);
        var target = World.world.cities.get(group.DestinationCity);
        int size = group.Residents.Sum(r => r.People);
        bool Connected() => group.Transport switch
        {
            Passage.Rail when group.Carrier > 0 => RailwayRouteService.FindSeats(source, target, group.Carrier, out _) >= size,
            Passage.Sea when group.Carrier > 0 => SeaCarrier(source, target, group.Carrier) == group.Carrier,
            Passage.Road => source.getTile() is { } a && target.getTile() is { } b && a.isSameIsland(b) && a.reachableFrom(b),
            _ => Connection(source, target, out _) == group.Transport
        };
        bool delivered = source?.isAlive() == true && target?.isAlive() == true && source.kingdom?.id == group.Country &&
            !target.isInDanger() && WorldLawLibrary.world_law_civ_migrants.isEnabled() &&
            Beds(target) - Residents(target) >= size && Connected();
        var home = delivered ? target : source;
        if (home?.isAlive() != true || home.kingdom?.id != group.Country || home.isInDanger())
        {
            group.DestinationCity = 0;
            return false;
        }
        var book = Local(home);
        if (book.Count > 0 && book.Month != month) return true;
        book.Month = month;
        book.Residents.AddRange(group.Residents);
        book.Arrived += size;
        if (delivered)
        {
            book.SettlingUntil = month + 6;
            RememberArrival(source,target,group,size);
        }
        group.Residents.Clear();
        Store(home, book);
        return true;
    }

    /// <summary>有成对关系的家庭整户迁入，独立大批次才按连续编号分段。目的地无需逐个创建实体。</summary>
    private static int TakeTravellers(Census from, Census target, int room)
    {
        int remaining = room;
        int year = (int)(from.Month / 12 + 1);
        bool Eligible(Cohort row) => row.People > 0 && !row.HasDeadline && row.SectId <= 0 && row.Partner <= 0 && row.PoisonTicks == 0;
        bool Worker(Cohort row) => year - row.Year >= row.Adult && year - row.Year < row.Lifespan * .85 && row.Wounds < 50;
        var bound = new HashSet<long>();
        if (from.Residents.Any(r => r.Spouse > 0))
        {
            foreach (var family in from.Residents.Where(r => r.Home > 0).GroupBy(r => r.Home))
            {
                if (remaining == 0) break;
                if (!family.Any(r => r.Spouse > 0)) continue;
                bound.Add(family.Key);
                if (!family.All(Eligible) || !family.Any(Worker)) continue;
                int size = family.Sum(r => r.People);
                if (size > remaining || family.Any(r => r.Spouse > 0 && !family.Any(other => other.Contains(r.Spouse)))) continue;
                foreach (var row in family) target.Residents.Add(row.Take(row.People));
                remaining -= size;
            }
        }
        for (int pass = 0; pass < 2 && remaining > 0; pass++)
        foreach (var row in from.Residents)
        {
            if (!Eligible(row) || row.Spouse > 0 || bound.Contains(row.Home) || Worker(row) != (pass == 0)) continue;
            int moved = Math.Min(remaining, row.People);
            target.Residents.Add(row.Take(moved));
            remaining -= moved;
            if (remaining == 0) break;
        }
        return room - remaining;
    }

    /// <summary>安全的短程相邻迁居当月交接。远程按真实出发人数预付在途月份的口粮。</summary>
    private static bool Depart(City city, Census book, City destination, int limit)
    {
        var route = Connection(city, destination, out int seats);
        if (route == Passage.None) return false;
        long carrier = 0;
        if (route == Passage.Rail)
        {
            seats = RailwayRouteService.FindSeats(city, destination, 0, out carrier);
            if (seats <= 0) return false;
        }
        if (route == Passage.Sea)
        {
            carrier = SeaCarrier(city, destination, 0);
            if (carrier == 0) return false;
        }
        if (book.Residents.Count == 0 || !WorldLawLibrary.world_law_civ_migrants.isEnabled() || destination.isInDanger()) return false;
        var target = Local(destination);
        if (target.Count > 0 && target.Month != book.Month) return false;
        var traffic = Refugees();
        if (traffic.Any(r => r.Departure == city.id && r.DestinationCity != 0)) return false;
        int reserved = traffic.Where(r => r.DestinationCity == destination.id).Sum(r => r.Residents.Sum(h => h.People));
        int room = Math.Min(Math.Min(limit, seats), Beds(destination) - Residents(destination) - reserved);
        if (room <= 0) return false;
        int duration = route switch
        {
            Passage.Rail => 1,
            Passage.Sea => 3,
            _ => city.neighbours_cities_kingdom.Contains(destination) ? 0 : 2
        };
        // 稳定供养的母城预付首个生产年度。随身口粮在家庭拆分、途中和到站后只消耗一次。
        bool settle = book.Flour > LocalNeed(city, book) * 6 && (target.Count < 30 || target.Flour < target.Need * 3);
        int months = duration + (settle ? 12 : 0);
        double food = Math.Max(0, book.Flour - (settle ? LocalNeed(city, book) * 3 : 0));
        if (months > 0 && WorldLawLibrary.world_law_hunger.isEnabled())
        {
            double ration = book.Residents.Max(row => Demand(row, World.world.subspecies.get(row.Subspecies)) / Math.Max(1, row.People)) * months;
            if (ration > 0) room = (int)Math.Min(room, Math.Floor(food / ration));
        }
        if (room <= 0) return false;
        var group = new Census { Departure = city.id, DestinationCity = destination.id, Month = book.Month,
            Country = city.kingdom.id, LastTile = city.getTile().tile_id, Transport = route, Carrier = carrier, ArrivalMonth = book.Month + duration };
        int taken = TakeTravellers(book, group, room);
        if (taken == 0) return false;
        if (WorldLawLibrary.world_law_hunger.isEnabled() && months > 0)
        {
            foreach (var row in group.Residents)
            {
                double paid = Math.Min(book.Flour, Demand(row, World.world.subspecies.get(row.Subspecies)) * months);
                row.Rations += 4 * paid;
                book.Flour -= paid;
                book.Shipped += paid;
            }
        }
        book.Moved += taken;
        if (duration == 0)
        {
            target.Month = book.Month;
            target.Residents.AddRange(group.Residents);
            target.Arrived += taken;
            RememberArrival(city,destination,group,taken);
            target.SettlingUntil = book.Month + 6;
            Store(destination, target);
            return true;
        }
        Recount(group, group.Country);
        traffic.Add(group);
        StoreRefugees();
        return true;
    }
}
