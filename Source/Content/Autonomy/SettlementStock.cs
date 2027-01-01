using System;
using System.Collections.Generic;
using Cultiway.Content.Railways;

namespace Cultiway.Content.Autonomy;

/// <summary>供人物、集体工序和承运人共用的城市实物交割。仅在游戏线程决定最终数量。</summary>
internal static class SettlementStock
{
    /// <summary>车船确认发车后，独立计件的随车货物在此刻从起点移出。</summary>
    internal static event Action<Actor, City, City> Departed;
    /// <summary>承运方在站内确认成交或返还。监听者核对运单，不在途中生成收货库存。</summary>
    internal static event Action<Actor, City, bool> Arrived;

    private static bool InService(Actor carrier, City city) => !ModClass.I.WorldSaves.Restoring &&
        carrier?.data != null && carrier.isAlive() && World.world.units.get(carrier.id) == carrier &&
        city?.isAlive() == true &&
        World.world.cities.get(city.id) == city && !ModClass.I.SubWorldManager.IsAway(carrier);

    /// <summary>实际商路取得去程资格。县内转运不产生城际货物。</summary>
    /// <param name="carrier">实际启程的车船。</param>
    /// <param name="from">起点。</param>
    /// <param name="to">本次成交的目标城。</param>
    internal static void Depart(Actor carrier, City from, City to)
    {
        if (from != to && InService(carrier, from) && to?.isAlive() == true && World.world.cities.get(to.id) == to)
            Departed?.Invoke(carrier, from, to);
    }

    /// <summary>成交后交割，未成交的回程只能向发货方还货。</summary>
    /// <param name="carrier">实际抵达的车船。</param>
    /// <param name="city">停靠城。</param>
    /// <param name="delivered">运输系统是否已经确认本次成交。</param>
    internal static void Arrive(Actor carrier, City city, bool delivered)
    {
        if (InService(carrier, city)) Arrived?.Invoke(carrier, city, delivered);
    }

    /// <summary>本次可以动用的实物，已配给其他车辆的货物不得再次出售或投入生产。</summary>
    internal static int Available(City city, string resource, RailwayVehicle carrier = null) =>
        Math.Max(0, city.getResourcesAmount(resource) - RailwayFreightService.Reserved(city.id, resource, carrier));

    /// <summary>领用和装车只登记实际减少的份数。</summary>
    internal static int Withdraw(City city, string resource, int wanted, RailwayVehicle carrier = null)
    {
        if (wanted <= 0) return 0;
        int before = city.getResourcesAmount(resource);
        int amount = Math.Min(wanted, before - RailwayFreightService.Reserved(city.id, resource, carrier));
        if (amount <= 0) return 0;
        city.takeResource(resource, amount);
        return before - city.getResourcesAmount(resource);
    }

    private static bool Usable(Building store) =>
        store.isUsable() && !store.isUnderConstruction() && store.resources != null;

    /// <summary>随身物资先用。仓储只计完工货位中的实存量，扣除已经预留给铁路的部分。</summary>
    /// <param name="worker">领料人。</param>
    /// <param name="resource">所需物资。</param>
    internal static int OnHand(Actor worker, string resource)
    {
        int carried = worker.inventory.getResource(resource);
        var city = worker.city;
        if (city == null) return carried;
        long stored = 0;
        foreach (var store in city.storages)
            if (Usable(store)) stored += store.getResourcesAmount(resource);
        return carried + (int)Math.Min(Available(city, resource), stored);
    }

    /// <summary>同一游戏步先按原货位凑齐整张配方，确认成品可以交付才扣料。失败逐格原路退回。</summary>
    /// <param name="worker">领料人。</param>
    /// <param name="complete">交付动作，返回假时不得保留成品。</param>
    /// <param name="ingredients">配方中的实际资源及数量。</param>
    internal static bool Supply(Actor worker, Func<bool> complete, params (string Resource, int Count)[] ingredients)
    {
        var city = worker.city;
        var needs = new Dictionary<string, int>();
        foreach (var (resource, count) in ingredients)
        {
            if (string.IsNullOrEmpty(resource) || count <= 0) return false;
            needs.TryGetValue(resource, out int prior);
            needs[resource] = checked(prior + count);
        }

        var parts = new List<(Building Store, string Key, int Before, int Used)>();
        foreach (var pair in needs)
        {
            string key = pair.Key;
            int left = pair.Value;
            int before = worker.inventory.getResource(key);
            int carried = Math.Min(before, left);
            if (carried > 0) parts.Add((null, key, before, carried));
            left -= carried;
            if (left == 0) continue;
            if (city == null || Available(city, key) < left) return false;
            foreach (var store in city.storages)
            {
                if (!Usable(store)) continue;
                int stored = store.getResourcesAmount(key);
                int take = Math.Min(stored, left);
                if (take <= 0) continue;
                parts.Add((store, key, stored, take));
                left -= take;
                if (left == 0) break;
            }
            if (left > 0) return false;
        }

        bool accepted = false;
        int applied = 0;
        try
        {
            foreach (var (store, key, before, used) in parts)
            {
                if (store == null) worker.takeFromInventory(key, used);
                else store.resources.set(key, before - used);
                applied++;
            }
            if (city != null) city._storage_version++;
            accepted = complete();
            return accepted;
        }
        finally
        {
            if (!accepted)
            {
                while (applied > 0)
                {
                    var (store, key, before, used) = parts[--applied];
                    if (store == null) worker.addToInventory(key, used);
                    else store.resources.set(key, before);
                }
                if (city != null) city._storage_version++;
            }
        }
    }

    /// <summary>施工方先核定用地。建成后按现有货运预留再核价，不足时撤掉本次新建的建筑。</summary>
    internal static Building Construct(City city, WorldTile site, BuildingAsset asset, int wood, int stone, bool checkSite)
    {
        if (!CanBuild(city, wood, stone)) return null;
        var placed = World.world.buildings.addBuilding(asset.id, site, pCheckForBuild: checkSite);
        if (placed == null || Build(city, wood, stone)) return placed;
        placed.removeBuildingFinal();
        return null;
    }

    /// <summary>工地选址与领料读取相同的可用量。</summary>
    internal static bool CanBuild(City city, int wood, int stone) =>
        (wood == 0 || Available(city, "wood") >= wood) && (stone == 0 || Available(city, "stone") >= stone);

    /// <summary>扩建前一次核齐木石。原版扣料在同一逻辑步同步完成。</summary>
    internal static bool Build(City city, int wood, int stone)
    {
        if (!CanBuild(city, wood, stone)) return false;
        if (wood > 0) city.takeResource("wood", wood);
        if (stone > 0) city.takeResource("stone", stone);
        return true;
    }

    /// <summary>按单个建筑实际接收量交付。仓库总数缓存由本批调用者统一失效。</summary>
    internal static int Deliver(Building store, string resource, int wanted, int limit)
    {
        if (wanted <= 0 || !store.isUsable()) return 0;
        int before = store.getResourcesAmount(resource);
        int amount = Math.Min(wanted, limit - before);
        if (amount <= 0) return 0;
        store.addResources(resource, amount);
        return store.getResourcesAmount(resource) - before;
    }

    /// <summary>仓库之间搬移既有库存，满仓时余量仍属于原建筑。调拨不触发原版无限资源补给。</summary>
    internal static bool TransferStock(City city, CityResources source)
    {
        bool remaining = false, moved = false;
        foreach (var slot in source.getSlots())
        {
            if (slot.amount <= 0) continue;
            foreach (var store in city.stockpiles)
            {
                if (store.resources == source || !Accepts(store, slot.asset)) continue;
                int before = store.getResourcesAmount(slot.id);
                int count = Math.Min(slot.amount, slot.asset.maximum - before);
                if (count <= 0) continue;
                store.resources.set(slot.id, before + count);
                slot.amount -= count;
                moved = true;
                if (slot.amount == 0) break;
            }
            remaining |= slot.amount > 0;
        }
        if (moved) city._storage_version++;
        return remaining;
    }

    /// <summary>只在可用货位上计容并交割，粮仓不收建材。</summary>
    private static bool Accepts(Building store, ResourceAsset item) =>
        store.isUsable() && !store.isUnderConstruction() && store.resources != null &&
        (!store.asset.storage_only_food || item.food);

    /// <summary>按交割时同一份货位上限预检，满仓的田保留原有产量。</summary>
    /// <param name="city">所属城市。</param><param name="resource">实际资源。</param>
    internal static int Room(City city, string resource)
    {
        var item = AssetManager.resources.get(resource);
        int limit = item.maximum;
        long room = 0;
        foreach (var store in city.stockpiles)
            if (Accepts(store, item)) room += Math.Max(0, limit - store.getResourcesAmount(resource));
        return (int)Math.Min(int.MaxValue, room);
    }

    /// <summary>矿体等一次性来源必须有足够的真实货位才能动工。</summary>
    internal static bool CanDeposit(City city, string resource, int wanted) => Room(city, resource) >= wanted;

    /// <summary>多个货仓共享一个申请，满仓保留余货。</summary>
    internal static int Deposit(City city, string resource, int wanted)
    {
        int received = 0;
        var item = AssetManager.resources.get(resource);
        int limit = item.maximum;
        foreach (var stock in city.stockpiles)
        {
            if (!Accepts(stock, item)) continue;
            received += Deliver(stock, resource, wanted - received, limit);
            if (received == wanted) break;
        }
        if (received > 0) city._storage_version++;
        return received;
    }
}
