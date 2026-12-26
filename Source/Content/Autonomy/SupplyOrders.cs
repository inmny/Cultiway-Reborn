using System;
using System.Collections.Generic;
using System.Linq;
using ai.behaviours;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Autonomy;

/// <summary>同城补料。未开工的请求只占用一个批次，材料仍由原持有人保管，双方到场才交接。</summary>
internal static class SupplyOrders
{
    /// <summary>请求来自缺料的人物，交付后由其下一次真实工作选择决定开工。</summary>
    private sealed class Need(long buyer, long city, bool formula, bool forging, double expires)
    {
        /// <summary>正式派单后留存请求序号，过期的意向不写史。</summary>
        internal long Receipt;
        internal readonly long Buyer = buyer;
        internal readonly long City = city;
        internal readonly bool Formula = formula;
        internal readonly bool Forging = forging;
        internal readonly double Expires = expires;
    }

    /// <summary>已经分派的运送。持有者负责将自己的劳动产物送至需求方。</summary>
    private sealed class Delivery(Need need, Entity goods, double until)
    {
        internal readonly Need Request = need;
        internal readonly Entity Goods = goods;
        internal readonly double Until = until;
    }

    /// <summary>按城市分开查找，重复提单合并。</summary>
    private static readonly Dictionary<long, List<Need>> towns = new();
    /// <summary>一名携带者只接受一件差事。</summary>
    private static readonly Dictionary<long, Delivery> deliveries = new();
    /// <summary>同一份材料不会同时分给两人。</summary>
    private static readonly Dictionary<Entity, long> claims = new();
    /// <summary>到期清单。在有限时段内检查，避免扫描全村。</summary>
    private static readonly Queue<(long Actor, Delivery Order)> pending = new();

    /// <summary>领用在途时，城库不能再次派发。</summary>
    internal static bool Reserved(Entity item) => claims.ContainsKey(item);

    /// <summary>成品与原材料共用限时领取和真实到场复验。</summary>
    internal static void Collect(Actor actor, Entity item)
    {
        if (claims.ContainsKey(item) || deliveries.ContainsKey(actor.id)) return;
        Assign(actor.id, new Need(actor.id, actor.city.id, false, false, SimulationTime.DiagnosticTime + 90), item);
        Testing.SimulationLab.Active?.Session.Add("goods.reserved");
    }

    /// <summary>持有待交付品时不能降为群体工作。</summary>
    internal static bool Assigned(long actor) => deliveries.ContainsKey(actor);

    /// <summary>将真实的药材缺口汇总到本城劳动力分配。</summary>
    internal static int HerbRequests(long city)
    {
        if (!towns.TryGetValue(city, out var needs)) return 0;
        int count = 0;
        foreach (var need in needs)
            if (need.Formula && need.Expires > SimulationTime.DiagnosticTime) count++;
        return count;
    }

    /// <summary>只查询当前城市未过期的需求，访客到场时仍须检查真实产物。</summary>
    internal static bool WantsMaterial(long city, bool mineral)
    {
        if (!towns.TryGetValue(city, out var needs)) return false;
        foreach (var need in needs)
            if (need.Expires > SimulationTime.DiagnosticTime && (mineral ? need.Forging : need.Formula)) return true;
        return false;
    }

    /// <summary>先按类别估价，到场获得真实材料后再执行配方匹配。</summary>
    internal static int MaterialInterest(Actor actor, bool mineral)
    {
        if (actor.city == null || !towns.TryGetValue(actor.city.id, out var needs)) return 0;
        int interest = 0;
        foreach (var need in needs)
            if (need.Expires > SimulationTime.DiagnosticTime && (mineral ? need.Forging : need.Formula))
            {
                if (need.Buyer == actor.id) return 44;
                interest = 16;
            }
        return interest;
    }

    /// <summary>已满足的需求和离场人物在下一次匹配时移除。</summary>
    internal static void Request(ActorExtend owner, bool formula, bool forging)
    {
        var actor = owner.Base;
        long city = actor.city.id;
        if (!towns.TryGetValue(city, out var needs)) towns.Add(city, needs = new());
        double now = SimulationTime.DiagnosticTime;
        for (int i = needs.Count - 1; i >= 0; i--)
        {
            if (needs[i].Expires <= now) needs.RemoveAt(i);
            else if (needs[i].Buyer == actor.id) return;
        }
        needs.Add(new Need(actor.id, city, formula, forging, now + 180));
        Testing.SimulationLab.Active?.Session.Record("ai.supply.request", actor.id);
    }

    /// <summary>本地身份、城市、存活和交接权限必须同时有效。</summary>
    private static bool Local(Actor actor, long city) => actor?.data != null && actor.isAlive() && actor.city?.id == city &&
        !ControllableUnit.isControllingUnit(actor) && !ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) &&
        ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out _, out _) != true;

    /// <summary>优先补齐整炉，其次填补没有任何现货能承担的材料槽。缺料的器师可以领取真实可用的炼器材料。</summary>
    private static int Value(Need need, Actor buyer, Entity item)
    {
        var owner = buyer.GetExtend();
        if (CraftSessionService.HasActiveCraft(buyer)) return 0;
        if (!need.Formula && !need.Forging) return FinishedGoods.Value(buyer, item);
        var stock = owner.GetItems().Where(MaterialWorkshop.Available).ToArray();
        if (need.Formula && FinishedGoods.Order(owner) == null)
        {
            var profile = IngredientSemanticService.Build(item);
            bool useful = false;
            foreach (var entry in owner.GetAllMaster<ElixirAsset>())
            {
                var recipe = entry.Item1;
                if (recipe?.ingredients == null || FinishedGoods.In(buyer.city).Shortage(FinishedGoods.Kind(recipe)) <= 0) continue;
                if (recipe.MatchIngredients(stock.Append(item), out _)) return 3;
                foreach (var slot in recipe.ingredients)
                    if (slot.Match(item, profile) >= 0 && !stock.Any(s => slot.Match(s, IngredientSemanticService.Build(s)) >= 0))
                        useful = true;
            }
            if (useful) return 2;
        }
        return need.Forging && stock.Length == 0 ? 1 : 0;
    }

    /// <summary>个人计划需要的具体材料可以向宗门申请。贡献、权限、取件和归属由藏宝阁复核。</summary>
    internal static int RequestedValue(Actor actor, Entity item)
    {
        if (actor.city == null || !towns.TryGetValue(actor.city.id, out var needs) || !MaterialWorkshop.Available(item)) return 0;
        foreach (var need in needs)
            if (need.Buyer == actor.id && need.Expires > SimulationTime.DiagnosticTime)
                return Value(need, actor, item);
        return 0;
    }

    /// <summary>当原料足够时撤销过期意向。</summary>
    internal static void Satisfied(Actor actor)
    {
        if (actor.city != null && towns.TryGetValue(actor.city.id, out var needs))
            needs.RemoveAll(need => need.Buyer == actor.id);
    }

    /// <summary>只发布市民刚采得的劳动产物。个人收藏及傀儡私货由原主处置。</summary>
    internal static void Offer(Actor source, Entity item)
    {
        if (source?.city == null || !towns.TryGetValue(source.city.id, out var needs) ||
            !source.asset.civ || !Local(source, source.city.id) || deliveries.ContainsKey(source.id) ||
            !MaterialWorkshop.Available(item) || claims.ContainsKey(item) ||
            source.citizen_job == null || source.citizen_job != CitizenJobs.HerbCollector &&
            source.citizen_job.id is not ("miner" or "miner_deposit")) return;
        double now = SimulationTime.DiagnosticTime;
        Need receiver = null;
        int best = 0;
        needs.RemoveAll(n => n.Expires <= now);
        foreach (var need in needs)
        {
            Actor buyer = World.world.units.get(need.Buyer);
            if (buyer == source || !Local(buyer, need.City) || !source.current_tile.isSameIsland(buyer.current_tile)) continue;
            int value = Value(need, buyer, item);
            if (value <= best) continue;
            best = value;
            receiver = need;
            if (best == 3) break;
        }
        if (receiver == null) return;
        needs.Remove(receiver);
        Assign(source.id, receiver, item);
    }

    /// <summary>公共库存仅为当前可用的缺项派发取件任务，跟普通库存分配互斥。</summary>
    internal static bool OfferStock(City city, Entity item)
    {
        if (!towns.TryGetValue(city.id, out var needs) || !MaterialWorkshop.Available(item)) return false;
        if (claims.ContainsKey(item)) return true;
        for (int i = 0; i < needs.Count; i++)
        {
            var need = needs[i];
            Actor actor = World.world.units.get(need.Buyer);
            if (need.Expires <= SimulationTime.DiagnosticTime || !Local(actor, city.id) || deliveries.ContainsKey(need.Buyer) ||
                !actor.current_tile.isSameIsland(city.getTile()) || Value(need, actor, item) == 0) continue;
            needs.RemoveAt(i);
            Assign(need.Buyer, need, item);
            return true;
        }
        return false;
    }

    /// <summary>建立一条限时差事。实际开工时再由生产会话锁定材料。</summary>
    private static void Assign(long actor, Need need, Entity item)
    {
        if ((need.Formula || need.Forging) && need.Receipt == 0)
            need.Receipt = HistoryFacts.Request(World.world.units.get(need.Buyer), need.Formula, need.Forging);
        var order = new Delivery(need, item, SimulationTime.DiagnosticTime + 90);
        deliveries.Add(actor, order);
        claims.Add(item, actor);
        pending.Enqueue((actor, order));
        if (need.Formula || need.Forging) Testing.SimulationLab.Active?.Session.Record("ai.supply.assigned", actor);
    }

    /// <summary>只处理已到期的部分。取消过的旧回执不能释放新任务。</summary>
    internal static void Expire(double now)
    {
        while (pending.Count > 0 && pending.Peek().Order.Until <= now)
        {
            var entry = pending.Dequeue();
            if (deliveries.TryGetValue(entry.Actor, out var active) && active == entry.Order) Cancel(entry.Actor);
        }
    }

    /// <summary>再次核对持有人、实际库存和同城关系。</summary>
    internal static WorldTile Destination(Actor actor)
    {
        if (!deliveries.TryGetValue(actor.id, out var order)) return null;
        var need = order.Request;
        Actor buyer = World.world.units.get(need.Buyer);
        if (SimulationTime.DiagnosticTime < order.Until && Local(actor, need.City) && Local(buyer, need.City) &&
            !order.Goods.IsNull && (need.Formula || need.Forging ? MaterialWorkshop.Available(order.Goods) : order.Goods.IsAvailable()) &&
            (actor == buyer ? actor.city.GetExtend().GetItems() : actor.GetExtend().GetItems()).Contains(order.Goods))
        {
            var tile = actor == buyer ? actor.city.getTile() : buyer.current_tile;
            if (tile != null && actor.current_tile.isSameIsland(tile)) return tile;
        }
        Cancel(actor.id);
        return null;
    }

    /// <summary>按实际距离交接物品，途中失效不改库存。</summary>
    internal static BehResult Receive(Actor actor)
    {
        var destination = Destination(actor);
        if (destination == null) return BehResult.Stop;
        if (Toolbox.SquaredDistTile(actor.current_tile, destination) > 6)
            return actor.goTo(destination) == ai.ExecuteEvent.False ? BehResult.Stop : BehResult.RepeatStep;
        var order = deliveries[actor.id];
        var buyer = World.world.units.get(order.Request.Buyer);
        Cancel(actor.id);
        if (Value(order.Request, buyer, order.Goods) <= 0) return BehResult.Stop;
        var owner = buyer.GetExtend();
        owner.AddSpecialItem(order.Goods);
        Core.InventoryLifecycle.Commit(actor, order.Goods, actor == buyer ? "Collect" : "Give",
            actor == buyer ? null : buyer, order.Request.Receipt);
        if (actor != buyer) OpportunityWorld.Current.Contribute(actor.GetExtend(), FortuneUse.Craft);
        bool material = order.Request.Formula || order.Request.Forging;
        if (order.Goods.HasComponent<Artifact>()) Artifacts.ArtifactLoadoutPlanner.Refresh(owner, true, 0);
        if (order.Goods.HasComponent<Elixir>()) Medicine.TryUse(owner);
        Testing.SimulationLab.Active?.Session.Record(material ? "ai.supply.received" : "goods.received", buyer.id);
        return BehResult.Continue;
    }

    /// <summary>撤单只释放临时预留。</summary>
    internal static void Cancel(long actor)
    {
        if (!deliveries.TryGetValue(actor, out var order)) return;
        claims.Remove(order.Goods);
        deliveries.Remove(actor);
    }

    /// <summary>换图时清除世界内工单。</summary>
    internal static void Clear()
    {
        FinishedGoods.Clear();
        towns.Clear();
        deliveries.Clear();
        claims.Clear();
        pending.Clear();
    }
}

/// <summary>原版按当前工作推进实际移动，接触后才把实物转入需求方。</summary>
internal sealed class DeliverMaterials : BehCityActor
{
    /// <inheritdoc />
    public override BehResult execute(Actor actor) => SupplyOrders.Receive(actor);
}
