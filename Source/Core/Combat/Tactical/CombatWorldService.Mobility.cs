using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Core.Combat.Tactical;

/// <summary>使用正式能力时的点选、预计落脚、脱离危险的时间和收势时间。</summary>
internal readonly struct CombatStep(Vector2 aim, Vector2 landing, float travel, float recovery, float cost,
    bool strikes, float lift)
{
    /// <summary>退步瞄准前方，实际落点在身后。</summary>
    internal readonly Vector2 Aim = aim, Landing = landing;
    /// <summary>从起手到到达、额外收势、消耗和实际抬升。</summary>
    internal readonly float Travel = travel, Recovery = recovery, Cost = cost, Lift = lift;
    /// <summary>这次移动本身具备攻击作用。</summary>
    internal readonly bool Strikes = strikes;
}

public static partial class CombatWorldService
{
    /// <summary>各世界在主线程按附近实际地面判断敌我影响。负值代表有利位置。</summary>
    internal static System.Func<Actor, Vector2, float> FieldRisk;
    /// <summary>从当前脚点申请一次短途飞行，由原有飞行系统收回。</summary>
    internal static System.Func<Actor, Vector2, bool> TryFlyTo;
    /// <summary>战斗飞行只接管脚点和高度，允许兼容的普通法术出手。</summary>
    internal static System.Predicate<Actor> FlyingStep;

    /// <summary>寄身或已学能力变化时替换路线缓存，实际支付和地形每次复查。</summary>
    private static bool ReadRoutes(Actor actor, CombatActorRuntime runtime)
    {
        var context = SkillCasterContextService.Resolve(actor.GetExtend());
        if (!context.IsValid) return false;
        var owner = context.Owner;
        if (runtime.RouteOwner != owner || runtime.RouteRevision != owner.LearnedSkillRevision)
        {
            runtime.RouteOwner = owner;
            runtime.RouteRevision = owner.LearnedSkillRevision;
            runtime.Routes?.Clear();
            foreach (var skill in owner.GetLearnedSkillsInOrder())
            {
                if (skill.IsNull || !skill.TryGetComponent(out SpecializedActiveAbility entry)) continue;
                var handle = new ActiveAbilityHandle(entry.ProviderId, skill, entry.EntryId);
                if (ActiveAbilityService.TryResolveProvider(handle, out var provider) &&
                    provider is ICombatStepRoute route && route.HasStepRoute(handle))
                    (runtime.Routes ??= new()).Add((handle, route));
            }
        }
        return runtime.Routes is { Count: > 0 };
    }

    /// <summary>比较普通走位、预计到达时间、落区和上次步法。只有胜出的路线才发出一次真实指令。</summary>
    private static bool TryMoveWithLearnedStep(Actor actor, CombatActorRuntime runtime, CombatPlan plan, double now)
    {
        if (runtime.Exchange is { Closed: false } || now < runtime.NextFootworkAt || now < runtime.MovementPausedUntil ||
            CombatControl.BlocksMovement(actor) || ActorActionControl.IsBusy(actor.id) || actor.isFlying() || FlyingStep?.Invoke(actor) == true) return false;
        // 抵达后先给已学短招一次真正的出手机会，避免沿上一拍路线再次掠过目标。
        if (plan.ClosingForStrike && plan.PrimaryEnemy.Object is Actor opponent && !opponent.isRekt() &&
            Vector2.Distance(actor.current_position, opponent.current_position) <= plan.PositioningProfile.Value.MaxRange &&
            (FieldRisk?.Invoke(actor, actor.current_position) ?? 0f) <= 0f) return false;
        Vector2 goal = plan.Position.Position;
        float distance = Vector2.Distance(goal, actor.current_position);
        if (distance < 1.3f) return false;
        runtime.NextFootworkAt = now + .22d;
        if (distance >= 5.2f && now >= runtime.NextFlightAt && TryFlyTo?.Invoke(actor, goal) == true)
        {
            runtime.NextFlightAt = now + 3.5d;
            runtime.NextFootworkAt = now + .85d;
            runtime.LastProgressAt = now;
            runtime.NextPlanAt = now + .08d;
            CombatMovementService.Invalidate(runtime, clearBearing: false);
            return true;
        }
        return TryBestRoute(actor, runtime, goal, now, null);
    }

    /// <summary>换位和闪避用同一份路线。闪避从来袭方向的两侧和撤退方向取样。</summary>
    private static bool TryBestRoute(Actor actor, CombatActorRuntime runtime, Vector2 goal, double now, CombatExchange window)
    {
        if (!ReadRoutes(actor, runtime) || FlyingStep?.Invoke(actor) == true || CombatControl.BlocksMovement(actor) || now < runtime.NextEvadeAt) return false;
        Vector2 foot = actor.current_position;
        var caster = actor.GetExtend();
        Vector2 forward = window?.Direction.normalized ?? (goal - foot).normalized;
        Vector2 side = new(-forward.y, forward.x);
        if (side == Vector2.zero) side = Vector2.up;
        float currentRisk = FieldRisk?.Invoke(actor, foot) ?? 0f;
        float best = window == null ? .35f : float.NegativeInfinity;
        ActiveAbilityHandle selected = default;
        CombatStep chosen = default;
        foreach (var (handle, route) in runtime.Routes)
        {
            if (handle.Source.IsNull || !IsActionReady(actor, new CombatActionKey(handle.ProviderId, handle.Source.Pid, handle.EntryId))) continue;
            for (int attempt = 0; attempt < (window == null ? 1 : 3); attempt++)
            {
                Vector2 destination = window == null ? goal : foot + (attempt == 0 ? side : attempt == 1 ? -side : -forward) * 4f;
                if (!route.TryPlanStep(actor, handle, destination, window, now, out var step)) continue;
                float gain = Vector2.Distance(destination, foot) - Vector2.Distance(destination, step.Landing);
                float risk = FieldRisk?.Invoke(actor, step.Landing) ?? 0f;
                float score = gain + currentRisk - risk - step.Travel * 1.1f - step.Recovery - step.Cost * .035f;
                if (window == null && runtime.Plan is { ClosingForStrike: true, PositioningProfile: { } close } &&
                    actor.attack_target is Actor opponent && opponent.isAlive())
                {
                    float gap = Vector2.Distance(step.Landing, opponent.current_position);
                    if (gap <= close.MaxRange) score += 3f;
                    else score -= Mathf.Min(3f, gap - close.MaxRange);
                }
                if (window != null) score -= 3f * step.Travel;
                else if (step.Strikes && (actor.attack_target is not Actor foe ||
                    (foe.current_position - step.Landing).sqrMagnitude > 1.8f)) score -= 1.5f;
                if (handle.EntryId == runtime.LastRoute) score -= .95f;
                if (step.Strikes && actor.attack_target is Actor enemy && enemy.isAlive() &&
                    (enemy.current_position - step.Landing).sqrMagnitude < 1.8f) score += 3f;
                if (step.Lift > .28f && currentRisk > 0f) score += 1.6f;
                if (score <= best) continue;
                best = score;
                selected = handle;
                chosen = step;
            }
        }
        if (selected.EntryId == null || selected.Source.IsNull || !ActiveAbilityService.TryUse(caster, selected,
            new ActiveAbilityTarget(null, chosen.Aim, attackKingdom: actor.kingdom), ActiveAbilityUseOrigin.Autonomous)) return false;
        runtime.LastRoute = selected.EntryId;
        runtime.NextEvadeAt = now + .55d;
        runtime.NextFootworkAt = now + chosen.Travel + chosen.Recovery + .6d;
        runtime.LastProgressAt = now;
        runtime.NextPlanAt = now + Mathf.Min(.48f, chosen.Travel);
        CombatMovementService.Invalidate(runtime, clearBearing: false);
        if (window != null)
        {
            window.Defended = true;
            PublishExchange(window, CombatExchangeKind.StepStarted, now, selected.EntryId, chosen.Landing);
        }
        return true;
    }
}
