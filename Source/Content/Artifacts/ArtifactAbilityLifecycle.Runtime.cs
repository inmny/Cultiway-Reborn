using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>
/// 通用能力生命周期的运行状态推进部分。
/// </summary>
public static partial class ArtifactAbilityLifecycle
{
    /// <summary>由能力自己的规则提前结束当前活动，并执行统一清理和收尾视觉。</summary>
    public static bool InterruptActivity(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactAbilityEndReason reason = ArtifactAbilityEndReason.Completed)
    {
        if (runtime.activity_kind == ArtifactAbilityActivityKind.None) return false;
        ArtifactAbilityAsset asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
        EndActivity(asset, context, ability, ref runtime, reason, true);
        return true;
    }

    /// <summary>支持随身投送的能力在人物所在层计算冷却。</summary>
    internal static double CooldownClock(ArtifactAbilityAsset asset, ArtifactAbilityExecutionContext context) =>
        asset.active_use?.Spatial != true ? Now : ModClass.I.SubWorldManager?.TimeOf(context.ResolveCarrierActor()) ?? Now;

    /// <summary>各场地在本地时钟跨过维持点后使用同一资源入口。</summary>
    internal static bool PayMaintenance(ArtifactAbilityLifecycleProfile profile, ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability)
    {
        float cost = ResolveCost(profile.ResolveMaintenanceCost, profile, context, ability);
        if (!TryBeginResource(profile, context, cost, out var payment)) return false;
        using (payment) payment?.Commit();
        return true;
    }

    private static bool CanTrigger(
        ArtifactAbilityAsset asset,
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ArtifactAbilityRuntimeEntry runtime,
        bool rejectActive)
    {
        ArtifactAbilityLifecycleProfile profile = asset.lifecycle;
        if (rejectActive && runtime.activity_kind != ArtifactAbilityActivityKind.None) return false;
        if (runtime.cooldown_until > CooldownClock(asset, context)) return false;

        int maxCharges = ResolveMaxCharges(profile, context, ability);
        int charges = runtime.lifecycle_initialized ? runtime.charges : maxCharges;
        if (maxCharges > 0 && charges <= 0) return false;

        float cost = ResolveCost(profile.ResolveActivationCost, profile, context, ability);
        return CanPayResource(profile, context, cost);
    }

    private static void CommitTrigger(
        ArtifactAbilityAsset asset,
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        bool beginActivity)
    {
        ArtifactAbilityLifecycleProfile profile = asset.lifecycle;
        double now = Now;
        int maxCharges = ResolveMaxCharges(profile, context, ability);
        if (maxCharges > 0)
        {
            runtime.charges--;
            if (runtime.next_charge_at <= 0d)
            {
                runtime.next_charge_at = now + ResolveRecharge(profile, context, ability);
            }
        }

        float cooldown = Mathf.Max(0f, profile.ResolveCooldown?.Invoke(context, ability) ?? 0f);
        if (context.control_state == ArtifactControlState.Overloaded)
        {
            cooldown *= Mathf.Max(0f, profile.overload_cooldown_multiplier);
        }

        runtime.cooldown_until = CooldownClock(asset, context) + cooldown;
        runtime.last_triggered_at = now;

        if (beginActivity)
        {
            float duration = Mathf.Max(0f, profile.ResolveDuration?.Invoke(context, ability) ?? 0f);
            if (duration > 0f && runtime.activity_kind == ArtifactAbilityActivityKind.None)
            {
                runtime.activity_kind = ArtifactAbilityActivityKind.Timed;
            }

            if (runtime.activity_kind != ArtifactAbilityActivityKind.None)
            {
                runtime.activity_started_at = now;
                runtime.activity_until = duration > 0f ? now + duration : 0d;
                if (runtime.activity_kind == ArtifactAbilityActivityKind.Deployment &&
                    context.artifact.TryGetComponent(out ArtifactDeployment deployment) &&
                    deployment.ability_instance_id == ability.instance_id)
                {
                    deployment.expires_at = runtime.activity_until;
                    context.artifact.GetComponent<ArtifactDeployment>() = deployment;
                }
            }
        }

        MarkStatsDirty(context.controller);
    }

    private static void Attach(
        Entity controller,
        Entity artifact,
        ArtifactControlState state,
        ArtifactAbilitySet abilitySet,
        ref ArtifactAbilityRuntime runtime)
    {
        runtime.controller = controller;
        runtime.control_state = state;
        runtime.attached = true;
        ArtifactAbilityExecutionContext context = new(controller, artifact, state);
        for (int i = 0; i < abilitySet.abilities.Length; i++)
        {
            ArtifactAbilityInstance ability = abilitySet.abilities[i];
            ArtifactAbilityAsset asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
            EnsureInitialized(asset, context, ability, ref runtime.abilities[i]);
            asset.lifecycle.OnAttached?.Invoke(context, ability, ref runtime.abilities[i]);
        }

        MarkStatsDirty(controller);
    }

    private static void Detach(
        Entity artifact,
        ArtifactAbilitySet abilitySet,
        ref ArtifactAbilityRuntime runtime,
        ArtifactAbilityEndReason reason)
    {
        Entity controller = runtime.controller;
        for (int i = 0; i < abilitySet.abilities.Length; i++)
        {
            ArtifactAbilityInstance ability = abilitySet.abilities[i];
            ArtifactAbilityAsset asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
            ArtifactAbilityExecutionContext context = ArtifactAbilityLifecycle.CreateActivityContext(
                controller,
                artifact,
                runtime.control_state,
                in runtime.abilities[i]);
            if (runtime.abilities[i].activity_kind != ArtifactAbilityActivityKind.None)
            {
                EndActivity(asset, context, ability, ref runtime.abilities[i], reason, true);
            }

            runtime.abilities[i].scene_activity?.Dispose();
            asset.lifecycle.OnDetached?.Invoke(context, ability, ref runtime.abilities[i]);
        }

        runtime.controller = default;
        runtime.control_state = ArtifactControlState.Cold;
        runtime.attached = false;
        MarkStatsDirty(controller);
    }

    private static void ChangeControlState(
        Entity controller,
        Entity artifact,
        ArtifactControlState state,
        ArtifactAbilitySet abilitySet,
        ref ArtifactAbilityRuntime runtime)
    {
        ArtifactControlState previousState = runtime.control_state;
        runtime.control_state = state;
        for (int i = 0; i < abilitySet.abilities.Length; i++)
        {
            ArtifactAbilityInstance ability = abilitySet.abilities[i];
            ArtifactAbilityAsset asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
            ArtifactAbilityExecutionContext context = ArtifactAbilityLifecycle.CreateActivityContext(
                controller,
                artifact,
                state,
                in runtime.abilities[i]);
            ArtifactAbilityLifecycleProfile profile = asset.lifecycle;
            profile.OnControlStateChanged?.Invoke(context, ability, ref runtime.abilities[i], previousState);
            if (profile.interrupt_activity_on_state_loss &&
                runtime.abilities[i].activity_kind != ArtifactAbilityActivityKind.None &&
                !MeetsState(state, profile.sustain_minimum_state))
            {
                EndActivity(
                    asset,
                    context,
                    ability,
                    ref runtime.abilities[i],
                    ArtifactAbilityEndReason.ControlStateLost,
                    true);
            }
        }

        MarkStatsDirty(controller);
    }

    private static void Advance(
        ArtifactAbilityAsset asset,
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        double now)
    {
        ArtifactAbilityLifecycleProfile profile = asset.lifecycle;
        EnsureInitialized(asset, context, ability, ref runtime);
        AdvanceCharges(profile, context, ability, ref runtime, now);

        if (runtime.activity_kind != ArtifactAbilityActivityKind.None)
        {
            if (profile.interrupt_activity_on_state_loss &&
                !MeetsState(context.control_state, profile.sustain_minimum_state))
            {
                EndActivity(
                    asset,
                    context,
                    ability,
                    ref runtime,
                    ArtifactAbilityEndReason.ControlStateLost,
                    true);
                return;
            }

            if (runtime.activity_until > 0d && now >= runtime.activity_until)
            {
                EndActivity(
                    asset,
                    context,
                    ability,
                    ref runtime,
                    ArtifactAbilityEndReason.DurationElapsed,
                    true);
                return;
            }

            if (runtime.activity_kind == ArtifactAbilityActivityKind.SkillExecution &&
                (!runtime.active_execution.IsAvailable() ||
                 !runtime.active_execution.HasComponent<SkillExecution>() ||
                 runtime.active_execution.GetComponent<SkillExecution>().end_requested))
            {
                var reason = !runtime.active_execution.IsNull &&
                    runtime.active_execution.TryGetComponent(out ArtifactSwordArrayExecutionState array) && array.recalled
                    ? ArtifactAbilityEndReason.Recalled : ArtifactAbilityEndReason.Completed;
                EndActivity(asset, context, ability, ref runtime, reason, false);
                return;
            }

            if (runtime.activity_kind == ArtifactAbilityActivityKind.Deployment &&
                (!context.artifact.TryGetComponent(out ArtifactDeployment deployment) ||
                 deployment.ability_instance_id != ability.instance_id))
            {
                EndActivity(asset, context, ability, ref runtime, ArtifactAbilityEndReason.Completed, false);
                return;
            }
        }

        if (profile.tick_interval <= 0f ||
            profile.OnTick == null && profile.ResolveMaintenanceCost == null ||
            !MeetsState(context.control_state, profile.tick_minimum_state) ||
            profile.tick_requires_activity && runtime.activity_kind == ArtifactAbilityActivityKind.None ||
            now < runtime.next_tick_at) return;

        // 角色尚在准备另一笔启动支付时，维持留到下一次真实周期，不把支付占用当作枯竭。
        if (!context.controller.IsNull &&
            SkillCastPayment.IsPending(context.controller.GetComponent<ActorBinder>().AE)) return;
        runtime.next_tick_at = now + profile.tick_interval;
        if (profile.CanTick?.Invoke(context, ability, runtime) == false) return;

        if (!PayMaintenance(profile, context, ability))
        {
            if (runtime.activity_kind != ArtifactAbilityActivityKind.None)
            {
                EndActivity(
                    asset,
                    context,
                    ability,
                    ref runtime,
                    ArtifactAbilityEndReason.ResourceDepleted,
                    true);
            }

            return;
        }

        if (profile.OnTick != null)
        {
            SkillCasterContext carrierContext = ArtifactAbilityLifecycle.ResolveSkillContext(context);
            using SkillCasterContextService.Scope scope = SkillCasterContextService.Enter(in carrierContext);
            profile.OnTick(new ArtifactAbilityExecutionContext(context, runtime.spell_follow), ability,
                ref runtime, profile.tick_interval);
            ArtifactAbilityVisuals.Emit(
                context,
                ability,
                runtime,
                ArtifactVisualChannels.Tick,
                runtime.has_activity_position ? runtime.activity_position : null,
                runtime.has_activity_direction ? runtime.activity_direction : default);
        }
    }

    private static void AdvanceCharges(
        ArtifactAbilityLifecycleProfile profile,
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        double now)
    {
        int maxCharges = ResolveMaxCharges(profile, context, ability);
        if (maxCharges <= 0)
        {
            runtime.next_charge_at = 0d;
            return;
        }

        if (runtime.charges >= maxCharges)
        {
            runtime.charges = maxCharges;
            runtime.next_charge_at = 0d;
            return;
        }

        float recharge = ResolveRecharge(profile, context, ability);
        if (recharge <= 0f)
        {
            runtime.charges = maxCharges;
            runtime.next_charge_at = 0d;
            return;
        }

        if (runtime.next_charge_at <= 0d)
        {
            runtime.next_charge_at = now + recharge;
            return;
        }

        while (runtime.charges < maxCharges && now >= runtime.next_charge_at)
        {
            runtime.charges++;
            runtime.next_charge_at += recharge;
        }

        if (runtime.charges >= maxCharges) runtime.next_charge_at = 0d;
    }

    private static void EndActivity(
        ArtifactAbilityAsset asset,
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactAbilityEndReason reason,
        bool requestExecutionEnd)
    {
        ArtifactAbilityActivityKind kind = runtime.activity_kind;
        Vector3? endPosition = runtime.has_activity_position ? runtime.activity_position : null;
        Vector3 endDirection = runtime.has_activity_direction ? runtime.activity_direction : default;
        if (kind == ArtifactAbilityActivityKind.SkillExecution && requestExecutionEnd &&
            runtime.active_execution.IsAvailable() && runtime.active_execution.HasComponent<SkillExecution>())
        {
            SkillExecutionLifecycle.RequestEnd(runtime.active_execution);
        }
        else if (kind == ArtifactAbilityActivityKind.Deployment &&
                 context.artifact.TryGetComponent(out ArtifactDeployment deployment) &&
                 deployment.ability_instance_id == ability.instance_id)
        {
            endPosition = deployment.origin;
            PendingDeploymentReleases.Add(new PendingDeploymentRelease(
                context.artifact,
                ability.instance_id));
        }

        if (reason is ArtifactAbilityEndReason.Completed or ArtifactAbilityEndReason.DurationElapsed)
            runtime.spell_follow?.Finish();
        else
            runtime.spell_follow?.Cancel();
        runtime.spell_follow = null;
        runtime.activity_kind = ArtifactAbilityActivityKind.None;
        runtime.active_execution = default;
        runtime.activity_started_at = 0d;
        runtime.activity_until = 0d;
        runtime.activity_position = default;
        runtime.activity_direction = default;
        runtime.has_activity_position = false;
        runtime.has_activity_direction = false;
        ArtifactAreaDrawing.End(context.artifact, ability.instance_id);
        asset.lifecycle.OnActivityEnded?.Invoke(context, ability, ref runtime, reason);
        runtime.activity_carrier_actor_id = 0L;
        runtime.activity_effect_scale = 0f;
        ArtifactAbilityVisuals.Emit(
            context,
            ability,
            runtime,
            ArtifactVisualChannels.End,
            position: endPosition,
            direction: endDirection,
            endReason: reason);
        MarkStatsDirty(context.controller);
    }

    private static bool TryResolveController(
        Entity artifact,
        out Entity controller,
        out ArtifactControlState state)
    {
        foreach (Entity owner in artifact.GetIncomingLinks<EquippedArtifactRelation>().Entities)
        {
            Actor actor = owner.GetComponent<ActorBinder>().Actor;
            if (actor == null || !actor.isAlive()) continue;
            controller = owner;
            state = owner.GetRelation<EquippedArtifactRelation, Entity>(artifact).state;
            return true;
        }

        controller = default;
        state = ArtifactControlState.Cold;
        return false;
    }

    private static int ResolveMaxCharges(
        ArtifactAbilityLifecycleProfile profile,
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability)
    {
        return Mathf.Max(0, profile.ResolveMaxCharges?.Invoke(context, ability) ?? 0);
    }

    private static float ResolveRecharge(
        ArtifactAbilityLifecycleProfile profile,
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability)
    {
        return Mathf.Max(
            0f,
            profile.ResolveRecharge?.Invoke(context, ability) ??
            profile.ResolveCooldown?.Invoke(context, ability) ??
            0f);
    }

    private static float ResolveCost(
        ArtifactAbilityValueResolver resolver,
        ArtifactAbilityLifecycleProfile profile,
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability)
    {
        float cost = Mathf.Max(0f, resolver?.Invoke(context, ability) ?? 0f);
        if (context.control_state == ArtifactControlState.Overloaded)
        {
            cost *= Mathf.Max(0f, profile.overload_resource_multiplier);
        }

        return cost;
    }

    private static void MarkStatsDirty(Entity controller)
    {
        if (!controller.IsAvailable() || !controller.HasComponent<ActorBinder>()) return;
        Actor actor = controller.GetComponent<ActorBinder>().Actor;
        if (actor != null) actor.GetExtend().MarkCultiwayStatsDirty();
    }

    private static double Now => World.world.getCurWorldTime();
}
