using System;
using Cultiway.Content.Components;
using Cultiway.Content.Events;
using Cultiway.Content.Persistence;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Components;
using Cultiway.Core.Combat;
using Cultiway.Core.CollectiveProjects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using static Cultiway.Core.Chronicles.WorldChronicle;

namespace Cultiway.Content;

/// <summary>把已经完成的玩法交接转换成史料，保留物权、师承与地点的独立身份。</summary>
internal static class HistoryFacts
{
    /// <summary>订阅实际结算，避免读档、预测和演武产生史料。</summary>
    internal static void Initialize()
    {
        ProductionLifecycle.RegisterCompleted(Produced);
        InventoryLifecycle.Committed += Transfer;
        ActorExtend.HealthLossConfirmed += Wounded;
        StatusService.Changed += StatusChanged;
        CollectiveProjectService.Completed += Completed;
    }

    /// <summary>仅对实际接受的物资差事建立目标。</summary>
    internal static long Request(Actor actor, bool formula, bool forging)
    {
        if (!CanWrite(actor)) return 0;
        string goal = formula && forging ? "Materials" : forging ? "Metal" : "Herb";
        return WorldChronicle.Book.Append(new Fact(Stamp(actor), "Request", Context(actor).ToArray(), goal)).Id;
    }

    /// <summary>以在途订单为用途，交付不等于实际使用。</summary>
    private static void Transfer(Actor actor, Entity item, string kind, Actor recipient, long request) =>
        Item(actor, item, kind, recipient: recipient, request: request);

    /// <summary>低血量门槛只在真实失血跨过时记录一次。</summary>
    private static void Wounded(Actor actor, BaseSimObject attacker, int lost, UnityEngine.Vector3? point)
    {
        if (actor?.data == null || !actor.asset.civ || !actor.isAlive() || lost <= 0) return;
        int hp = actor.getHealth();
        float threshold = actor.getMaxHealth() * .2f;
        if (hp <= 0 || hp > threshold || hp + lost <= threshold || !CanWrite(actor)) return;
        var parties = Context(actor);
        if (!attacker.isRekt() && attacker.isActor() && attacker.a != actor && CanWrite(attacker.a))
            parties.Add(ActorRef(attacker.a, "opponent"));
        WorldChronicle.Book.Append(new Fact(Stamp(actor), "Wound", parties.ToArray(), value: lost, process: "health/" + actor.id));
    }

    /// <summary>净化和性命垂危时的实际救治值得单独记载。普通周期跳字不入卷。</summary>
    private static void StatusChanged(StatusReceipt change)
    {
        var actor = change.Target;
        if (change.Kind is not (StatusChangeKind.Cleansed or StatusChangeKind.Healing) ||
            !CanWrite(actor) || !actor.asset.civ || !actor.isAlive()) return;
        if (change.Kind == StatusChangeKind.Healing)
        {
            float threshold = actor.getMaxHealth() * .2f;
            if (actor.getHealth() <= threshold || actor.getHealth() - change.Amount > threshold) return;
            WorldChronicle.Book.Append(new Fact(Stamp(actor), "Relief", Context(actor).ToArray(),
                value: (int)change.Amount, process: "health/" + actor.id));
        }
        else if (change.Removed > 0 && !string.IsNullOrEmpty(change.Id))
            WorldChronicle.Book.Append(new Fact(Stamp(actor), "Cleanse", Context(actor).ToArray(), value: change.Removed, reason: change.Id));
    }

    /// <summary>工程验收通过后才记发起组织和施行者。</summary>
    private static void Completed(CollectiveProjectView work, long executor)
    {
        var actor = World.world.units.get(executor);
        if (!CanWrite(actor)) return;
        var parties = Context(actor);
        if (work.Owner.ProviderId == CollectiveProjects.CityCollectiveProjectOwnerAdapter.ProviderId &&
            World.world.cities.get(work.Owner.OwnerId) is { } city)
            parties.Add(new Witness("city:" + city.id, city.name, "owner"));
        WorldChronicle.Book.Append(new Fact(Stamp(actor), "Project", parties.ToArray(), reason: work.DefinitionId));
    }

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

    internal static long Item(Actor actor, Entity item, string kind, int count = 1, bool important = false, Actor recipient = null, long request = 0, long cause = 0)
    {
        if (!CanWrite(actor) || item.IsNull) return 0;
        var parties = Context(actor);
        string name = item.TryGetComponent(out EntityName title) ? title.value : "";
        if (string.IsNullOrEmpty(name) && item.TryGetComponent(out ItemShape shape)) name = shape.shape_id.Localize();
        parties.Add(new Witness(WorldSaveIdentity.Key(item), name, "item"));
        if (recipient?.data != null) parties.Add(ActorRef(recipient, kind == "Loot" ? "previous" : "recipient"));
        bool output = kind is "Gather" or "Process";
        if (item.TryGetComponent(out MaterialLot material) && !string.IsNullOrEmpty(material.Batch))
        {
            parties.Add(new Witness("batch:" + material.Batch, material.Part, output ? "output" : "batch"));
            if (output && !string.IsNullOrEmpty(material.Parent))
                parties.Add(new Witness("batch:" + material.Parent, material.Part, "ingredient"));
        }
        if (kind is "Forge" or "Alchemy" or "Inscribe" or "Craft" or "Process" &&
            item.TryGetComponent(out CraftIngredients inputs) && inputs.Inputs != null)
            foreach (var lot in inputs.Inputs)
                if (!string.IsNullOrEmpty(lot.Batch) && lot.Batch != material.Parent && parties.Count < 255)
                    parties.Add(new Witness("batch:" + lot.Batch, lot.Part, "ingredient"));
        var purposes = request > 0 ? new[] { new HistoryLink(request, HistoryRelation.Purpose) } : null;
        return WorldChronicle.Book.Append(new Fact(Stamp(actor), kind, parties.ToArray(), value: count, cause: cause <= WorldChronicle.Book.Total ? cause : 0, major: important || kind is "Forge" or "Give" or "Inherit" or "Repair", links: purposes)).Id;
    }

    internal static void Membership(Actor actor, string kind)
    {
        if (!CanWrite(actor)) return;
        string process = kind is "FoundingPlan" or "Found" ? "found/" + actor.id : null;
        WorldChronicle.Book.Append(new Fact(Stamp(actor), kind, Context(actor).ToArray(), process: process,
            major: kind is "Found" or "Succeed" or "Family" or "JoinSect" or "Leave"));
    }

    /// <summary>讲席确有受益者时记人数，不把在场者一概列作弟子。</summary>
    internal static void Lecture(Actor lecturer, string key, string title, int count)
    {
        if (!CanWrite(lecturer) || count <= 0) return;
        var parties = Context(lecturer);
        parties.Add(new Witness("book:" + key, title, "work"));
        WorldChronicle.Book.Append(new Fact(Stamp(lecturer), "Lecture", parties.ToArray(), value: count));
    }

    internal static void Teaching(Actor author, string key, string name, string original, string previous)
    {
        if (!CanWrite(author)) return;
        OpportunityWorld.Current.Revise(author,key,name,original,previous);
        var parties = Context(author);
        parties.Add(new Witness("book:" + key, name, "work"));
        if (original != null) parties.Add(new Witness("book:" + original, previous, "original"));
        WorldChronicle.Book.Append(new Fact(Stamp(author), original == null ? "Compose" : "Improve", parties.ToArray(), major: true));
    }

    /// <summary>原版已经排除了饥饿、溺水等死因上的旧攻击者。只记录实际进入死亡统计的单位。</summary>
    internal static void Died(Actor actor, AttackType cause)
    {
        // 原版已确认死亡。取消死亡或重复清理尸体都不会再交割在册关系。
        bool record = CanWrite(actor);
        if (!ModClass.I.WorldSaves.Restoring) ExternalPotions.PotionWorld.Book.Release(actor.id);
        Autonomy.PopulationRegister.EndLinks(actor.id, record);
        if (!record) return;
        Autonomy.People.ConfirmDeath(actor, cause);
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
