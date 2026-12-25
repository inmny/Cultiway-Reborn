using System;
using System.Collections.Generic;
using System.Linq;
using ai.behaviours;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using static Cultiway.Content.Knowledge.Scholarship;

namespace Cultiway.Content.Knowledge;

/// <summary>按紧迫程度排列。只有真实经历可以提出选题。</summary>
internal enum Motive { None, Reading, Practice, Shortage, Exhaustion, Hurt, Defended, Conversation }

/// <summary>一次尝试的直接依据和交付方法。委托只在当前行为使用，不跨帧持有实物。</summary>
internal sealed class Proposal(string id, string title, int merit, Chapter[] sources, Func<Chapter> finish)
{
    internal readonly string Id = id, Title = title;
    internal readonly Chapter[] Sources = sources;
    internal readonly Func<Chapter> Finish = finish;
    /// <summary>仅包装无实物引用的方案差异，界面展开时才组织文字。</summary>
    internal Func<string> Comparison;
    internal int Score(Sect sect) => merit + Sources.Max(p => Tradition.Preference(sect, p.Key));
}

/// <summary>一人一项。登记经历只写人物资料，派工时再选题，完工时按原输入复查。</summary>
internal struct Inquiry : IComponent
{
    private const string Event = "Cultiway.Inquiry.Motive", Amount = "Cultiway.Inquiry.Amount";
    public Motive Reason;
    /// <summary>开工时锁定启发者，后来发生的谈话不能改变署名。</summary>
    public long InspiredBy;
    public Motive Approach;
    public int Count;
    public double After;
    public string Plan, Title, Result;
    public string[] Inputs;
    public bool Publishing;

    internal readonly bool Valid => Reason is >= Motive.None and <= Motive.Conversation && Count is >= 0 and <= 99 &&
        After >= 0 && !double.IsInfinity(After) && (Inputs == null || Inputs.Length <= Limit && Inputs.All(k => !string.IsNullOrEmpty(k))) &&
        (!Publishing || Result != null);

    internal static void Attach()
    {
        ActorExtend.DamageSettled += (actor, source, lost, _, _) =>
        {
            if (lost > 0 && source != null && source != actor.Base) Observe(actor, Motive.Hurt);
        };
        ActorExtend.ShieldAbsorptionConfirmed += (actor, absorbed) =>
        {
            if (absorbed > 0 && actor.TryGetExtend(out var owner)) Observe(owner, Motive.Defended);
        };
    }

    /// <summary>普通命中不扫描背包。更高优先级的经历可以取代尚未开工的想法。</summary>
    internal static void Observe(ActorExtend actor, Motive reason, int amount = 1)
    {
        if (actor?.Base?.data == null || !actor.HasCultisys<Xian>() || !actor.Base.hasCity() ||
            !actor.Base.isSapient() || actor.Base.isBaby()) return;
        var data = actor.Base.data;
        data.get(Event, out int prior, 0);
        if (prior > (int)reason) return;
        data.get(Amount, out int total, 0);
        if (prior != (int)reason) data.set(Event, (int)reason);
        data.set(Amount, Math.Min(99, amount + (prior == (int)reason ? total : 0)));
    }

    internal static Motive Pending(Actor actor, out int count)
    {
        actor.data.get(Event, out int value, 0);
        actor.data.get(Amount, out count, 0);
        return value is > 0 and <= (int)Motive.Defended ? (Motive)value : Motive.None;
    }

    /// <summary>谈话可以单独启发研究，不增加出手或读书次数。</summary>
    private static Motive Direction(Actor actor, out int count)
    {
        var reason = Pending(actor, out count);
        if (reason >= Motive.Shortage || Interaction.Contact.Read(actor).Plan == null) return reason;
        count = 1;
        return Motive.Conversation;
    }

    /// <summary>已开始的研究和待写成果和其他未完工作一起参选，不能越过战斗或在制订单。</summary>
    internal static void Continue(ActorExtend actor, ref WorkChoice choice)
    {
        if (!actor.E.TryGetComponent(out Inquiry state) || actor.E.HasComponent<ResearchProject>() ||
            choice.Tier == WorkTier.Commitment) return;
        var person = actor.Base;
        if (state.Publishing && person.hasHouse() && person.hasLanguage() && person.hasCulture() &&
            SectScripturePolicy.CanContribute(person, actor.sect))
            choice.Offer(ActorJobs.BookWriter.id, 75, WorkTier.Goal);
        else if (state.Plan != null && Workshop.Site(person, out _) != null)
            choice.Offer(ActorJobs.Scholar.id, 65, WorkTier.Goal);
    }

    /// <summary>仍受日常仲裁、已有工作、门规、饥饿和战斗约束。这里只提出工作。</summary>
    internal static bool Offer(ActorExtend actor, ref WorkChoice choice)
    {
        var person = actor.Base;
        if (actor.E.HasComponent<ResearchProject>()) return false;
        actor.E.TryGetComponent(out Inquiry state);
        if (state.Plan != null) return false;
        var reason = Direction(person, out int count);
        if (reason == Motive.None || reason == Motive.Practice && count < 5 ||
            WorldCalendar.Today < state.After) return false;
        if (Workshop.Site(person, out _) == null) return false;
        choice.Offer(ActorJobs.Scholar.id, 49 + Math.Min(15, count * 2),
            reason >= Motive.Hurt ? WorkTier.Goal : WorkTier.Routine);
        return true;
    }

    /// <summary>首次选题冻结依据，旅途中更改的所学、材料或施术资格不能偷换研究结果。</summary>
    internal static bool Work(ActorExtend actor, bool finish)
    {
        if (actor.E.HasComponent<ResearchProject>() || !actor.HasCultisys<Xian>()) return false;
        actor.E.TryGetComponent(out Inquiry state);
        var person = actor.Base;
        if (state.Plan == null)
        {
            if (finish) return false;
            var reason = Direction(person, out int count);
            if (reason == Motive.None || WorldCalendar.Today < state.After) return false;
            if (reason != Motive.Conversation)
            {
                person.data.set(Event, 0);
                person.data.set(Amount, 0);
            }
            state = new Inquiry { Reason = reason, Count = count,
                Approach = reason == Motive.Conversation ? Interaction.Contact.Read(person).Approach : reason };
        }
        var options = Scholarship.Proposals(actor, state.Approach == Motive.None ? state.Reason : state.Approach);
        Proposal selected;
        if (state.Plan == null)
        {
            var hint = Interaction.Contact.Read(person);
            selected = options.OrderByDescending(p => p.Id == hint.Plan && p.Sources.Any(s => s.Key == hint.Idea))
                .ThenByDescending(p => p.Score(actor.sect)).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
            if (hint.Plan != null && selected?.Id == hint.Plan && selected.Sources.Any(s => s.Key == hint.Idea))
                state.InspiredBy = hint.InspiredBy;
            if (state.Reason == Motive.Conversation || state.InspiredBy != 0)
            {
                hint.Plan = null;
                hint.Idea = null;
                hint.InspiredBy = 0;
                actor.E.AddComponent(hint);
                if (state.InspiredBy == 0) return false;
            }
        }
        else
        {
            var frozen = state;
            selected = options.FirstOrDefault(p => p.Id == frozen.Plan &&
                p.Sources.Select(source => source.Key).SequenceEqual(frozen.Inputs));
        }
        if (!finish && selected != null)
        {
            state.Plan = selected.Id;
            state.Title = selected.Title;
            state.Inputs = selected.Sources.Select(source => source.Key).ToArray();
            actor.E.AddComponent(state);
            return true;
        }
        Chapter result = selected?.Finish();
        if (result != null)
        {
            bool fresh = KnowledgeRegistry.Find(result.Key) == null;
            ResearchService.Complete(actor, result, selected.Sources);
            if (fresh && state.InspiredBy > 0 && KnowledgeRegistry.Find(result.Key) is { } entry &&
                entry.AuthorId == person.id) entry.InspiredBy = state.InspiredBy;
            state.Title = result.Title;
            state.Result = result.Key;
            state.Publishing = SectScripturePolicy.CanContribute(person, actor.sect) && person.hasHouse();
            Workload.Complete(person, "inquiry");
            PersonalPlans.Main.Advanced(person, GrowthPath.Research);
        }
        state.Plan = null;
        state.After = WorldCalendar.Today + (result == null ? 30 : 90);
        actor.E.AddComponent(state);
        return result != null;
    }

    /// <summary>按所需术式合卷，资料缺失或重复时保留个人成果，不发入藏奖励。</summary>
    internal static bool Publish(ActorExtend actor, SectScriptureContributionPlanner.Shelf shelf, Chapter[] available)
    {
        if (!actor.E.TryGetComponent(out Inquiry state) || !state.Publishing) return false;
        state.Publishing = false;
        actor.E.AddComponent(state);
        var page = available.FirstOrDefault(p => p.Key == state.Result);
        if (page == null || !shelf.Adds(page)) return false;
        var related = Required(actor, page, available).Where(p => p.Key != page.Key).Distinct().ToArray();
        if (related.Length >= Limit) return false;
        return ScriptureWritingService.Store(actor.Base, shelf, [page, .. related]);
    }
}

/// <summary>正式工位、到达和工时由共用行为推进，这里仅开启或提交选题。</summary>
internal sealed class Investigation(bool finish) : BehaviourActionActor
{
    public override BehResult execute(Actor actor) =>
        Inquiry.Work(actor.GetExtend(), finish) || finish ? BehResult.Continue : BehResult.Stop;
}
