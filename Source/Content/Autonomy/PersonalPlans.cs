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
    }

    /// <summary>实际让出机会或完成计划后更新。</summary>
    internal void SetPassed(Actor actor, int count)
    {
        if (count == Passed) return;
        Passed = count;
        actor.data.set(Missed, count);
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
        ModClass.I.WorldSaves.WorldCleared += ClearWorld;
        ModClass.I.GeneralLogicSystems.Add(this);
    }

    /// <summary>已入场的人物才需要提前唤醒。</summary>
    private void InventoryChanged(IHasInventory inventory, Entity item)
    {
        if (inventory is ActorExtend owner && owner.Base?.data != null && records.ContainsKey(owner.Base.id))
            Space.Schedule(owner.Base.id, SimulationTime.DiagnosticTime);
    }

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

    /// <summary>每次只推进一小批到期人物，保留未到期的计划。</summary>
    protected override void OnUpdateGroup()
    {
        double now = SimulationTime.DiagnosticTime;
        for (int i = 0; i < 64 && Space.Take(now, out long id); i++)
        {
            var actor = World.world.units.get(id);
            if (actor == null || !actor.isAlive() || !actor.TryGetExtend(out var owner) ||
                ModClass.I.SubWorldManager?.TryGetVisitor(id, out _, out _) == true)
            {
                records.Remove(id);
                continue;
            }
            Get(owner);
        }
    }

    /// <summary>世界卸载后不得沿用旧人物和位置。</summary>
    private void ClearWorld()
    {
        Space.Clear();
        records.Clear();
    }
}
