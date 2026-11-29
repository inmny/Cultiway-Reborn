using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>能用自身投送位置凝出火球的器物能力。</summary>
public partial class ArtifactAbilities
{
    public static ArtifactAbilityAsset FireballProjection { get; private set; }

    private static void ConfigureFireballProjection()
    {
        FireballProjection.name_key = "Cultiway.Fireball.artifact";
        FireballProjection.SetSemantics(ArtifactSemantics.Element.Fire, ArtifactSemantics.Delivery.Projection);
        FireballProjection.exclusivity = ArtifactAbilityExclusivity.SpatialAttack;
        FireballProjection.minimum_score = 1f;
        FireballProjection.use_profile = new ArtifactUseProfile { offensive = .85f };
        FireballProjection.control_complexity = .25f;
        FireballProjection.thread_cost = 1;
        FireballProjection.parameter_schema =
        [
            NumberSpec(AttackRange), NumberSpec(DamageMultiplier), NumberSpec(ActivationCost), NumberSpec(Cooldown)
        ];
        FireballProjection.ScoreRecipe = context =>
            context.GetTrait(ArtifactMaterialTraits.Fire) * context.GetTrait(ArtifactMaterialTraits.Projection);
        FireballProjection.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(AttackRange, FireballSkills.Basis.Range),
            ArtifactAbilityValue.Number(DamageMultiplier, Mathf.Clamp(context.scales.Potency, .55f, 2.2f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 4f)),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 4f, 2f))
        ];
        FireballProjection.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, _) => 1.2f,
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            Resource = SkillCastResources.Wakan
        });
        FireballProjection.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.ObjectOrPoint,
            activation_mode = ActiveAbilityActivationMode.Instant,
            ai_weight = 8,
            ResolveRange = (_, ability) => ability.GetNumber(AttackRange),
            CanUse = CanUseWorldTargetInRange,
            TryUse = StartArtifactFireball
        });
    }

    private static bool StartArtifactFireball(ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin)
    {
        Vector3 position = ControllerPosition(context);
        Vector2 aim = TargetPosition(target);
        Vector2 direction = (aim - (Vector2)position).normalized;
        Vector3 mouth = position + (Vector3)(direction * .65f) + Vector3.forward * .46f;
        var request = new FireballRequest
        {
            Owner = Controller(context).GetExtend(), Chosen = target.Object as Actor, Scope = target.WorldScope,
            Prepaid = true, Origin = mouth, Power = ability.GetNumber(DamageMultiplier)
        };
        if (FireballSkills.Start(FireballSkills.Basis, aim, target.AttackKingdom, request) == null) return false;
        ArtifactAbilityLifecycle.BeginTimedActivity(ref runtime, position, direction);
        return true;
    }
}
