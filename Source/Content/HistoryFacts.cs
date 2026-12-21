using System;
using Cultiway.Content.Components;
using Cultiway.Content.Events;
using Cultiway.Content.Persistence;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using static Cultiway.Core.Chronicles.WorldChronicle;

namespace Cultiway.Content;

/// <summary>把已经完成的玩法交接转换成史料，保留物权、师承与地点的独立身份。</summary>
internal static class HistoryFacts
{
    internal static void Initialize() => ProductionLifecycle.RegisterCompleted(Produced);

    private static void Produced(ProductionCompletedEvent result)
    {
        string kind = result.Process switch
        {
            ArtifactProductionProcesses.ArtifactRefining => "Forge",
            ArtifactProductionProcesses.Alchemy => "Alchemy",
            ArtifactProductionProcesses.TalismanCrafting => "Inscribe",
            _ => "Craft"
        };
        Item(result.Producer?.Base, result.Product, kind, result.OutputCount, result.FinalLevel.Stage >= 2);
    }

    internal static void Item(Actor actor, Entity item, string kind, int count = 1, bool important = false, Actor recipient = null)
    {
        if (!CanWrite(actor) || item.IsNull) return;
        if (!item.TryGetComponent(out WorldSaveIdentity identity))
        {
            identity = new WorldSaveIdentity { Id = Guid.NewGuid().ToString("N") };
            item.AddComponent(identity);
        }
        var parties = Context(actor);
        string name = item.TryGetComponent(out EntityName title) ? title.value : "";
        if (string.IsNullOrEmpty(name) && item.TryGetComponent(out ItemShape shape)) name = shape.shape_id.Localize();
        parties.Add(new Witness("object:" + identity.Id, name, "item"));
        if (kind is "Forge" or "Alchemy" or "Inscribe" && item.TryGetComponent(out CraftIngredients inputs) && inputs.Inputs != null)
            foreach (var lot in inputs.Inputs)
                if (!string.IsNullOrEmpty(lot.Batch) && parties.Count < 255)
                    parties.Add(new Witness("batch:" + lot.Batch, lot.Part, "ingredient"));
        if (recipient?.data != null) parties.Add(ActorRef(recipient, "recipient"));
        WorldChronicle.Book.Append(new Fact(Stamp(actor), kind, parties.ToArray(), value: count, major: important));
    }

    internal static void Membership(Actor actor, string kind)
    {
        if (CanWrite(actor)) WorldChronicle.Book.Append(new Fact(Stamp(actor), kind, Context(actor).ToArray(),
            major: kind is "Found" or "Succeed" or "Family"));
    }

    internal static void Teaching(Actor author, string key, string name, string original, string previous)
    {
        if (!CanWrite(author)) return;
        var parties = Context(author);
        parties.Add(new Witness("book:" + key, name, "work"));
        if (original != null) parties.Add(new Witness("book:" + original, previous, "original"));
        WorldChronicle.Book.Append(new Fact(Stamp(author), original == null ? "Compose" : "Improve", parties.ToArray(), major: true));
    }

    /// <summary>原版已经排除了饥饿、溺水等死因上的旧攻击者。只记录实际进入死亡统计的单位。</summary>
    internal static void Died(Actor actor, AttackType cause)
    {
        if (!CanWrite(actor)) return;
        var killer = actor.attackedBy;
        if (!actor.asset.civ && !actor.isFavorite() && !WorldChronicle.Book.Watching(Person(actor.id)) &&
            (killer.isRekt() || !killer.isActor() || !killer.a.asset.civ)) return;
        var parties = Context(actor);
        bool killed = !killer.isRekt() && killer.isActor() && killer.a != actor && killer.a.data != null;
        if (killed)
        {
            parties[0] = ActorRef(actor, "victim");
            parties.Insert(0, ActorRef(killer.a));
        }
        string kind = !killed ? "Death" : actor.asset == Actors.Plant ? "Cut" : "Kill";
        WorldChronicle.Book.Append(new Fact(Stamp(actor), kind, parties.ToArray(), value: (int)cause,
            major: actor.isFavorite() || actor.isKing()));
    }

    /// <summary>城册只给出实际减员总数，不据此指定死者。</summary>
    internal static void CityLoss(City city, int deaths)
    {
        if (!Active || city?.data == null || deaths <= 0) return;
        WorldChronicle.Book.Append(new Fact(Stamp(null), "Loss", new[] { new Witness("city:" + city.id, city.name) }, value: deaths));
    }

    /// <summary>同一战争沿用原版编号，只有正式结束才读取双方损失。</summary>
    internal static void WarChanged(War war, bool ended)
    {
        if (!Active || war?.data == null) return;
        var data = war.data;
        string key = "war:" + war.id;
        var parties = new System.Collections.Generic.List<Witness> { new(key, war.name) };
        if (war.main_attacker is { } a) parties.Add(new Witness("kingdom:" + a.id, a.name, "attacker"));
        if (war.main_defender is { } b) parties.Add(new Witness("kingdom:" + b.id, b.name, "defender"));
        WorldChronicle.Book.Append(new Fact(Stamp(null), ended ? "Peace" : "War", parties.ToArray(),
            value: data.dead_attackers + data.dead_defenders, process: key, major: true));
    }
}
