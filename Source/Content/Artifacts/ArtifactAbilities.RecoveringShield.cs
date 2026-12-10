using Cultiway.Utils.Extension;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Components;
using Cultiway.Content.Events;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals;
using UnityEngine;

namespace Cultiway.Content;

public partial class ArtifactAbilities
{
    private static void ClampRecoveringShield(
        ArtifactAbilityExecutionContext _, ArtifactAbilityInstance ability, ref ArtifactAbilityRuntimeEntry runtime)
    {
        runtime.SetNumber(ShieldCurrent, Mathf.Clamp(runtime.GetNumber(ShieldCurrent), 0f, ability.GetNumber(ShieldCapacity)));
    }

    private static void RechargeArtifactShield(
        ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability, ref ArtifactAbilityRuntimeEntry runtime, float elapsed)
    {
        float stored = runtime.GetNumber(ShieldCurrent);
        float capacity = ability.GetNumber(ShieldCapacity);
        float restored = Mathf.Min(capacity, stored + ability.GetNumber(ShieldRegen) * elapsed);
        runtime.SetNumber(ShieldCurrent, restored);
        var asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
        if (asset?.area_body == null || restored <= stored || context.ResolveCarrierActor() is not { } carrier) return;
        var result = new SpellEvent(SpellEventKind.ResourceRestored, SpatialActorPose.Foot(carrier), carrier.id, restored - stored);
        if (stored <= 0f || restored >= capacity)
            ArtifactAreaDrawing.React(context, asset, ability.instance_id, result, ArtifactResultMark.GuardRecovered);
        else ArtifactAreaDrawing.Show(context, asset, result, ArtifactResultMark.GuardRecovered);
    }

    /// <summary>受击只扣当前载体能用的那一部分原护盾，余量仍归原件保存。</summary>
    private static void AbsorbWithRecoveringShield(
        ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability, ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactIncomingDamageEvent hit)
    {
        float stored = runtime.GetNumber(ShieldCurrent);
        float capacity = ability.GetNumber(ShieldCapacity);
        float accessible = Mathf.Min(stored, capacity * context.effect_scale);
        float spent = CombatDamageEffects.AbsorbDamage(ref hit.Damage, ref accessible, hit.Target);
        if (spent <= 0f) return;
        float remaining = Mathf.Max(0f, stored - spent);
        runtime.SetNumber(ShieldCurrent, remaining);
        var asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
        if (asset?.area_body != null)
        {
            Actor carrier = hit.Target.Base;
            Vector3 foot = SpatialActorPose.Foot(carrier);
            float height = SpatialActorPose.Height(carrier);
            Vector2 direction = hit.Attacker == null ? default : ((Vector2)hit.Attacker.GetSimPos() - (Vector2)foot).normalized;
            Vector3 point = hit.ContactPoint ?? foot + (Vector3)direction * (height * .32f) + Vector3.forward * (height * .63f);
            ArtifactAreaDrawing.React(context, asset, ability.instance_id,
                new SpellEvent(SpellEventKind.Blocked, point, carrier.id, spent, direction, guardHeld: hit.Damage <= 0f),
                remaining <= 0f ? ArtifactResultMark.GuardBroken : ArtifactResultMark.Ordinary,
                hit.Attacker?.GetSimPos());
        }
        ArtifactAbilityVisuals.Emit(context, ability, runtime, ArtifactVisualChannels.Guard,
            target: hit.Attacker, intensity: spent / Mathf.Max(1f, capacity),
            resourceDepleted: remaining <= 0f, contactPoint: hit.ContactPoint);
    }

    private static bool HasRecoveringShield(ArtifactAbilityVisualContext context) =>
        context.runtime.GetNumber(ShieldCurrent) > 0f &&
        ArtifactAbilityLifecycle.MeetsState(context.control_state, ArtifactControlState.Ready);

    private static float RecoveringShieldRatio(ArtifactAbilityVisualContext context) =>
        context.runtime.GetNumber(ShieldCurrent) / Mathf.Max(1f, context.ability.GetNumber(ShieldCapacity));

    private static ArtifactLocalVisualCue ShieldImpact(float size) =>
        new(ArtifactLocalVisualKind.ShieldImpact)
        {
            anchor = ArtifactVisualAnchorKind.Controller,
            scale = size,
            loop = false,
        };
}
