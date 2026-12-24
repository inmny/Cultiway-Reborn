using System;
using System.Collections.Generic;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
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

    /// <summary>远程预警限于直接交锋、已学身法且没有占用上一段回手机会的人物。</summary>
    internal static bool CanReact(Actor observer, Actor source, double now) =>
        observer.attack_target == source && ActorStates.TryGetValue(observer.id, out var runtime) &&
        runtime.NextEvadeAt <= now && (runtime.Exchange == null || runtime.Exchange.Until <= now) &&
        PrefersTechniques(observer.GetExtend(), source) && ReadRoutes(observer, runtime);

    /// <summary>接受新作用段，只写入个人记忆，等下一次战术推进再决定。</summary>
    internal static void ObserveExchange(CombatExchange window, double now)
    {
        var actor = window.Observer;
        var runtime = GetOrCreateActorState(actor);
        // 亲眼看见现有对手起手时仍更新记忆，只有新敌人才需要立即重作普通战斗计划。
        RecordPerceivedContact(actor, window.Source, window.Source.current_position, now, refreshPlan: actor.attack_target != window.Source);
        TrackExchange(runtime, window, now, actor.current_position, actor.attack_target.isRekt() || actor.attack_target == window.Source);
    }

    /// <summary>两种场地都先看实际脚点是否在来路内，再按本人的反应时间决定是否来得及。</summary>
    internal static void TrackExchange(CombatActorRuntime runtime, CombatExchange window, double now,
        Vector2 foot, bool watching)
    {
        var actor = window.Observer;
        if (window.InPath(foot)) window.Result |= CombatExchangeResult.InPath;
        // 已经关注其他敌人时仍可看到来招，但不会替自己换目标或中断已经支付的步法。
        if (watching &&
            (runtime.Exchange == null || runtime.Exchange.Source == window.Source || runtime.Exchange.Until <= now))
        {
            runtime.Exchange = window;
            window.ConsideredStep = true;
            if ((window.Result & CombatExchangeResult.InPath) != 0 && now < window.ActiveFrom)
            {
                if (ReadRoutes(actor, runtime))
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
        ActorStates.TryGetValue(window.ObserverId, out var runtime);
        FinishExchange(runtime, window, now, recoveryUntil, window.Observer.current_position);
    }

    /// <summary>用所属战场的时点与落脚判定是否真正躲过，不到主图寻找同名对手。</summary>
    internal static void FinishExchange(CombatActorRuntime runtime, CombatExchange window, double now,
        double recoveryUntil, Vector2 foot)
    {
        if (window.Closed) return;
        window.Closed = true;
        window.Until = recoveryUntil;
        if (window.Observer.data?.id != window.ObserverId || window.Source.data?.id != window.SourceId) return;
        if ((window.Result & CombatExchangeResult.InPath) != 0 && !window.InPath(foot))
            window.Result |= CombatExchangeResult.LeftPath;
        if (runtime?.Exchange == window)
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
        if (victim != null && attacker is Actor source && lost > 0)
            OfferOpening(source, victim, "Hit", .58f);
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
            CombatControl.Incapacitated(actor) || actor.under_forces)
        {
            runtime.Exchange = null;
            return false;
        }
        if ((window.Result & CombatExchangeResult.InPath) == 0 || actor.isImmovable()) return false;
        if (!window.Closed)
        {
            if (window.Defended) return !window.IndependentAttack || ActorActionControl.IsBusy(actor.id);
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
            return window.InPath(actor.current_position) && TryBestRoute(actor, runtime, default, now, window);
        }
        finally { runtime.ChoosingExchange = false; }
    }

    /// <summary>重新收集当前可用的招式，在真实距离、出手时间和招式权重下择一回手。</summary>
    private static bool TryCounter(Actor actor, CombatActorRuntime runtime, CombatExchange window, double now)
    {
        if (!TryTimelyAction(actor, runtime, window.Source, now, window.Until, out var ability)) return false;
        EndExchange(window);
        PublishExchange(window, CombatExchangeKind.CounterStarted, now, ability, window.Source.GetSimPos());
        return true;
    }

    /// <summary>反击和同伴接力按窗口余量共用收招、选择与支付。</summary>
    private static bool TryTimelyAction(Actor actor, CombatActorRuntime runtime, Actor enemy, double now,
        double until, out string ability)
    {
        ability = null;
        var caster = actor.GetExtend();
        using var candidates = new ListPool<CombatActionCandidate>();
        CombatActionService.Collect(caster, enemy, null, 1f, null, candidates);
        var selected = TimelyAction(candidates, enemy, now, until, actor);
        if (selected == null) return false;
        var use = selected.Profile.HasPurpose(CombatActionPurpose.Offense) ? CombatActionUse.Offense : CombatActionUse.Control;
        Vector3 aim = enemy.GetSimPos();
        var context = new CombatActionExecutionContext(caster, enemy, enemy, use, aim);
        CombatExecutionStatus result = CombatActionService.Execute(selected, context);
        CombatDiagnostics.RecordExecution(result);
        if (result != CombatExecutionStatus.Started) return false;
        ability = selected.Key.EntryId;
        runtime.SpellLastStartedAt[selected.Key] = now;
        runtime.LastProgressAt = now;
        runtime.ActiveActionUse = use;
        runtime.ActionPresentationUntil = now + TacticalCombatSettings.ActionPresentationDuration;
        ApplyActionMovementConstraint(actor, runtime, selected, now, false);
        return true;
    }

    /// <summary>回手和队友接力都必须能在破绽关闭前起效。场内候选由当地的瞄准入口复核。</summary>
    internal static CombatActionCandidate TimelyAction(System.Collections.Generic.IEnumerable<CombatActionCandidate> candidates,
        Actor enemy, double now, double until, Actor mapActor = null)
    {
        CombatActionCandidate selected = null;
        float total = 0f;
        foreach (var candidate in candidates)
        {
            var profile = candidate.Profile;
            if (!candidate.IsReady || profile.BaseWeight <= 0 ||
                !profile.HasPurpose(CombatActionPurpose.Offense | CombatActionPurpose.Control) ||
                candidate.Payload is not ActiveAbilityHandle handle ||
                mapActor != null && !IsWithinImmediateActionRange(mapActor, enemy, enemy, candidate)) continue;
            float delay;
            if (candidate.ContactDelay is { } contact) delay = contact;
            else if (ActiveAbilityService.TryResolveProvider(handle, out var provider) && provider is ICombatCounterTiming timing)
                delay = timing.CounterSeconds(handle, enemy);
            else continue;
            float remaining = (float)(until - now);
            if (!(delay < remaining)) continue;
            float weight = profile.BaseWeight * (1f + (remaining - delay) / remaining) / (1f + profile.ResourceCost);
            total += weight;
            if (Randy.randomFloat(0f, total) <= weight) selected = candidate;
        }
        return selected;
    }
}
