using System;
using Cultiway.Content.Railways;

namespace Cultiway.Content.Autonomy;

/// <summary>供人物、集体工序和承运人共用的城市实物交割。仅在游戏线程决定最终数量。</summary>
internal static class SettlementStock
{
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
