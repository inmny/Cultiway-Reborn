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

    /// <summary>扩建前一次核齐木石。原版扣料在同一逻辑步同步完成。</summary>
    internal static bool Build(City city, int wood, int stone)
    {
        if (Available(city, "wood") < wood || Available(city, "stone") < stone) return false;
        city.takeResource("wood", wood);
        city.takeResource("stone", stone);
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

    /// <summary>按交割时同一份货位上限预检，满仓的田保留原有产量。</summary>
    /// <param name="city">所属城市。</param><param name="resource">实际资源。</param>
    internal static int Room(City city, string resource)
    {
        int limit = AssetManager.resources.get(resource).maximum;
        long room = 0;
        foreach (var store in city.stockpiles)
            if (store.isUsable()) room += Math.Max(0, limit - store.getResourcesAmount(resource));
        return (int)Math.Min(int.MaxValue, room);
    }

    /// <summary>矿体等一次性来源必须有足够的真实货位才能动工。</summary>
    internal static bool CanDeposit(City city, string resource, int wanted) => Room(city, resource) >= wanted;

    /// <summary>多个货仓共享一个申请，满仓保留余货。</summary>
    internal static int Deposit(City city, string resource, int wanted)
    {
        int received = 0;
        int limit = AssetManager.resources.get(resource).maximum;
        foreach (var stock in city.stockpiles)
        {
            received += Deliver(stock, resource, wanted - received, limit);
            if (received == wanted) break;
        }
        if (received > 0) city._storage_version++;
        return received;
    }
}
