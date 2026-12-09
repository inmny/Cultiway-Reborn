using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Events;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using NeoModLoader.General;
using UnityEngine;
using System;
using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Cultiway.Core.Skills.Visuals;
using System.Linq;

namespace Cultiway.Content;

public partial class ArtifactAbilities
{
    private const string ReleaseInterval = "release_interval";
    private const string ReleaseWindow = "release_window";
    /// <summary>范围主动能力；以钟声伤害并眩晕周围敌人，同时将其震退。</summary>
    public static ArtifactAbilityAsset SoulShakingChime { get; private set; }

    /// <summary>范围净化主动；清除友军负面状态，并驱散敌人的正面状态。</summary>
    public static ArtifactAbilityAsset PurifyingChime { get; private set; }

    /// <summary>限时护罩主动；展开金钟护盾池，在持续期间吸收持有者受到的伤害。</summary>
    public static ArtifactAbilityAsset GoldenBellBarrier { get; private set; }

    private static void ConfigureSoulShakingChime()
    {
        SoulShakingChime.name_key = "Cultiway.ArtifactAbility.SoulShakingChime";
        SoulShakingChime.SetSemantics(
            ArtifactSemantics.Theme.Sound,
            ArtifactSemantics.Theme.Soul,
            ArtifactSemantics.Element.Neg,
            ArtifactSemantics.Effect.Impact,
            ArtifactSemantics.Effect.Control);
        SoulShakingChime.exclusivity = ArtifactAbilityExclusivity.SoundBurst;
        SoulShakingChime.manifestation_cost = 1.2f;
        SoulShakingChime.AddSynergies(
            ArtifactSemantics.Theme.Sound,
            ArtifactSemantics.Effect.Impact,
            ArtifactSemantics.Theme.Soul);
        SoulShakingChime.AddConflicts(ArtifactSemanticRules.SilenceAura);
        SoulShakingChime.minimum_score = 1f;
        SoulShakingChime.use_profile = new ArtifactUseProfile { offensive = 0.85f, defensive = 0.2f };
        SoulShakingChime.control_complexity = 0.38f;
        SoulShakingChime.thread_cost = 1;
        SoulShakingChime.parameter_schema = ChimeParameters(
        [
            NumberSpec(EffectRadius), NumberSpec(DamageMultiplier), NumberSpec(ForceStrength),
            NumberSpec(StatusDuration), NumberSpec(EffectDuration), NumberSpec(Cooldown),
            NumberSpec(ActivationCost),
        ]);
        SoulShakingChime.ScoreRecipe = context =>
            context.GetTrait(ArtifactMaterialTraits.Sound) *
            (0.55f + context.GetTrait(ArtifactMaterialTraits.Soul) * 0.35f +
             context.GetTrait(ArtifactMaterialTraits.Impact) * 0.4f +
             context.GetTrait(ArtifactMaterialTraits.Resonance) * 0.2f);
        SoulShakingChime.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(EffectRadius, 3.6f * context.scales.Range),
            ArtifactAbilityValue.Number(DamageMultiplier, 0.7f * context.scales.Potency),
            ArtifactAbilityValue.Number(ForceStrength, 0.75f * context.scales.Potency),
            ArtifactAbilityValue.Number(StatusDuration, 0.7f * context.scales.Duration),
            ArtifactAbilityValue.Number(EffectDuration, 0.65f),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 9f, 2.8f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 3.5f)),
            .. ChimeReleaseParameters(context),
        ];
        SoulShakingChime.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.SoulShakingChime.Description"),
            ability.GetNumber(EffectRadius), ability.GetNumber(DamageMultiplier),
            ability.GetNumber(StatusDuration), ability.GetNumber(Cooldown),
            ChimeCadence(ability).Count, ChimeCadence(ability).Interval);
        SoulShakingChime.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => ArtifactAreaSector.Lifetime(ability.GetNumber(EffectRadius),
                ArtifactSectorMaterial.ChimePressure, ability.GetNumber(EffectDuration)) + ChimeCadence(ability).Last,
            OnActivityEnded = EndChime,
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            Resource = SkillCastResources.Wakan,
        });
        SoulShakingChime.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.Self,
            activation_mode = ActiveAbilityActivationMode.Instant,
            ai_weight = 7,
            ResolveEffectRadius = (_, ability) => ability.GetNumber(EffectRadius),
            CanUse = CanRingChime,
            TryUse = RingSoulShakingChime,
        });
    }

    private static bool RingSoulShakingChime(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin)
    {
        var contact = new ArtifactAreaContact(ability.GetNumber(StatusDuration) * context.effect_scale,
            ability.GetNumber(ForceStrength) * context.effect_scale);
        return RingChime(context, ability, ref runtime, target, origin, SoulShakingChime, contact,
            ArtifactSectorMaterial.ChimePressure, SoulComposition,
            SkillContext.DefaultStrength * ability.GetNumber(DamageMultiplier));
    }

    private static void ConfigurePurifyingChime()
    {
        PurifyingChime.name_key = "Cultiway.ArtifactAbility.PurifyingChime";
        PurifyingChime.SetSemantics(
            ArtifactSemantics.Theme.Sound,
            ArtifactSemantics.Effect.Purification,
            ArtifactSemantics.Effect.Dispel);
        PurifyingChime.exclusivity = ArtifactAbilityExclusivity.PurificationBurst;
        PurifyingChime.manifestation_cost = 1.05f;
        PurifyingChime.AddSynergies(
            ArtifactSemantics.Role.Support,
            ArtifactSemantics.Theme.Sound,
            ArtifactSemantics.Effect.Ward);
        PurifyingChime.AddConflicts(ArtifactSemanticRules.CurseField);
        PurifyingChime.minimum_score = 1f;
        PurifyingChime.use_profile = new ArtifactUseProfile { defensive = 0.55f, support = 1f };
        PurifyingChime.control_complexity = 0.3f;
        PurifyingChime.parameter_schema = ChimeParameters(
        [
            NumberSpec(EffectRadius), IntegerSpec(EffectCount), NumberSpec(EffectDuration),
            NumberSpec(Cooldown), NumberSpec(ActivationCost),
        ]);
        PurifyingChime.ScoreRecipe = context =>
            context.GetTrait(ArtifactMaterialTraits.Purification) *
            (0.55f + context.GetTrait(ArtifactMaterialTraits.Sound) * 0.4f +
             context.GetTrait(ArtifactMaterialTraits.Ward) * 0.28f +
             context.GetTrait(ArtifactMaterialTraits.Pos) * 0.15f);
        PurifyingChime.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(EffectRadius, 4f * context.scales.Range),
            ArtifactAbilityValue.Integer(EffectCount, Mathf.Clamp(Mathf.FloorToInt(context.scales.Precision), 1, 6)),
            ArtifactAbilityValue.Number(EffectDuration, 0.7f),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 12f, 3.5f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 3f)),
            .. ChimeReleaseParameters(context),
        ];
        PurifyingChime.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.PurifyingChime.Description"),
            ability.GetNumber(EffectRadius), ability.GetInteger(EffectCount), ability.GetNumber(Cooldown),
            ChimeCadence(ability).Count, ChimeCadence(ability).Interval);
        PurifyingChime.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => ArtifactAreaSector.Lifetime(ability.GetNumber(EffectRadius),
                ArtifactSectorMaterial.ChimeCleanse, ability.GetNumber(EffectDuration)) + ChimeCadence(ability).Last,
            OnActivityEnded = EndChime,
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            Resource = SkillCastResources.Wakan,
        });
        PurifyingChime.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat | ActiveAbilityChannel.World,
            target_mode = ActiveAbilityTargetMode.Self,
            activation_mode = ActiveAbilityActivationMode.Instant,
            ai_weight = 5,
            ResolveEffectRadius = (_, ability) => ability.GetNumber(EffectRadius),
            CanUse = CanRingChime,
            TryUse = RingPurifyingChime,
        });
    }

    private static bool RingPurifyingChime(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin)
    {
        var contact = new ArtifactAreaContact(ability.GetInteger(EffectCount));
        return RingChime(context, ability, ref runtime, target, origin, PurifyingChime, contact,
            ArtifactSectorMaterial.ChimeCleanse, ElementComposition.Static.empty);
    }

    /// <summary>同一口钟在一轮发波期间留在这次圆心。</summary>
    private static bool CanRingChime(ArtifactAbilityExecutionContext context, ArtifactAbilityInstance _,
        ArtifactAbilityRuntimeEntry __, in ActiveAbilityTarget ___)
    {
        if (!context.artifact.TryGetComponent(out ArtifactAbilityRuntime runtime) ||
            !context.artifact.TryGetComponent(out ArtifactAbilitySet set)) return true;
        double now = World.world.getCurWorldTime();
        for (int index = 0; index < set.abilities.Length; index++)
        {
            string id = set.abilities[index].ability_id;
            if ((id == SoulShakingChime.id || id == PurifyingChime.id) &&
                runtime.abilities[index].activity_kind != ArtifactAbilityActivityKind.None &&
                runtime.abilities[index].activity_until > now) return false;
        }
        return true;
    }

    /// <summary>两种钟声从同一个原器口释放，沿各自的波前结算。</summary>
    private static bool RingChime(ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin,
        ArtifactAbilityAsset asset, ArtifactAreaContact contact, ArtifactSectorMaterial material,
        ElementComposition element, float damage = 0f)
    {
        Vector2 centre = ControllerPosition(context);
        float radius = ability.GetNumber(EffectRadius);
        var waves = ArtifactAreaSector.PrepareCircle(context.artifact, asset.id, Controller(context).id, centre,
            radius, material, target.WorldScope, "mouth", "focus", ChimeCadence(ability));
        if (!ArtifactAreaConstruction.Start(context, asset, target, origin, centre, radius,
                ability.GetNumber(EffectDuration), contact.WithWaves(waves), material.Surface, element, damage,
                strike: ArtifactAreaSector.Strike)) return false;
        ArtifactAbilityLifecycle.BeginTimedActivity(ref runtime, centre, waves.Fronts[0].Direction);
        return true;
    }

    /// <summary>已炼制的存档法钟可以没有发波参数，新的组合将它们与原能力一起封存。</summary>
    private static ArtifactAbilityValueSpec[] ChimeParameters(ArtifactAbilityValueSpec[] basis) =>
        [.. basis, new() { key = ReleaseInterval, kind = ArtifactAbilityValueKind.Number },
            new() { key = ReleaseWindow, kind = ArtifactAbilityValueKind.Number }];

    /// <summary>共鸣材料缩短间隔，持续与稳定相关的材料延长发波窗口。</summary>
    private static ArtifactAbilityValue[] ChimeReleaseParameters(ArtifactAbilityComposeContext context)
    {
        float resonance = Mathf.Sqrt(Mathf.Max(0f, context.GetTrait(ArtifactMaterialTraits.Resonance)));
        float interval = .40f / (1f + .25f * resonance);
        float window = .72f + .19f * (context.scales.Duration - 1f);
        return [ArtifactAbilityValue.Number(ReleaseInterval, Mathf.Clamp(interval, .26f, .40f)),
            ArtifactAbilityValue.Number(ReleaseWindow, Mathf.Clamp(window, .60f, 1.5f))];
    }

    /// <summary>旧钟以基础节拍运行，波数由窗口和间隔实时计算。</summary>
    private static ArtifactWaveCadence ChimeCadence(ArtifactAbilityInstance ability)
    {
        float interval = ability.parameters.FirstOrDefault(value => value.key == ReleaseInterval).number;
        float window = ability.parameters.FirstOrDefault(value => value.key == ReleaseWindow).number;
        return new ArtifactWaveCadence(interval > 0f ? Mathf.Clamp(interval, .26f, .40f) : .34f,
            window > 0f ? Mathf.Clamp(window, .60f, 1.5f) : .72f);
    }

    /// <summary>提前撤回时停止尚未发出的波，自然收束沿各波的剩余寿命结束。</summary>
    private static void EndChime(ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry _, ArtifactAbilityEndReason reason)
    {
        if (reason is ArtifactAbilityEndReason.Completed or ArtifactAbilityEndReason.DurationElapsed) return;
        if (!context.controller.IsNull && context.controller.TryGetComponent(out ActorBinder binder))
            ConstructedAbilityService.CancelFromItem(binder.ID, context.artifact.Id, ability.ability_id);
    }

    private static void ConfigureGoldenBellBarrier()
    {
        GoldenBellBarrier.name_key = "Cultiway.ArtifactAbility.GoldenBellBarrier";
        GoldenBellBarrier.SetSemantics(
            ArtifactSemantics.Effect.Shield,
            ArtifactSemantics.Theme.Sound,
            ArtifactSemantics.Effect.Ward);
        GoldenBellBarrier.exclusivity = ArtifactAbilityExclusivity.ActiveBarrier;
        GoldenBellBarrier.manifestation_cost = 1.2f;
        GoldenBellBarrier.AddSynergies(
            ArtifactSemantics.Role.Defensive,
            ArtifactSemantics.Effect.Ward,
            ArtifactSemantics.Form.Sustain);
        GoldenBellBarrier.AddConflicts(ArtifactSemanticRules.DamageConversion);
        GoldenBellBarrier.minimum_score = 1f;
        GoldenBellBarrier.use_profile = new ArtifactUseProfile { defensive = 1f, support = 0.25f };
        GoldenBellBarrier.control_complexity = 0.4f;
        GoldenBellBarrier.thread_cost = 1;
        GoldenBellBarrier.parameter_schema =
        [
            NumberSpec(ShieldCapacity), NumberSpec(EffectDuration), NumberSpec(Cooldown),
            NumberSpec(ActivationCost),
        ];
        GoldenBellBarrier.state_schema =
        [
            new ArtifactAbilityValueSpec
            {
                key = ShieldCurrent,
                kind = ArtifactAbilityValueKind.Number,
                required = true,
            },
        ];
        GoldenBellBarrier.ScoreRecipe = context =>
            (context.GetTrait(ArtifactMaterialTraits.Ward) +
             context.GetTrait(ArtifactMaterialTraits.Sound) * 0.45f) *
            (0.55f + context.GetTrait(ArtifactMaterialTraits.Sustain) * 0.35f +
             context.GetTrait(ArtifactMaterialTraits.Hardness) * 0.22f);
        GoldenBellBarrier.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(ShieldCapacity, 34f * context.scales.Capacity * context.scales.Potency),
            ArtifactAbilityValue.Number(EffectDuration, 5f * context.scales.Duration),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 14f, 4f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 4f)),
        ];
        GoldenBellBarrier.ComposeInitialState = _ => [ArtifactAbilityValue.Number(ShieldCurrent, 0f)];
        GoldenBellBarrier.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.GoldenBellBarrier.Description"),
            ability.GetNumber(ShieldCapacity), ability.GetNumber(EffectDuration), ability.GetNumber(Cooldown));
        GoldenBellBarrier.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            event_minimum_state = ArtifactControlState.Operating,
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => ability.GetNumber(EffectDuration),
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            Resource = SkillCastResources.Wakan,
            OnActivityEnded = EndGoldenBellBarrier,
        });
        GoldenBellBarrier.Handle<ArtifactIncomingDamageEvent>(
            (context, _, runtime, evt) => ArtifactAbilityLifecycle.IsActivityCarrier(context, in runtime) &&
                                          runtime.activity_kind != ArtifactAbilityActivityKind.None &&
                                          runtime.GetNumber(ShieldCurrent) > 0f && evt.Damage > 0f,
            AbsorbWithGoldenBellBarrier);
        GoldenBellBarrier.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.Self,
            activation_mode = ActiveAbilityActivationMode.Sustained,
            ai_weight = 6,
            TryUse = RaiseGoldenBellBarrier,
        });
    }

    private static bool RaiseGoldenBellBarrier(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin)
    {
        if (!GoldenBellActivation.Start(context, target, origin)) return false;
        runtime.SetNumber(ShieldCurrent, ability.GetNumber(ShieldCapacity) * context.effect_scale);
        ArtifactAbilityLifecycle.BeginTimedActivity(ref runtime);
        ArtifactBellWard.Add(context.artifact);
        return true;
    }

    private static void EndGoldenBellBarrier(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactAbilityEndReason _)
    {
        runtime.SetNumber(ShieldCurrent, 0f);
        ArtifactBellWard.Remove(context.artifact);
        if (!context.controller.IsNull && context.controller.TryGetComponent(out ActorBinder binder))
            ConstructedAbilityService.CancelFromItem(binder.ID, context.artifact.Id, ability.ability_id);
    }

    private static void AbsorbWithGoldenBellBarrier(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactIncomingDamageEvent evt)
    {
        if (evt.UsesDefenseSurface && ArtifactBellWard.IsRaised(context.artifact) &&
            ArtifactBellWard.TryShape(context.artifact, out _)) return;
        Vector3 direction = evt.Attacker != null && !evt.Attacker.isRekt()
            ? evt.Attacker.GetSimPos() - evt.Target.Base.GetSimPos()
            : Vector3.zero;
        AbsorbWithGoldenBell(context, ability, ref runtime, ref evt.Damage, evt.Target, evt.Attacker, direction, evt.ContactPoint, SpatialActorPose.Foot(evt.Target.Base));
    }

    internal static float AbsorbWithGoldenBell(
        ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability, ref ArtifactAbilityRuntimeEntry runtime,
        ref float damage, ActorExtend target, BaseSimObject attacker, Vector3 direction, Vector3? contact, Vector3? center = null)
    {
        float shield = runtime.GetNumber(ShieldCurrent);
        float absorbed = CombatDamageEffects.AbsorbDamage(ref damage, ref shield, target);
        runtime.SetNumber(ShieldCurrent, shield);
        if (absorbed <= 0f) return 0f;
        ArtifactAbilityVisuals.Emit(
            context,
            ability,
            runtime,
            ArtifactVisualChannels.Guard,
            position: center,
            target: attacker,
            direction: direction,
            intensity: absorbed / Mathf.Max(1f, ability.GetNumber(ShieldCapacity)),
            resourceDepleted: shield <= 0f,
            contactPoint: contact);
        return absorbed;
    }

    private static void ConfigureBellAbilityVisuals() => ConfigureGoldenBellBarrierVisuals();

    private static void ConfigureGoldenBellBarrierVisuals()
    {
        ArtifactAbilityVisualProfile profile = Theme(SkillVfxElements.Earth.AccentColor);
        profile.spatial = true;
        GoldenBellBarrier.Visualize(profile
            .Loop("golden_bell_barrier", new GoldenBellSpatialVisualCue(false),
                context => IsActivityActive(context) && context.runtime.GetNumber(ShieldCurrent) > 0f,
                "artifact.golden_bell_barrier", ArtifactVisualStackPolicy.Strongest,
                context => context.runtime.GetNumber(ShieldCurrent) /
                           Mathf.Max(1f, context.ability.GetNumber(ShieldCapacity)))
            .Signal(ArtifactVisualChannels.Guard, new GoldenBellSpatialVisualCue(true), 0.38f,
                "artifact.golden_bell_barrier.hit", ArtifactVisualStackPolicy.SinglePerController));
    }
}
