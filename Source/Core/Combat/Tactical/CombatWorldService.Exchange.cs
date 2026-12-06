using System;
using System.Collections.Generic;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.Combat.Tactical;

public static partial class CombatWorldService
{
    /// <summary>实机可订阅直接交手双方的观察、窗口结果和已受理招式。</summary>
    public static event Action<CombatExchangeObservation> ExchangeObserved;

    /// <summary>读取这个人已经看到且站在路径内的一次真实起手。</summary>
    internal static bool SeesIncomingStrike(Actor actor, Actor source, double now) =>
        ActorStates.TryGetValue(actor.id, out var runtime) && runtime.Exchange is { Closed: false } window &&
        window.Source == source && now < window.ActiveFrom && window.InPath(actor.current_position);

    /// <summary>只有仍能看见这位敌人的自主人物可以观察。</summary>
    internal static bool CanObserveExchange(Actor observer, Actor source) => ShouldTakeOver(observer) &&
        !source.isRekt() && source.isAlive() && observer.isAlive() && observer.hasHealth() &&
        observer.isAllowedToLookForEnemies() && !observer.hasTag("frozen_ai") &&
        IsInsideSightChunks(observer, source) && CanEngageTarget(observer, source);

    /// <summary>接受新作用段，只写入个人记忆，等下一次战术推进再决定。</summary>
    internal static void ObserveExchange(CombatExchange window, double now)
    {
        var actor = window.Observer;
        var runtime = GetOrCreateActorState(actor);
        // 亲眼看见现有对手起手时仍更新记忆，只有新敌人才需要立即重作普通战斗计划。
        RecordPerceivedContact(actor, window.Source, window.Source.current_position, now, refreshPlan: actor.attack_target != window.Source);
        if (window.InPath(actor.current_position)) window.Result |= CombatExchangeResult.InPath;
        // 已经关注其他敌人时仍可看到来招，但不会替自己换目标或中断已经支付的步法。
        if ((actor.attack_target.isRekt() || actor.attack_target == window.Source) &&
            (runtime.Exchange == null || runtime.Exchange.Source == window.Source || runtime.Exchange.Until <= now))
        {
            runtime.Exchange = window;
            window.ConsideredStep = true;
            if ((window.Result & CombatExchangeResult.InPath) != 0 && now < window.ActiveFrom)
            {
                var owner = SkillCasterContextService.Resolve(actor.GetExtend());
                int index = 0;
                if (owner.IsValid && FindLearnedStep(owner.Owner.GetLearnedSkillsInOrder(), ref index, out _, out _))
                {
                    window.ConsideredStep = false;
                    window.DecideAt = now + Mathf.Lerp(.09f, .045f, Mathf.Clamp01(actor.stats["skill_combat"]));
                }
            }
        }
        PublishExchange(window, CombatExchangeKind.Observed, now);
    }

    /// <summary>窗口实际关闭后读取原路径与当下站位，一段只通知一次。</summary>
    internal static void CloseExchange(CombatExchange window, double now, double recoveryUntil)
    {
        if (window.Closed) return;
        window.Closed = true;
        window.Until = recoveryUntil;
        if (window.Observer.data?.id != window.ObserverId || window.Source.data?.id != window.SourceId) return;
        if ((window.Result & CombatExchangeResult.InPath) != 0 && !window.InPath(window.Observer.current_position))
            window.Result |= CombatExchangeResult.LeftPath;
        if (ActorStates.TryGetValue(window.ObserverId, out var runtime) && runtime.Exchange == window)
        {
            // 实际清出的方向才有回手机会，碰人、受阻、中断各自保留原结果。
            if (window.Result != (CombatExchangeResult.InPath | CombatExchangeResult.LeftPath) || recoveryUntil <= now)
                runtime.Exchange = null;
            else
            {
                window.DecideAt = now;
                RequestDecisionRefresh(runtime);
            }
        }
        PublishExchange(window, CombatExchangeKind.WindowClosed, now);
    }

    /// <summary>原招结束、控制归还或下一段开始后，任何旧机会当即失效。</summary>
    internal static void EndExchange(CombatExchange window)
    {
        if (window != null && ActorStates.TryGetValue(window.ObserverId, out var runtime) && runtime.Exchange == window)
            runtime.Exchange = null;
    }

    /// <summary>按事件世界时点复制结果，仅在订阅时生成记录。</summary>
    internal static void PublishExchange(CombatExchange window, CombatExchangeKind kind, double now,
        string ability = null, Vector2 aim = default, long thirdPartyId = 0) =>
        ExchangeObserved?.Invoke(new CombatExchangeObservation(window, kind, now, ability, aim, thirdPartyId));

    /// <summary>只在已经实际扣血后清除守方的当前机会，同一窗口至多发出一次失效通知。</summary>
    private static void OnExchangeHealthLost(Actor victim, BaseSimObject attacker, int lost, Vector3? contact)
    {
        if (victim == null || attacker is not Actor third || victim == third ||
            !ActorStates.TryGetValue(victim.id, out var runtime) || runtime.Exchange is not { } window ||
            window.Source == third || window.Observer != victim || window.ObserverId != victim.id) return;
        runtime.Exchange = null;
        PublishExchange(window, CombatExchangeKind.ThirdPartyHit, CurrentTime, aim: contact ?? victim.GetSimPos(), thirdPartyId: third.id);
    }

    /// <summary>只从正式战术执行入口发起行动，接触和通知栈内不插入新施放。</summary>
    private static bool TickExchange(Actor actor, CombatActorRuntime runtime, double now)
    {
        if (runtime.ChoosingExchange) return true;
        CombatExchange window = runtime.Exchange;
        if (window == null) return false;
        if (window.Closed && now >= window.Until || actor.id != window.ObserverId || window.Source.data?.id != window.SourceId ||
            !CanObserveExchange(actor, window.Source) || !actor.attack_target.isRekt() && actor.attack_target != window.Source ||
            actor.is_unconscious || actor.under_forces || actor.stats.hasTag(ActorControlTags.Staggered))
        {
            runtime.Exchange = null;
            return false;
        }
        if ((window.Result & CombatExchangeResult.InPath) == 0 || actor.isImmovable()) return false;
        if (!window.Closed)
        {
            if (window.Defended) return true;
            if (window.ConsideredStep || now >= window.ActiveFrom) return false;
        }
        if (ActorActionControl.IsBusy(actor.id)) return false;
        if (now < window.DecideAt) return !window.Closed;
        runtime.ChoosingExchange = true;
        try
        {
            if (window.Closed)
            {
                if (actor.attack_target != window.Source || actor.attack_timer > 0f) return false;
                window.DecideAt = now + .08d;
                return TryCounter(actor, runtime, window, now);
            }
            window.ConsideredStep = true;
            return TryStep(actor.GetExtend(), window, now);
        }
        finally { runtime.ChoosingExchange = false; }
    }

    /// <summary>沿既有规划的合法落点尝试已学步法。检查受时间限制，不另作寻路。</summary>
    private static bool TryMoveWithLearnedStep(Actor actor, CombatActorRuntime runtime, CombatPlan plan, double now)
    {
        if (now < runtime.NextFootworkAt || runtime.Exchange is { Closed: false } || actor.is_unconscious ||
            actor.under_forces || actor.isImmovable() || actor.stats.hasTag(ActorControlTags.Staggered) ||
            ActorActionControl.IsBusy(actor.id)) return false;
        Vector2 goal = plan.Position.Position;
        if ((goal - actor.current_position).sqrMagnitude < 1f) return false;
        runtime.NextFootworkAt = now + 1d;
        var caster = actor.GetExtend();
        var context = SkillCasterContextService.Resolve(caster);
        if (!context.IsValid) return false;
        foreach (Entity skill in context.Owner.GetLearnedSkillsInOrder())
        {
            if (skill.IsNull || !skill.TryGetComponent(out SpecializedActiveAbility entry)) continue;
            var handle = new ActiveAbilityHandle(entry.ProviderId, skill, entry.EntryId);
            if (!ActiveAbilityService.TryResolveProvider(handle, out var provider) || provider is not ICombatStepRoute route ||
                !route.TryAimMovement(actor, handle, goal, out var aim)) continue;
            var key = new CombatActionKey(handle.ProviderId, skill.Pid, handle.EntryId);
            if (!IsActionReady(actor, key) || !ActiveAbilityService.TryUse(caster, handle,
                new ActiveAbilityTarget(null, aim, attackKingdom: actor.kingdom), ActiveAbilityUseOrigin.Autonomous)) continue;
            runtime.NextFootworkAt = now + 2d;
            runtime.LastProgressAt = now;
            CombatMovementService.Invalidate(runtime, clearBearing: false);
            return true;
        }
        return false;
    }

    /// <summary>按学习顺序找下一项能侧移的招式。起手时只查资格，实际出手时再查路线和支付。</summary>
    private static bool FindLearnedStep(IReadOnlyList<Entity> learned, ref int index,
        out ActiveAbilityHandle handle, out ICombatStepRoute route)
    {
        while (index < learned.Count)
        {
            var skill = learned[index++];
            if (skill.IsNull || !skill.TryGetComponent(out SpecializedActiveAbility entry)) continue;
            handle = new ActiveAbilityHandle(entry.ProviderId, skill, entry.EntryId);
            if (!ActiveAbilityService.TryResolveProvider(handle, out var provider) ||
                provider is not ICombatStepRoute step || !step.HasStepRoute(handle)) continue;
            route = step;
            return true;
        }
        handle = default;
        route = null;
        return false;
    }

    /// <summary>反应时间已到，从当前所有者的已学列表尝试合法的侧步，受理一项即结束。</summary>
    private static bool TryStep(ActorExtend actor, CombatExchange window, double now)
    {
        var context = SkillCasterContextService.Resolve(actor);
        if (!context.IsValid || !window.InPath(actor.Base.current_position)) return false;
        var learned = context.Owner.GetLearnedSkillsInOrder();
        int index = 0;
        while (FindLearnedStep(learned, ref index, out var handle, out var route))
        {
            if (!route.TryAimStep(actor, handle, window, now, out Vector2 aim)) continue;
            var key = new CombatActionKey(handle.ProviderId, handle.Source.IsNull ? 0 : handle.Source.Pid, handle.EntryId);
            if (!IsActionReady(actor.Base, key) || !ActiveAbilityService.TryUse(actor, handle,
                new ActiveAbilityTarget(null, aim, attackKingdom: actor.Base.kingdom), ActiveAbilityUseOrigin.Autonomous)) continue;
            window.Defended = true;
            PublishExchange(window, CombatExchangeKind.StepStarted, now, handle.EntryId, aim);
            return true;
        }
        return false;
    }

    /// <summary>重新收集当前可用的招式，在真实距离、出手时间和招式权重下择一回手。</summary>
    private static bool TryCounter(Actor actor, CombatActorRuntime runtime, CombatExchange window, double now)
    {
        Actor enemy = window.Source;
        var caster = actor.GetExtend();
        using var candidates = new ListPool<CombatActionCandidate>();
        CombatActionService.Collect(caster, enemy, null, 1f, null, candidates);
        CombatActionCandidate selected = null;
        float total = 0f;
        foreach (var candidate in candidates)
        {
            var profile = candidate.Profile;
            if (!candidate.IsReady || profile.BaseWeight <= 0 ||
                !profile.HasPurpose(CombatActionPurpose.Offense | CombatActionPurpose.Control) ||
                candidate.Payload is not ActiveAbilityHandle handle ||
                !IsWithinImmediateActionRange(actor, enemy, enemy, candidate) ||
                !ActiveAbilityService.TryResolveProvider(handle, out var provider) || provider is not ICombatCounterTiming timing) continue;
            float delay = timing.CounterSeconds(handle, enemy);
            float remaining = (float)(window.Until - now);
            if (!(delay < remaining)) continue;
            float weight = profile.BaseWeight * (1f + (remaining - delay) / remaining) / (1f + profile.ResourceCost);
            total += weight;
            if (Randy.randomFloat(0f, total) <= weight) selected = candidate;
        }
        if (selected == null) return false;
        var use = selected.Profile.HasPurpose(CombatActionPurpose.Offense) ? CombatActionUse.Offense : CombatActionUse.Control;
        Vector3 aim = enemy.GetSimPos();
        var context = new CombatActionExecutionContext(caster, enemy, enemy, use, aim);
        CombatExecutionStatus result = CombatActionService.Execute(selected, context);
        CombatDiagnostics.RecordExecution(result);
        if (result != CombatExecutionStatus.Started) return false;
        EndExchange(window);
        runtime.LastProgressAt = now;
        runtime.ActiveActionUse = use;
        runtime.ActionPresentationUntil = now + TacticalCombatSettings.ActionPresentationDuration;
        ApplyActionMovementConstraint(actor, runtime, selected, now, false);
        PublishExchange(window, CombatExchangeKind.CounterStarted, now, selected.Key.EntryId, aim);
        return true;
    }
}
