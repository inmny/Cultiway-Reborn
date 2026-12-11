using Cultiway.Content.Combat;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Content.Skills;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.General;
using strings;
using UnityEngine;

namespace Cultiway.Content;

public partial class ArtifactAbilities
{
    private const string FieldRadius = "field_radius";
    private const string FieldDuration = "field_duration";
    private const string StatusDuration = "status_duration";
    private const string ActivationCost = "activation_cost";

    /// <summary>可部署镇压法域；在持续时间内反复对范围内敌人施加减速和弱化。</summary>
    public static ArtifactAbilityAsset SuppressionField { get; private set; }

    private static void ConfigureSuppressionField()
    {
        SuppressionField.name_key = "Cultiway.ArtifactAbility.SuppressionField";
        SuppressionField.SetSemantics(
            ArtifactSemantics.Delivery.Deployment,
            ArtifactSemantics.Delivery.Field,
            ArtifactSemantics.Effect.Suppression);
        SuppressionField.exclusivity = ArtifactAbilityExclusivity.SuppressionField;
        SuppressionField.minimum_score = 1f;
        SuppressionField.use_profile = new ArtifactUseProfile { offensive = 0.55f, support = 0.45f };
        SuppressionField.control_complexity = 0.32f;
        SuppressionField.thread_cost = 1;
        SuppressionField.parameter_schema =
        [
            NumberSpec(AttackRange),
            NumberSpec(FieldRadius),
            NumberSpec(FieldDuration),
            NumberSpec(StatusDuration),
            NumberSpec(Cooldown),
            NumberSpec(ActivationCost),
            NumberSpec(MaintenanceCost),
        ];
        SuppressionField.ScoreRecipe = context =>
            context.GetTrait(ArtifactMaterialTraits.FieldProjection) *
            (1f + context.GetTrait(ArtifactMaterialTraits.Suppression) * 0.17f +
             context.GetTrait(ArtifactMaterialTraits.Stability) * 0.06f);
        SuppressionField.ComposeParameters = context =>
        {
            int quality = Quality(context);
            float suppression = Mathf.Min(8f, context.GetTrait(ArtifactMaterialTraits.Suppression));
            float capacity = Mathf.Min(8f, context.GetTrait(ArtifactMaterialTraits.Capacity));
            return
            [
                ArtifactAbilityValue.Number(AttackRange, 9f + quality * 0.22f + capacity * 0.65f),
                ArtifactAbilityValue.Number(FieldRadius, 2.5f + quality * 0.055f + suppression * 0.3f),
                ArtifactAbilityValue.Number(FieldDuration, 5f + quality * 0.18f + capacity * 0.7f),
                ArtifactAbilityValue.Number(StatusDuration, 1.2f + suppression * 0.2f),
                ArtifactAbilityValue.Number(Cooldown, Mathf.Max(4f, 13f - quality * 0.16f)),
                ArtifactAbilityValue.Number(ActivationCost, 2f + quality * 0.12f + capacity * 0.25f),
                ArtifactAbilityValue.Number(MaintenanceCost, 0.2f + quality * 0.018f + suppression * 0.04f),
            ];
        };
        SuppressionField.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.SuppressionField.Description"),
            ability.GetNumber(AttackRange),
            ability.GetNumber(FieldRadius),
            ability.GetNumber(FieldDuration),
            ability.GetNumber(Cooldown),
            ability.GetNumber(ActivationCost),
            ability.GetNumber(MaintenanceCost));
        SuppressionField.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            tick_minimum_state = ArtifactControlState.Operating,
            tick_interval = 0.5f,
            tick_requires_activity = true,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => ability.GetNumber(FieldDuration),
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            ResolveMaintenanceCost = (_, ability) => ability.GetNumber(MaintenanceCost),
            Resource = SkillCastResources.Wakan,
            OnTick = ApplySuppressionField,
            OnActivityEnded = EndArtifactConstruction,
        });
        SuppressionField.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.Point,
            activation_mode = ActiveAbilityActivationMode.Sustained,
            ai_weight = 6,
            ResolveRange = (_, ability) => ability.GetNumber(AttackRange),
            ResolveEffectRadius = (_, ability) => ability.GetNumber(FieldRadius),
            CanPrepare = CanPrepareSuppressionField,
            CanUse = CanDeploySuppressionField,
            TryUse = DeploySuppressionField,
        });
    }

    private static bool CanPrepareSuppressionField(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance _,
        ArtifactAbilityRuntimeEntry __,
        BaseSimObject ___)
    {
        return !context.artifact.HasComponent<ArtifactIndependentMotion>() &&
               !context.artifact.HasComponent<SkillExecutionBodyLease>();
    }

    private static bool CanDeploySuppressionField(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ArtifactAbilityRuntimeEntry _,
        in ActiveAbilityTarget target)
    {
        if (context.artifact.HasComponent<ArtifactIndependentMotion>() ||
            context.artifact.HasComponent<SkillExecutionBodyLease>()) return false;
        Actor controller = context.controller.GetComponent<ActorBinder>().Actor;
        Vector3 position = target.Object?.GetSimPos() ?? target.Position;
        float range = ability.GetNumber(AttackRange);
        return Toolbox.SquaredDistVec2Float(
            ArtifactYuanshenControlService.ResolveOrigin(controller, context.artifact),
            position) <= range * range;
    }

    private static bool DeploySuppressionField(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin _)
    {
        Vector3 position = target.Object?.GetSimPos() ?? target.Position;
        ArtifactShapeAsset shape = (ArtifactShapeAsset)context.artifact.GetComponent<ItemShape>().Type;
        ArtifactBodyAnchorKind bodyAnchor = shape == ItemShapes.Sword
            ? ArtifactBodyAnchorKind.ForwardTip
            : ArtifactBodyAnchorKind.Center;
        float? rotation = shape == ItemShapes.Sword ? 180f : null;
        return ArtifactAbilityLifecycle.Deploy(
            context,
            ability,
            ref runtime,
            position,
            bodyAnchor,
            rotation);
    }

    private static void ApplySuppressionField(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry _,
        float interval)
    {
        ArtifactDeployment deployment = context.artifact.GetComponent<ArtifactDeployment>();
        Vector2 position = ArtifactManifestationTools.ResolveWorldAnchor(
            context.artifact,
            deployment.ResolveBodyAnchor());
        float radius = ability.GetNumber(FieldRadius);
        float statusDuration = ability.GetNumber(StatusDuration);
        var contact = new ArtifactAreaContact((source, target, result) =>
        {
            var first = CombatStatusEffects.ApplyStatusResult(target, StatusEffects.Slow, statusDuration, source, S.multiplier_speed, -.45f);
            var second = CombatStatusEffects.ApplyStatusResult(target, StatusEffects.Weaken, statusDuration, source, S.multiplier_damage, -.12f);
            result.Status(first.Remaining >= second.Remaining && first.Changed ? first : second, ArtifactResultMark.Bind);
        });
        var aim = new ActiveAbilityTarget(null, position);
        ArtifactAreaConstruction.Start(context, SuppressionField, aim, ActiveAbilityUseOrigin.Reaction, position,
            radius, interval - .01f, contact, "suppression_field", default, strike: .025f,
            visualInstance: ability.instance_id, sustainVisual: true);
    }
}
