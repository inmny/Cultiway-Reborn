using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Autonomy;

/// <summary>传承筹备当前缺失的第一项。已具备所有条件时才累积让出的机会。</summary>
internal enum FoundingStep { None, Study, Recruit, Site, Found }

/// <summary>本次入场以来的事实。稳定意愿和未兑现的机会随原版人物存读。</summary>
internal sealed class PersonalPlan
{
    /// <summary>传承的下一步。</summary>
    internal FoundingStep Founding;
    /// <summary>本轮入场后的自然换工次数。</summary>
    internal int Turn;
    /// <summary>离屏人物下次需要完整评估的本地时刻。库存变化会提前唤醒。</summary>
    internal double Reconsider;
    /// <summary>最近一次计划的岗位和效用，用于定向调查和避免反复选择同一份长工。</summary>
    internal string RecentJob;
    /// <summary>同一工作近期连续尝试的次数。</summary>
    internal int Repeats;
    /// <summary>能修行却选了其他活动的次数，随人物读回。</summary>
    internal int PracticeWait;
    /// <summary>有闲置研究材料却先做其他工作的次数。</summary>
    internal int StudyWait;
    /// <summary>记录实际可行且让给其他事务的机会，战斗、保留原版工作和强制履约不参与。</summary>
    internal void FinishRound(Actor actor, string selected, string practice, bool research)
    {
        int train = practice == null ? PracticeWait : selected == practice ? 0 : Math.Min(6, PracticeWait + 1);
        int learn = !research ? StudyWait : selected == ActorJobs.ElixirFinder.id ? 0 : Math.Min(6, StudyWait + 1);
        if (train != PracticeWait) actor.data.set(TrainingKey, train);
        if (learn != StudyWait) actor.data.set(StudyKey, learn);
        PracticeWait = train;
        StudyWait = learn;
    }
    /// <summary>记录成长、研究机会，任务内容仍按当前能力重查。</summary>
    private const string TrainingKey = "Cultiway.AI.TrainingWait", StudyKey = "Cultiway.AI.ResearchWait";
    /// <summary>最近一轮到期评价的结果。</summary>
    internal WorkPriorities Priorities;

    /// <summary>只在主线程读取人物状态。</summary>
    internal WorkNeeds Snapshot(ActorExtend owner)
    {
        var actor = owner.Base;
        float ratio = owner.TryGetComponent(out Xian xian)
            ? xian.wakan / Math.Max(1, actor.stats[BaseStatses.MaxWakan.id]) : 1;
        return new WorkNeeds(actor.id, ratio, actor.hasTrait(ActorTraits.Cultivator.id),
            actor.data.health < actor.getMaxHealth() * .5f, actor.city != null && actor.current_tile?.zone?.city != actor.city, Passed);
    }
    /// <summary>已让给其他事务的可行次数。</summary>
    internal int Passed;
    /// <summary>是否已具备独立开宗的意愿。</summary>
    internal bool WantsSect;
    /// <summary>下一次可重用选址结果的截止时刻。</summary>
    internal double SiteUntil;
    /// <summary>上次评估所在区域。</summary>
    internal TileZone Zone;
    /// <summary>选择是否继续开宗，社会关系变化可令原本无意开宗的散修改变主意。</summary>
    internal void Consider(ActorExtend owner, double now)
    {
        Actor actor = owner.Base;
        var old = Founding;
        Founding = FoundingStep.None;
        if (owner.sect != null)
        {
            if (WantsSect) actor.data.set(Desire, false);
            WantsSect = false;
            SetPassed(actor, 0);
            return;
        }
        if (!GeneralSettings.EnableSectSystems || !GeneralSettings.EnableCultibookSystems ||
            !owner.TryGetComponent(out Xian xian) || xian.CurrLevel < XianLevels.Yuanying) return;
        bool apprentice = SectRules.HasAvailableFounderApprentice(owner);
        if (!WantsSect && (apprentice || actor.hasTrait(ActorTraits.OpenSource) || actor.id % 4 == 0))
        {
            WantsSect = true;
            actor.data.set(Desire, true);
            Testing.SimulationLab.Active?.Session.Record("ai.founding.intent", actor.id);
        }
        if (!WantsSect) return;
        if (owner.GetMainCultibook() == null) Founding = FoundingStep.Study;
        else if (!apprentice) Founding = FoundingStep.Recruit;
        else if (Zone == actor.current_tile?.zone && now < SiteUntil && old is FoundingStep.Site or FoundingStep.Found)
            Founding = old;
        else
        {
            Zone = actor.current_tile?.zone;
            Founding = SectRules.CanFoundSect(owner) ? FoundingStep.Found : FoundingStep.Site;
            SiteUntil = now + (Founding == FoundingStep.Found ? 8 : 45);
        }
        if (Founding != FoundingStep.Found) SetPassed(actor, 0);
        if (old != Founding) Testing.SimulationLab.Active?.Session.Record("ai.founding." + Founding, actor.id);
    }

    /// <summary>意愿保存在原版人物的自定义数据中。</summary>
    private const string Desire = "Cultiway.AI.FoundSect";
    /// <summary>只在计数变化时写回。</summary>
    private const string Missed = "Cultiway.AI.Passed";
    /// <summary>读档与跨界时重新绑定。</summary>
    internal PersonalPlan(Actor actor)
    {
        actor.data.get(Desire, out WantsSect, false);
        actor.data.get(Missed, out Passed, 0);
        actor.data.get(TrainingKey, out PracticeWait, 0);
        actor.data.get(StudyKey, out StudyWait, 0);
        Priorities = Snapshot(actor.GetExtend()).Evaluate();
    }

    /// <summary>实际让出机会或完成计划后更新。</summary>
    internal void SetPassed(Actor actor, int count)
    {
        if (count == Passed) return;
        Passed = count;
        actor.data.set(Missed, count);
        Priorities = Snapshot(actor.GetExtend()).Evaluate();
    }
}

/// <summary>主世界只保留已参与决策的生灵。按库存变化或到期时间更新事实。</summary>
internal sealed partial class PersonalPlans : BaseSystem
{
    /// <summary>主图入口，洞天各自持有队列。</summary>
    internal static readonly PersonalPlans Main = new();
    /// <summary>本世界的本地时钟队列。</summary>
    internal readonly DecisionSpace Space = new();
    /// <summary>按稳定人物号绑定。</summary>
    private readonly Dictionary<long, PersonalPlan> records = new();

    /// <summary>绑定真实库存事件和换图边界。</summary>
    internal void Attach()
    {
        InventoryLifecycle.RegisterAfterItemAdded(InventoryChanged);
        InventoryLifecycle.RegisterAfterItemExtracted(InventoryChanged);
        MainWorldActorTasks.Instance.Departed += Depart;
        ModClass.I.WorldSaves.WorldCleared += ClearWorld;
        ModClass.I.GeneralLogicSystems.Add(this);
    }

    /// <summary>已入场的人物才需要提前唤醒。</summary>
    private void InventoryChanged(IHasInventory inventory, Entity item)
    {
        if (inventory is ActorExtend owner && owner.Base?.data != null && records.TryGetValue(owner.Base.id, out var plan))
        {
            plan.Reconsider = 0;
            Space.Schedule(owner.Base.id, SimulationTime.DiagnosticTime);
        }
    }

    /// <summary>离屏只推迟昂贵的工作评估。紧急响应、履约、已就绪的长期目标不等待。</summary>
    internal bool Deferred(Actor actor) => records.TryGetValue(actor.id, out var plan) &&
        plan.Founding != FoundingStep.Found && plan.Reconsider > SimulationTime.DiagnosticTime;

    /// <summary>在安全的工作边界更新目标。</summary>
    internal PersonalPlan Get(ActorExtend owner)
    {
        long id = owner.Base.id;
        if (!records.TryGetValue(id, out var plan)) records[id] = plan = new PersonalPlan(owner.Base);
        double now = SimulationTime.DiagnosticTime;
        plan.Consider(owner, now);
        Space.Schedule(id, now + 60 + id % 31);
        return plan;
    }

    /// <summary>每轮复用同一批缓冲，避免按人物申请任务。</summary>
    private readonly WorkBatch batch = new(128);

    /// <summary>每次只推进一小批到期人物，保留未到期的计划。</summary>
    protected override void OnUpdateGroup()
    {
        double now = SimulationTime.DiagnosticTime;
        SupplyOrders.Expire(now);
        int count = 0;
        int generation = Space.Generation;
        for (int i = 0; i < batch.Inputs.Length && Space.Take(now, out long id); i++)
        {
            var actor = World.world.units.get(id);
            if (actor == null || !actor.isAlive() || !actor.TryGetExtend(out var owner) ||
                ModClass.I.SubWorldManager?.TryGetVisitor(id, out _, out _) == true)
            {
                records.Remove(id);
                continue;
            }
            var plan = Get(owner);
            batch.Inputs[count++] = plan.Snapshot(owner);
        }
        if (count == 0) return;
        bool parallel = batch.Evaluate(count, true);
        if (generation != Space.Generation) return;
        for (int i = 0; i < count; i++)
            if (records.TryGetValue(batch.Inputs[i].Actor, out var plan)) plan.Priorities = batch.Results[i];
        Testing.SimulationLab.Active?.Session.Add(parallel ? "ai.parallel" : "ai.local", count);
    }

    /// <summary>人员离场时意愿随原人物保留，当前工作预留归还本地。</summary>
    internal void Depart(long id)
    {
        records.Remove(id);
        Space.Remove(id);
        SupplyOrders.Cancel(id);
    }

    /// <summary>世界卸载后不得沿用旧人物和位置。</summary>
    private void ClearWorld()
    {
        SupplyOrders.Clear();
        Space.Clear();
        records.Clear();
    }
}
