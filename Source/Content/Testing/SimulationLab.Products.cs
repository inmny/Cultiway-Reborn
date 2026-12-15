using Cultiway.Core;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Testing;

public sealed partial class SimulationLab
{
    /// <summary>按完工顺序编号，原物品销毁后即使编号重用也保留原记录。</summary>
    private sealed class Product
    {
        public int Number;
        public long Item, Maker, Recipient;
        public string Kind, State;
        public double Created, Received = -1, Used = -1;
        public int Active, Passive, Stats;
        public bool HasActive;
    }

    /// <summary>实体键包含版本，禁止用可重复分配的数字索引关联服用。</summary>
    private readonly Dictionary<Entity, Product> products = new();
    /// <summary>每位人物在各体系单独累计有效修行。</summary>
    private readonly Dictionary<long, Dictionary<string, double>> growth = new();
    /// <summary>按原日历计量从出炉到使用的延迟。</summary>
    private double Days => WorldCalendar.MonthsSince(startedAt) * 30;
    private readonly double startedAt = SimulationTime.DiagnosticTime;

    /// <summary>实体定型后登记，副产物也单独计数。</summary>
    internal void Finished(Entity item, Actor maker, string kind)
    {
        if (!Session.Diagnose || item.IsNull || products.ContainsKey(item)) return;
        var row = new Product { Number = products.Count + 1, Item = item.Pid, Maker = maker.id,
            Kind = kind, Created = Days };
        products.Add(item, row);
        if (item.TryGetComponent(out ArtifactAbilitySet abilities))
            foreach (var ability in abilities.abilities)
                if (Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id)?.active_use != null)
                    row.HasActive = true;
        foreach (var owner in item.GetIncomingLinks<InventoryRelation>().Entities)
            if (owner.TryGetComponent(out ActorBinder binder)) Received(item, binder.Actor);
    }

    /// <summary>只算首位实际取得成品的个人。</summary>
    internal void Received(Entity item, Actor recipient)
    {
        if (recipient == null || !products.TryGetValue(item, out var row) || row.Received >= 0) return;
        row.Recipient = recipient.id;
        row.Received = Days;
        Session.Add("received." + row.Kind);
    }

    /// <summary>区分成功消耗、主动发动、事件响应和属性贡献。</summary>
    internal void Used(Entity item, string action)
    {
        if (!products.TryGetValue(item, out var row)) return;
        if (action == "active") row.Active++;
        if (action == "passive") row.Passive++;
        if (action == "stats") row.Stats++;
        if (row.Used >= 0) return;
        row.Used = Days;
        Session.Add("used." + row.Kind);
    }

    /// <summary>每个参与者的各项收益独立汇总。</summary>
    internal void Progress(Actor actor, string key, double amount)
    {
        if (!Session.Diagnose || !actor.asset.civ) return;
        if (!growth.TryGetValue(actor.id, out var counters)) growth[actor.id] = counters = new();
        counters.TryGetValue(key, out double previous);
        counters[key] = previous + amount;
        Session.Add(key, amount);
    }

    /// <summary>仅在同一场实验结束时遍历一次最终持有人。</summary>
    public object Outcomes()
    {
        foreach (var entry in products)
        {
            var item = entry.Key;
            var row = entry.Value;
            row.State = item.IsNull ? row.Used >= 0 && row.Kind != "artifact" ? "consumed" : "lost" : "other";
            if (item.IsNull) continue;
            foreach (var owner in item.GetIncomingLinks<InventoryRelation>().Entities)
                row.State = owner.HasComponent<ActorBinder>() ? "personal" : owner.HasComponent<CityBinder>() ? "city" : "other";
            foreach (var owner in item.GetIncomingLinks<EquippedArtifactRelation>().Entities)
                row.State = owner.GetRelation<EquippedArtifactRelation, Entity>(item).state.ToString();
        }
        return new { days = Days, products = products.Values, growth };
    }
}
