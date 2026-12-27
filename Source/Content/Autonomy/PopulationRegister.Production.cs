using System.Linq;
using Cultiway.Core;
using System;
using System.Collections.Generic;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.VillageDuties;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    internal static double StoredGrain(City city) => Local(city).Grain;
    internal static bool HasGrain(City city) => StoredGrain(city) >= 1;

    /// <summary>按住宅区块汇总托管家庭。只遍历存储段，不展开成员。</summary>
    internal static void CountByBlock(City city, Dictionary<int, Administration.DistrictBlock> blocks)
    {
        if (blocks.Count == 0) return;
        var center = city.getTile()?.zone?.id ?? -1;
        if (!blocks.TryGetValue(center, out var first)) first = blocks.Values.OrderBy(b => b.Id).First();
        int year = WorldCalendar.Year(World.world.getCurWorldTime());
        foreach (var row in Local(city).Residents)
        {
            if (row.People <= 0) continue;
            if (!blocks.TryGetValue(row.Domicile - 1, out var block)) block = first;
            block.Residents += row.People;
            block.Delegated += row.People;
            if (year - row.Year >= row.Adult) block.Adults += row.People;
        }
    }

    /// <summary>保留托管家庭的田契。</summary>
    internal static void IncludeOwners(City city, HashSet<long> owners)
    {
        foreach (var row in Local(city).Residents)
        {
            if (row.People <= 0) continue;
            if (row.Home != 0) owners.Add(row.Home);
            if (row.Identity != null || row.Home == 0) owners.Add(-row.IdAt(0));
        }
    }

    /// <summary>一批加工先占用本仓空位，溢出交到扩建仓。原料与成品一比一转换。</summary>
    internal static int ProcessGrain(Building store, int requested)
    {
        var city = store.city;
        var book = Local(city);
        int raw = store.getResourcesAmount(FamilyFarmService.RawGrainId);
        if (raw <= 0 && book.Grain < 1) return 0;
        if (raw > 0) raw = Math.Min(raw, SettlementStock.Available(city, FamilyFarmService.RawGrainId));
        int amount = (int)Math.Min(requested, raw + book.Grain);
        if (amount <= 0) return 0;
        int limit = Math.Min(ResourceLibrary.wheat.storage_max, Math.Max(2, OnRoll(city) / Math.Max(1, book.Stores)));
        int placed = SettlementStock.Deliver(store, "wheat", amount, raw > 0 ? ResourceLibrary.wheat.storage_max : limit);
        // 在扩建仓内就地加工不用新增仓位。普通仓的原粮只有成品入库后才能扣除。
        int local = Math.Min(placed, raw);
        int bulk = (int)Math.Min(book.Grain, amount - local);
        if (local > 0) store.takeResource(FamilyFarmService.RawGrainId, local);
        book.Grain -= bulk;
        book.Flour += local + bulk - placed;
        if (placed > 0) city._storage_version++;
        book.Milled += local + bulk;
        if (FamilyFarmService.MillingRate(store) == 1) book.HandGround += local + bulk;
        book.Dirty |= local + bulk > 0;
        return local + bulk;
    }

    /// <summary>一人一个麦束的临时周转量，合计不超过一座基础仓房。已有存量不因减员消失。</summary>
    private static int CarrySpace(City city) =>
        FamilyFarmService.BundleSize * Math.Clamp(Residents(city), 1, 128 / FamilyFarmService.BundleSize);

    /// <summary>在手交付或手磨共用一处核销。已经加工的粮食只转交，原粮每工次处理一份。</summary>
    internal static int HandOver(City city, Actor worker, int shifts)
    {
        var book = Local(city);
        if (shifts <= 0 || worker == null && !VillageDutyService.SafeWorkSite(city, city.getTile())) return 0;
        bool raw = worker == null || worker.inventory.getResource(FamilyFarmService.RawGrainId) > 0;
        int count;
        if (worker == null)
        {
            count = (int)Math.Min(shifts, book.Grain);
            book.Grain -= count;
        }
        else
        {
            if (worker.city != city || !VillageDutyService.SafeWorkSite(city, worker.current_tile)) return 0;
            string id = raw ? FamilyFarmService.RawGrainId : "wheat";
            int free = (int)Math.Max(0, CarrySpace(city) - book.Grain - book.Flour);
            count = Math.Min(free, Math.Min(worker.inventory.getResource(id), raw ? shifts : FamilyFarmService.BundleSize));
            if (count > 0) worker.takeFromInventory(id, count);
        }
        if (count <= 0) return 0;
        book.Flour += count;
        book.Dirty = true;
        if (raw)
        {
            book.Milled += count;
            book.HandGround += count;
            Core.Testing.ExperimentSession.Current?.Add("farm.portableMill", count);
        }
        return count;
    }

    /// <summary>一次工序只按实际交付量计工。工位已被现场农民认领时保留到动作结束。</summary>
    private static void Grind(City city, Census book, bool powered, ref int shifts)
    {
        if (!powered && book.Stores == 0)
        {
            int amount = HandOver(city, null, shifts);
            shifts -= amount;
            book.Processed += amount;
            return;
        }
        foreach (var store in city.storages)
        {
            if (shifts <= 0) return;
            int rate = FamilyFarmService.MillingRate(store);
            if ((rate > 1) != powered || !UsableStore(city, store)) continue;
            int places = FamilyFarmService.OpenMillPlaces(store);
            int amount = Crafting.Workload.Throughput(shifts, places, rate);
            int made = FamilyFarmService.MillGrain(store, amount);
            shifts -= (made + rate - 1) / rate;
            book.Processed += made;
        }
    }

    private static bool UsableStore(City city, Building store) => store.city == city && store.isUsable() &&
        !store.isUnderConstruction() && VillageDutyService.SafeWorkSite(city, store.current_tile);

    /// <summary>读取原版实体麦株。旧存档中没有地块的在田面积，仅在空闲农田上认领一次。</summary>
    private static void FarmEstate(City city, Census book, int labour)
    {
        book.Stores = book.Stations = book.Fields = 0;
        foreach (var store in city.storages)
        {
            if (!UsableStore(city, store)) continue;
            book.Stores++;
            book.Stations += FamilyFarmService.OpenMillPlaces(store) * FamilyFarmService.MillingRate(store);
        }
        var state = FamilyFarmService.State(city);
        double need = LocalNeed(city, book);
        double available = city.getTotalFood() + book.Flour;
        // 在场劳力只填补缺口。同一个月已在城册工作的人不能再提供额外工时。
        double target = Math.Max(16, need * 15 + OnRoll(city));
        double shortage = Math.Max(0, target - available);
        int wanted = (int)Math.Min(64, Math.Ceiling(shortage / ShiftsPerMonth));
        int crew = FamilyFarmService.Delegate(state, book.Month, Math.Max(0, wanted - labour));
        int registered = labour;
        labour = (int)Math.Min(int.MaxValue, (long)labour + crew);
        int shifts = (int)Math.Min(int.MaxValue, (long)labour * ShiftsPerMonth);
        int initial = shifts;
        if (book.Grain >= 1 && book.Flour < Math.Max(1, need * 3) && available < need)
        {
            Grind(city, book, true, ref shifts);
            Grind(city, book, false, ref shifts);
        }
        bool processed = shifts != initial;
        // 从本月已经应征的真实工次中划拨一个工月，保留一半给田间与救济。未开工不得扣工。
        if (book.Stores == 0 && shifts >= 2 * ShiftsPerMonth && book.Month == Core.WorldCalendar.MonthIndex(World.world.getCurWorldTime()) &&
            !city.isInDanger() && city.under_construction_building is { } site &&
            VillageDutyService.SafeWorkSite(city, site.current_tile) && AdvanceSite(city, site, 1))
        {
            shifts -= ShiftsPerMonth;
            Core.Testing.ExperimentSession.Current?.Add("farm.siteMonth");
        }
        bool seasonal = KingdomPolicyService.Has(city, KingdomPolicyCard.SeasonalFarming);
        int month = (int)(book.Month % 12) + 1;
        bool sow = !seasonal || FarmSeasonRules.SowingSeason(month) != 0;
        long capacity = book.Stores == 0 ? CarrySpace(city) : Capacity(book, book.Stores);
        // 在途货物不抵本城需求。即便实体仓很满，也给扩建仓留下三个月的救济周转空间。
        double stocked = Math.Min(SettlementStock.Available(city, "wheat"), Math.Max(0, target - need * 3));
        long area = 0;
        bool owned = FamilyFarmService.IsPrivate(city);
        foreach (var zone in city.zones)
        foreach (var tile in zone.tiles)
        {
            if (tile.zone != zone || !tile.Type.farm_field || tile.Type.block || !VillageDutyService.SafeWorkSite(city, tile)) continue;
            book.Fields++;
            if (initial == 0 || FamilyFarmService.FieldBusy(tile) || !tile.isSameIsland(city.getTile())) continue;
            if (tile.building is { } crop)
            {
                if (!crop.asset.wheat || !crop.isUsable() || crop.current_tile != tile) continue;
                int quantity = FamilyFarmService.Yield(crop);
                area += quantity;
                if (shifts <= 0 || quantity <= 0 || !FamilyFarmService.Harvestable(state, tile, crop, month)) continue;
                string product = FamilyFarmService.Product(city, crop);
                if (product == null) continue;
                int space = product is FamilyFarmService.RawGrainId or "wheat"
                    ? (int)Math.Min(int.MaxValue, Math.Max(0, capacity - book.Grain - book.Flour))
                    : SettlementStock.Room(city, product);
                int received = FamilyFarmService.Reap(crop, null, space, ref shifts);
                if (received <= 0) continue;
                if (product == "wheat") book.Flour += received;
                else if (product == FamilyFarmService.RawGrainId) book.Grain += received;
                else SettlementStock.Deposit(city, product, received);
                area -= Math.Min(quantity, received);
                book.Reaped += received;
                book.Harvested += received;
                Core.Testing.ExperimentSession.Current?.Add("farm.reaped", received);
                continue;
            }
            if (owned && !FamilyFarmService.CanFarm(state, tile)) continue;
            if (book.SpringArea > 0 || book.WinterArea > 0)
            {
                bool spring = book.SpringArea > 0;
                int carry = spring ? book.SpringArea : book.WinterArea;
                long planted = spring ? book.SpringSown : book.WinterSown;
                int units = Math.Min(carry, 1 + Math.Clamp(book.Irrigation, 0, 20));
                if (!FamilyFarmService.Sow(tile, units, spring ? FarmSeasonRules.Spring : FarmSeasonRules.Winter,
                    (int)Math.Clamp(book.Month - planted, 0, 12))) continue;
                if (spring) book.SpringArea -= units;
                else book.WinterArea -= units;
                area += FamilyFarmService.Yield(tile.building);
                continue;
            }
            if (!sow || shifts == 0 || book.Grain + book.Flour + area + stocked >= target) continue;
            int batch = Math.Min(shifts, 1 + Math.Clamp(book.Irrigation, 0, 20));
            if (!FamilyFarmService.Plant(state, tile, month, batch)) continue;
            area += FamilyFarmService.Yield(tile.building);
            shifts -= batch;
            Core.Testing.ExperimentSession.Current?.Add("farm.sown", batch);
        }
        if (!processed)
        {
            // 先保障当地成粮，剩余工时才能投入扩建。手磨不依赖建成风车。
            Grind(city, book, true, ref shifts);
            Grind(city, book, false, ref shifts);
        }
        // 供原版取食、配方和市内配送使用。逐份转入，留足家庭三个月的周转量。
        if (book.Flour >= 3 * book.Need + 1 && city.getTotalFood() < OnRoll(city))
        {
            int spare = (int)Math.Min(OnRoll(city) - city.getTotalFood(), book.Flour - 3 * book.Need);
            foreach (var store in city.storages)
            {
                if (spare <= 0) break;
                if (!UsableStore(city, store)) continue;
                int delivered = SettlementStock.Deliver(store, "wheat", spare, ResourceLibrary.wheat.storage_max);
                spare -= delivered;
                book.Flour -= delivered;
                if (delivered > 0) city._storage_version++;
            }
        }
        // 开垦也从同一余额支付。不能把一整月未用的委托名额丢弃或再次派给别的岗位。
        if (!city.isInDanger() && book.Fields < Math.Max(2, target / FamilyFarmService.BundleSize))
        {
            int plots = FamilyFarmService.ExtendFields(state, Math.Min(ShiftsPerMonth, shifts / ShiftsPerMonth));
            shifts -= plots * ShiftsPerMonth;
        }
        int spent = initial - shifts;
        book.Jobs += Math.Min(registered, (int)(((long)spent + ShiftsPerMonth - 1) / ShiftsPerMonth));
        if (crew > 0)
        {
            FamilyFarmService.SettleCrew(state, Math.Max(0L, spent - (long)registered * ShiftsPerMonth));
            state.NextEstimate = 0;
        }
        if (city.isInDanger() || book.Stores == 0) return;
        if (registered - book.Jobs < 4) return;
        bool storage = book.Silos < 20 && capacity < target;
        bool irrigation = book.Fields > 0 && book.Irrigation < 20 && book.Fields * (1L + book.Irrigation) * 4 < need * 6;
        if ((!storage && !irrigation) || SettlementStock.Available(city, "wood") < 14 ||
            SettlementStock.Available(city, "stone") < 12 || !SettlementStock.Build(city, 4, 2)) return;
        if (storage) book.Silos++;
        else book.Irrigation++;
        book.Jobs += 4;
    }
}
