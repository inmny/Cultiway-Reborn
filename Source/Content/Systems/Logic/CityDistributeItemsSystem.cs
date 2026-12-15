using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Systems.Logic;

public class CityDistributeItemsSystem : QuerySystem<CityBinder>
{
    private readonly List<PendingTransfer> _pendingTransfers = new();

    public CityDistributeItemsSystem()
    {
    }
    protected override void OnUpdate()
    {
        _pendingTransfers.Clear();
        Query.ForEach(([Hotfixable](cities, entities) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                var ce = cities[i].CE;
                if (ce.Base == null || !ce.Base.isAlive()) continue;
                var items = ce.GetItems();
                var market = Autonomy.FinishedGoods.In(ce.Base);
                bool ready = market.Refresh(ce.Base, items, Core.Performance.SimulationTime.DiagnosticTime);
                using var pool = new ListPool<Entity>();
                foreach (var item in items)
                {
                    if (item.IsNull) continue;
                    
                    var data = item.Data;
                    if (data.Tags.HasAny(Tags.Get<TagOccupied, TagConsumed, TagUncompleted, TagRecycle>())) continue;
                    if (Autonomy.SupplyOrders.Reserved(item)) continue;
                    if (Autonomy.FinishedGoods.Kind(item) != Autonomy.Goods.Count)
                    {
                        if (ready) market.Match(ce.Base, item);
                        continue;
                    }
                    if (data.TryGet(out AliveTimeLimit limit))
                    {
                        var left_years = limit.value - data.Get<AliveTimer>().value;
                        if (Randy.randomChance(left_years / limit.value))
                        {
                            continue;
                        }
                    }
                    if (!Autonomy.SupplyOrders.OfferStock(ce.Base, item)) pool.Add(item);
                }

                var units = ce.Base.units;
                if (units.Count == 0) continue;
                foreach (var item in pool)
                {
                    var unit = units.GetRandom();
                    if (unit.isAlive())
                    {
                        _pendingTransfers.Add(new PendingTransfer(unit, item));
                    }
                }
            }
        })).Run();

        for (int i = 0; i < _pendingTransfers.Count; i++)
        {
            PendingTransfer transfer = _pendingTransfers[i];
            if (!transfer.Item.IsNull && transfer.Target.isAlive())
            {
                transfer.Target.GetExtend().AddSpecialItem(transfer.Item);
            }
        }
    }

    private readonly struct PendingTransfer(Actor target, Entity item)
    {
        public Actor Target { get; } = target;
        public Entity Item { get; } = item;
    }
}
