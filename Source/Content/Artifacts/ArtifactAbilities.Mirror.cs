using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Events;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using NeoModLoader.General;
using UnityEngine;
using System;
using Cultiway.Content.Visuals;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Visuals;
using Cultiway.Core.Visuals;

namespace Cultiway.Content;

public partial class ArtifactAbilities
{
    /// <summary>法术反射被动；削减非武器伤害，并将其中一部分按原元素构成返还攻击者。</summary>
    public static ArtifactAbilityAsset SpellReflection { get; private set; }

    /// <summary>可部署破妄法域；净化友军、揭露隐匿敌人并驱散其正面状态。</summary>
    public static ArtifactAbilityAsset TruthRevealingMirror { get; private set; }

    /// <summary>单体摄魂主动；抽取目标灵气返还持有者，并施加眩晕与沉默。</summary>
    public static ArtifactAbilityAsset SoulCapturingStasis { get; private set; }

    private static void ConfigureSpellReflection()
    {
        SpellReflection.name_key = "Cultiway.ArtifactAbility.SpellReflection";
        SpellReflection.SetSemantics(
            ArtifactSemantics.Effect.Counter,
            ArtifactSemantics.Effect.Reflection,
            ArtifactSemantics.Form.Spell);
        SpellReflection.exclusivity = ArtifactAbilityExclusivity.SpellReflection;
        SpellReflection.manifestation_cost = 1.2f;
        SpellReflection.AddSynergies(ArtifactSemantics.Effect.Perception, ArtifactSemantics.Effect.Counter);
        SpellReflection.AddConflicts(ArtifactSemanticRules.Absorption);
        SpellReflection.minimum_score = 1f;
        SpellReflection.use_profile = new ArtifactUseProfile { offensive = 0.4f, defensive = 0.9f };
        SpellReflection.control_complexity = 0.42f;
        SpellReflection.parameter_schema =
        [
            NumberSpec(ReflectRatio),
            NumberSpec(Cooldown),
            IntegerSpec(MaxCharges),
            NumberSpec(Recharge),
        ];
        SpellReflection.ScoreRecipe = context =>
            context.GetTrait(ArtifactMaterialTraits.Reflection) *
            (0.6f + context.GetTrait(ArtifactMaterialTraits.Perception) * 0.38f +
             context.GetTrait(ArtifactMaterialTraits.Ward) * 0.2f);
        SpellReflection.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(ReflectRatio, Mathf.Clamp(0.2f * context.scales.Precision, 0.2f, 0.72f)),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 1.6f, 0.4f)),
            ArtifactAbilityValue.Integer(MaxCharges, Mathf.Clamp(Mathf.FloorToInt(context.scales.Capacity), 1, 5)),
            ArtifactAbilityValue.Number(Recharge, ScaledCooldown(context, 7.5f, 2f)),
        ];
        SpellReflection.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.SpellReflection.Description"),
            ability.GetNumber(ReflectRatio),
            ability.GetInteger(MaxCharges),
            ability.GetNumber(Recharge));
        SpellReflection.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            event_minimum_state = ArtifactControlState.Ready,
            event_consumes_trigger = true,
            ResolveMaxCharges = (_, ability) => ability.GetInteger(MaxCharges),
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveRecharge = (_, ability) => ability.GetNumber(Recharge),
        });
        SpellReflection.Handle<ArtifactIncomingDamageEvent>(
            (_, _, _, evt) => evt.Damage > 0f && evt.AttackType != AttackType.Weapon && !evt.IsRetaliation &&
                              evt.Attacker != null && !evt.Attacker.isRekt() && evt.Attacker.isActor(),
            ApplySpellReflection);
    }

    private static void ApplySpellReflection(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactIncomingDamageEvent evt)
    {
        RedirectArtifactDamage(context, ability, runtime, evt, ability.GetNumber(ReflectRatio), ArtifactVisualChannels.Reflect, SpellReflection);
    }

    private static void ConfigureTruthRevealingMirror()
    {
        TruthRevealingMirror.name_key = "Cultiway.ArtifactAbility.TruthRevealingMirror";
        TruthRevealingMirror.SetSemantics(
            ArtifactSemantics.Delivery.Deployment,
            ArtifactSemantics.Effect.Purification,
            ArtifactSemantics.Effect.Dispel);
        TruthRevealingMirror.exclusivity = ArtifactAbilityExclusivity.TruthRevealingField;
        TruthRevealingMirror.manifestation_cost = 1.3f;
        TruthRevealingMirror.AddSynergies(ArtifactSemantics.Effect.Perception, ArtifactSemantics.Role.Support);
        TruthRevealingMirror.AddConflicts(ArtifactSemanticRules.Concealment);
        TruthRevealingMirror.minimum_score = 1f;
        TruthRevealingMirror.use_profile = new ArtifactUseProfile
            { offensive = 0.25f, defensive = 0.45f, support = 0.95f };
        TruthRevealingMirror.control_complexity = 0.44f;
        TruthRevealingMirror.thread_cost = 1;
        TruthRevealingMirror.parameter_schema =
        [
            NumberSpec(AttackRange),
            NumberSpec(EffectRadius),
            NumberSpec(EffectDuration),
            IntegerSpec(EffectCount),
            NumberSpec(Cooldown),
            NumberSpec(ActivationCost),
            NumberSpec(MaintenanceCost),
        ];
        TruthRevealingMirror.ScoreRecipe = context =>
            (context.GetTrait(ArtifactMaterialTraits.Purification) +
             context.GetTrait(ArtifactMaterialTraits.Perception) * 0.45f) *
            (0.55f + context.GetTrait(ArtifactMaterialTraits.Reflection) * 0.35f +
             context.GetTrait(ArtifactMaterialTraits.FieldProjection) * 0.2f);
        TruthRevealingMirror.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(AttackRange, 7f * context.scales.Range),
            ArtifactAbilityValue.Number(EffectRadius, 3f * context.scales.Range),
            ArtifactAbilityValue.Number(EffectDuration, 4.5f * context.scales.Duration),
            ArtifactAbilityValue.Integer(EffectCount, Mathf.Clamp(Mathf.FloorToInt(context.scales.Capacity), 1, 6)),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 13f, 4f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 3.5f)),
            ArtifactAbilityValue.Number(MaintenanceCost, ScaledCost(context, 0.35f)),
        ];
        TruthRevealingMirror.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.TruthRevealingMirror.Description"),
            ability.GetNumber(AttackRange),
            ability.GetNumber(EffectRadius),
            ability.GetInteger(EffectCount),
            ability.GetNumber(EffectDuration),
            ability.GetNumber(Cooldown));
        TruthRevealingMirror.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            tick_minimum_state = ArtifactControlState.Operating,
            tick_interval = 0.75f,
            tick_requires_activity = true,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => ability.GetNumber(EffectDuration),
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            ResolveMaintenanceCost = (_, ability) => ability.GetNumber(MaintenanceCost),
            Resource = SkillCastResources.Wakan,
            OnTick = ApplyTruthRevealingField,
            OnActivityEnded = EndArtifactConstruction,
        });
        TruthRevealingMirror.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat | ActiveAbilityChannel.World,
            target_mode = ActiveAbilityTargetMode.Point,
            activation_mode = ActiveAbilityActivationMode.Sustained,
            ai_weight = 5,
            ResolveRange = (_, ability) => ability.GetNumber(AttackRange),
            ResolveEffectRadius = (_, ability) => ability.GetNumber(EffectRadius),
            CanPrepare = CanPrepareFreeBody,
            CanUse = CanDeployInRange,
            TryUse = DeployTruthRevealingMirror,
        });
    }

    private static bool DeployTruthRevealingMirror(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin _)
    {
        return DeployAtTarget(
            context,
            ability,
            ref runtime,
            target,
            ArtifactBodyAnchorRef.Appearance("surface", "center"));
    }

    private static void ApplyTruthRevealingField(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry _,
        float interval)
    {
        int maxCount = ability.GetInteger(EffectCount);
        var contact = new ArtifactAreaContact((source, target, result) =>
        {
            if (CombatTargeting.MatchesDisposition(source, target, CombatTargeting.TargetDisposition.Friendly))
            {
                result.Status(CombatStatusEffects.CleanseResult(target, maxCount),
                    ArtifactResultMark.Cleanse);
                return;
            }
            result.Status(CombatStatusEffects.RemoveStatusResult(target, StatusEffects.Concealed),
                ArtifactResultMark.Reveal);
            result.Status(CombatStatusEffects.DispelResult(target, maxCount),
                ArtifactResultMark.Dispel);
        }, revealsConcealment: true);
        StartPaidArtifactArea(context, TruthRevealingMirror, ability, interval, "truth_mirror", contact,
            Cultiway.Core.ElementComposition.Static.empty);
    }

    private static void ConfigureSoulCapturingStasis()
    {
        SoulCapturingStasis.name_key = "Cultiway.ArtifactAbility.SoulCapturingStasis";
        SoulCapturingStasis.SetSemantics(
            ArtifactSemantics.Effect.Control,
            ArtifactSemantics.Theme.Soul,
            ArtifactSemantics.Effect.Drain);
        SoulCapturingStasis.exclusivity = ArtifactAbilityExclusivity.SoulStasis;
        SoulCapturingStasis.manifestation_cost = 1.05f;
        SoulCapturingStasis.AddSynergies(ArtifactSemantics.Effect.Sealing, ArtifactSemantics.Effect.Devouring);
        SoulCapturingStasis.AddConflicts(ArtifactSemanticRules.Purification);
        SoulCapturingStasis.minimum_score = 1f;
        SoulCapturingStasis.use_profile = new ArtifactUseProfile { offensive = 0.8f, support = 0.15f };
        SoulCapturingStasis.control_complexity = 0.4f;
        SoulCapturingStasis.parameter_schema =
        [
            NumberSpec(AttackRange),
            NumberSpec(StatusDuration),
            NumberSpec(DrainAmount),
            NumberSpec(RestoreRatio),
            NumberSpec(Cooldown),
            NumberSpec(ActivationCost),
        ];
        SoulCapturingStasis.ScoreRecipe = context =>
            (context.GetTrait(ArtifactMaterialTraits.Soul) +
             context.GetTrait(ArtifactMaterialTraits.Perception) * 0.3f) *
            (0.55f + context.GetTrait(ArtifactMaterialTraits.Sealing) * 0.45f +
             context.GetTrait(ArtifactMaterialTraits.Binding) * 0.3f);
        SoulCapturingStasis.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(AttackRange, 7.5f * context.scales.Range),
            ArtifactAbilityValue.Number(StatusDuration, 1.6f * context.scales.Duration),
            ArtifactAbilityValue.Number(DrainAmount, 12f * context.scales.Potency),
            ArtifactAbilityValue.Number(RestoreRatio, Mathf.Clamp(0.35f * context.scales.Efficiency, 0.35f, 0.8f)),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 9f, 2.5f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 2.8f)),
        ];
        SoulCapturingStasis.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.SoulCapturingStasis.Description"),
            ability.GetNumber(AttackRange),
            ability.GetNumber(StatusDuration),
            ability.GetNumber(DrainAmount),
            ability.GetNumber(RestoreRatio),
            ability.GetNumber(Cooldown));
        SoulCapturingStasis.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            Resource = SkillCastResources.Wakan,
        });
        SoulCapturingStasis.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.Object,
            activation_mode = ActiveAbilityActivationMode.Instant,
            ai_weight = 7,
            ResolveRange = (_, ability) => ability.GetNumber(AttackRange),
            CanUse = CanTargetHostileActor,
            TryUse = ApplySoulCapturingStasis,
        });
    }

    private static bool ApplySoulCapturingStasis(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry _,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin)
    {
        Actor victim = target.Object.a;
        float drain = ability.GetNumber(DrainAmount) * context.effect_scale;
        float ratio = ability.GetNumber(RestoreRatio);
        float duration = ability.GetNumber(StatusDuration);
        var carrier = ArtifactAbilityLifecycle.ResolveSkillContext(context);
        var contact = new ArtifactAreaContact((source, recipient, result) =>
        {
            using var scope = SkillCasterContextService.Enter(in carrier);
            float drawn = CombatResourceEffects.DrainWakan(recipient, drain);
            float restored = CombatResourceEffects.RestoreWakan(source, drawn * ratio);
            var first = CombatStatusEffects.ApplyStatusResult(recipient, StatusEffects.Daze, duration, source);
            var second = CombatStatusEffects.ApplyStatusResult(recipient, StatusEffects.Silence, duration, source);
            result.Status(first.Remaining >= second.Remaining && first.Changed ? first : second, ArtifactResultMark.Bind);
            result.Report(SpellEventKind.ResourceDrained, drawn, ArtifactResultMark.Spirit);
            result.Report(SpellEventKind.ResourceRestored, restored, ArtifactResultMark.Return,
                ArtifactResultWriter.Body(source), recipient: source.id);
        });
        float radius = Mathf.Clamp(SpatialActorPose.Height(victim) * .80f, .45f, 3f);
        return ArtifactAreaConstruction.Start(context, SoulCapturingStasis, target, origin, victim.current_position,
            radius, .58f, contact, "soul_stasis_mirror", Cultiway.Core.ElementComposition.Static.empty,
            strike: .045f, selectedTargetOnly: true, visualInstance: ability.instance_id);
    }

    private static void ConfigureMirrorAbilityVisuals()
    {
        var reflection = new ArtifactProjectionVisualCue
        {
            anchor = ArtifactVisualAnchorKind.Point,
            start_scale = .65f,
            end_scale = 1.25f,
            alpha = .8f,
        };
        SpellReflection.Visualize(
            Theme(SkillVfxElements.Pos.AccentColor)
                .Signal(ArtifactVisualChannels.Reflect, reflection, .3f, spatialOnly: true)
                .Signal(ArtifactVisualChannels.Hit, ShieldImpact(.12f), .24f, spatialOnly: true)
        );
    }
}
