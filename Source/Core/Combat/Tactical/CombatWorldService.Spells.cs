using Cultiway.Const;
using Cultiway.Utils.Extension;

namespace Cultiway.Core.Combat.Tactical;

public static partial class CombatWorldService
{
    /// <summary>人物入口和批量任务共用目标执行；返回真表示本轮由模组负责。</summary>
    /// <param name="actor">实际人物。</param><param name="elapsed">本轮经过的世界秒数。</param>
    internal static bool TryUpdateEnemyTarget(Actor actor, float elapsed)
    {
        if (!ShouldTakeOver(actor))
        {
            // 击退只暂停本人的行动，保留交战目标。落地后让原计划按实际落点更新。
            if (actor?.under_forces == true && TacticalCombatSettings.Enabled && actor.isAlive() && !actor.isInMagnet() &&
                !ControllableUnit.isControllingUnit(actor) && ActorStates.TryGetValue(actor.id, out var runtime) &&
                runtime.IsEngaged && PrefersTechniques(actor.GetExtend(), actor.attack_target))
            {
                runtime.RecoveringControl = true;
                runtime.Exchange = null;
                runtime.NextPlanAt = 0d;
                runtime.LastProgressAt = CurrentTime;
                return true;
            }
            ReleaseActorTakeover(actor);
            // 附体有自己的出手入口。已有敌意不能再经原版的自主目标更新施法或扣费。
            return GeneralSettings.EnableSkillSystems && ControllableUnit.isControllingUnit(actor);
        }

        if (!actor._update_done && !actor._beh_skip && ExecutePlan(actor, elapsed)) actor.skipBehaviour();
        return true;
    }

    /// <summary>已有目标、受击、群体号令和主动动作仍逐次核验。和平人物复用原版到期时钟。</summary>
    /// <param name="actor">当前批次成员。</param>
    internal static bool SearchDue(Actor actor)
    {
        if (actor._update_done) return false;
        if (actor._beh_skip) return IsEngaged(actor);
        if (actor._timeout_targets <= 0f || actor.attack_target != null || actor._aggression_targets.Count > 0)
            return true;
        if (ActorStates.Count != 0 && ActorStates.TryGetValue(actor.id, out var runtime) &&
            (runtime.CurrentTargetId != 0 || runtime.ExternalTargetDirty || runtime.IsEngaged ||
             runtime.Plan?.HasEnemy == true || runtime.IncomingThreats.Count > 0)) return true;
        return TryGetExistingGroupState(actor, out var group) && (group.Routed || group.DirectiveExpiresAt > CurrentTime);
    }

    /// <summary>已经没有任何执行对象的目标容器成员，无需构造或查询计划。</summary>
    /// <param name="actor">当前批次成员。</param>
    internal static bool HasTargetWork(Actor actor) => actor.attack_target != null || ActorStates.Count != 0 && ActorStates.ContainsKey(actor.id);

    /// <summary>人物入口和普通批量任务共用同步规划，协作批量路径继续使用自己的并行准备。</summary>
    /// <param name="actor">实际人物。</param>
    internal static bool TryUpdateEnemySearch(Actor actor)
    {
        // 原版和战术入口都要等待和平探测时钟。已有目标仍需原版检查战斗任务。
        if (TacticalCombatSettings.Enabled && !SearchDue(actor)) return true;
        if (!ShouldTakeOver(actor)) return false;
        PlanOwned(actor);
        return true;
    }

    /// <summary>到达掠行中段时从当前位置重查可移动施放的攻击，避免沿用起飞前的地面快照。</summary>
    internal static void CastWhileMoving(Actor actor)
    {
        if (!ShouldTakeOver(actor) || actor.attack_target is not Actor enemy || !CanEngageTarget(actor, enemy) ||
            !ActorStates.TryGetValue(actor.id, out var runtime) || runtime.Plan is not { HasEnemy: true } plan ||
            plan.PrimaryEnemy.Object != enemy || !actor.isAllowedToLookForEnemies() || actor.hasTag("frozen_ai")) return;
        using var actions = new ListPool<CombatActionCandidate>();
        using var choices = new ListPool<CombatPlannedAction>();
        CombatActionService.Collect(actor.GetExtend(), enemy, null, 1f, null, actions);
        foreach (var action in actions)
        {
            if (!action.Profile.CanCastConcurrently || !action.IsReady || action.Profile.BaseWeight <= 0f ||
                !action.Profile.HasPurpose(CombatActionPurpose.Offense | CombatActionPurpose.Control) ||
                !IsWithinImmediateActionRange(actor, enemy, enemy, action)) continue;
            var use = action.Profile.HasPurpose(CombatActionPurpose.Offense) ? CombatActionUse.Offense : CombatActionUse.Control;
            choices.Add(new CombatPlannedAction(action, use, plan.PrimaryEnemy));
        }
        CastFromChoices(actor, runtime, plan, choices, CurrentTime, 1);
    }

    /// <summary>沿用当前可用动作，每轮轮换启动数种独立能力；逐次验证实际占用、目标与支付，不等待普攻恢复。</summary>
    /// <param name="actor">自主战斗中的人物。</param>
    /// <param name="runtime">当前世界的战斗状态。</param>
    /// <param name="now">实际世界时间。</param>
    private static void TryCastSpellVolley(Actor actor, CombatActorRuntime runtime, double now)
    {
        CombatPlan plan = runtime.Plan;
        if (now < runtime.NextSpellVolleyAt || plan == null || !plan.HasEnemy ||
            plan.ActionSequence.Length == 0 || !CanEngageTarget(actor, plan.PrimaryEnemy.Object)) return;

        // 先收集本轮候选，再按真实成功时间尝试。列表重排不应重置法术的等待次序。
        runtime.NextSpellVolleyAt = now + TacticalCombatSettings.SpellVolleyInterval;
        using var choices = new ListPool<CombatPlannedAction>();
        for (int i = 0; i < plan.ActionSequence.Length; i++)
        {
            CombatPlannedAction action = plan.ActionSequence[i];
            if (action.Candidate.Profile.CanCastConcurrently) choices.Add(action);
        }

        CastFromChoices(actor, runtime, plan, choices, now, TacticalCombatSettings.SpellVolleyLimit);
    }

    /// <summary>同一人物多次掠过时优先选择最久没有真正出手的法术。</summary>
    internal static CombatPlannedAction NextSpell(CombatActorRuntime runtime, ListPool<CombatPlannedAction> choices)
    {
        int next = 0;
        double oldest = double.MaxValue;
        for (int i = 0; i < choices.Count; i++)
        {
            double last = runtime.SpellLastStartedAt.TryGetValue(choices[i].Candidate.Key, out double value)
                ? value
                : double.MinValue;
            if (last >= oldest) continue;
            oldest = last;
            next = i;
        }

        CombatPlannedAction action = choices[next];
        choices.RemoveAt(next);
        return action;
    }

    /// <summary>沿用已有轮换、当前射程、冷却、正式施放和结果记录。</summary>
    private static void CastFromChoices(Actor actor, CombatActorRuntime runtime, CombatPlan plan,
        ListPool<CombatPlannedAction> choices, double now, int limit)
    {
        int cast = 0;
        while (choices.Count > 0)
        {
            CombatPlannedAction action = NextSpell(runtime, choices);
            CombatActionCandidate candidate = action.Candidate;
            BaseSimObject target = ResolveActionTarget(actor, plan, action);
            if (target.isRekt() || !IsWithinPlannedActionRange(actor, plan, action, target)) continue;
            var context = new CombatActionExecutionContext(actor.GetExtend(), plan.PrimaryEnemy.Object,
                target, action.Use, target.GetSimPos());

            // 继续走同一能力入口；前一法术已经支付，后一法术必须按剩余资源重新检查。
            CombatExecutionStatus result = CombatActionService.Execute(candidate, context, shareAttackRecovery: false);
            CombatDiagnostics.RecordExecution(result);
            if (result != CombatExecutionStatus.Started) continue;
            runtime.SpellLastStartedAt[candidate.Key] = now;
            runtime.LastProgressAt = now;
            runtime.ActiveActionUse = action.Use;
            runtime.ActionPresentationUntil = now + TacticalCombatSettings.ActionPresentationDuration;
            if (++cast >= limit) break;
        }
    }
}
