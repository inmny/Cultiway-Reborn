using System.Linq;
using Cultiway.Content.Railways;

namespace Cultiway.Content.Systems.Logic;

public sealed partial class WagonTransportSystem
{
    /// <summary>一趟小车最多运十二份货物，食物和建材共用货位。</summary>
    private const int CargoCapacity = 12;
    /// <summary>木材、石料、金属的村庄保有量。</summary>
    private static readonly ConstructionCost VillageSupplies = new(20, 20, 10);

    /// <summary>发货城有余粮或建材，且收货城存在缺口时可以安排发车。</summary>
    /// <param name="from">出货城市。</param>
    /// <param name="to">收货城市。</param>
    private static bool HasCargo(City from, City to) =>
        RailwayFreightService.PlanCargo(from, to, VillageSupplies, VillageSupplies, 1).Any();

    /// <summary>扣除仓库里实际取出的数量，再装进车辆背包。</summary>
    /// <param name="wagon">准备发车的马车。</param>
    /// <param name="from">出货城市。</param>
    /// <param name="to">收货城市。</param>
    private static void LoadCargo(Actor wagon, City from, City to)
    {
        foreach (var cargo in RailwayFreightService.PlanCargo(from, to, VillageSupplies, VillageSupplies, CargoCapacity))
        {
            string resource = cargo.Key;
            int loaded = Autonomy.SettlementStock.Withdraw(from, resource, cargo.Value);
            if (loaded > 0) wagon.addToInventory(resource, loaded);
        }
    }

    /// <summary>按仓库真正收下的数量卸货，满仓时留在车上等下次交付。</summary>
    /// <param name="wagon">实际到站的马车。</param>
    /// <param name="city">可以收货的城市。</param>
    private static bool UnloadCargo(Actor wagon, City city)
    {
        if (!wagon.inventory.hasResources()) return false;
        bool delivered = false;
        foreach (var cargo in wagon.inventory.getResources().ToArray())
        {
            if (cargo.Value.amount <= 0 || !RailwayFreightService.IsCargoResource(cargo.Key)) continue;
            int received = RailwayFreightService.Deposit(city, cargo.Key, cargo.Value.amount);
            if (received <= 0) continue;
            wagon.takeFromInventory(cargo.Key, received);
            delivered = true;
        }
        return delivered;
    }

    /// <summary>统计已装进马车且正在驶向该村的食物。</summary>
    /// <param name="city">收货城市编号。</param>
    internal static int Incoming(long city, string resource = null)
    {
        if (instance == null || instance.map != World.world.map_stats) return 0;
        int total = 0;
        foreach (var route in instance.routes.Values)
        {
            if (route.Local || !route.InTransit || route.NeedsRepair || (route.Outbound ? route.Destination : route.Origin) != city) continue;
            var wagon = route.Wagon;
            if (wagon?.isAlive() != true || !wagon.inventory.hasResources()) continue;
            foreach (var cargo in wagon.inventory.getResources())
                if (resource == null ? RailwayFreightService.IsFood(cargo.Key) : cargo.Key == resource) total += cargo.Value.amount;
        }
        return total;
    }
}
