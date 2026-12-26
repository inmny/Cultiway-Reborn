using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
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
            .. FlightSpecs, NumberSpec(AttackRange), NumberSpec(DamageMultiplier), NumberSpec(ActivationCost), NumberSpec(Cooldown)
        ];
        FireballProjection.ScoreRecipe = context =>
            context.GetTrait(ArtifactMaterialTraits.Fire) * context.GetTrait(ArtifactMaterialTraits.Projection);
        FireballProjection.ComposeParameters = context =>
        [
            .. ComposeFlight(context),
            ArtifactAbilityValue.Number(AttackRange, 9f),
            ArtifactAbilityValue.Number(DamageMultiplier, Mathf.Clamp(context.scales.Potency, .55f, 2.2f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 4f)),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 4f, 2f))
        ];
        FireballProjection.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => FlightOpeningTogether(ability) ? 1.2f :
                1.2f + (FlightOpeningCount(ability) - 1) * SpellRingFormation.MinimumBeat * .001f,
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
            Projection = ProjectFire,
            TryUse = LaunchProjection
        });
    }

    private static ArtifactProjection[] ProjectFire(ArtifactAbilityInstance ability)
    {
        var formation = FlightFormation(ability);
        var recipe = formation?.Assign(SpellV4Content.ProjectedFireball) ?? SpellV4Content.ProjectedFireball;
        return [new ArtifactProjection(SpellV4Content.FireballId, recipe, ability.GetNumber(AttackRange),
            ability.GetNumber(DamageMultiplier) / recipe.Count)];
    }

    private static bool LaunchProjection(ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin)
    {
        Vector3 position = ControllerPosition(context);
        Vector2 aim = TargetPosition(target);
        Vector2 direction = (aim - (Vector2)position).normalized;
        var plan = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id).active_use.Projection(ability)[0];
        Vector3? Outlet() => ArtifactManifestationTools.TryResolveSpatialBodyAnchor(context.artifact,
            ArtifactBodyAnchorRef.ForwardTip, out var tip) ? tip :
            ControllerPosition(context) + (Vector3)(direction * .65f) + Vector3.forward * .46f;
        var runtimeData = target.RuntimeData;
        runtimeData.EffectScale = plan.Scale;
        var order = new ActiveAbilityTarget(target.Object, aim, attackKingdom: target.AttackKingdom,
            runtimeData: runtimeData, worldScope: target.WorldScope);
        var follow = context.Follow;
        var shot = WorldSpellCast.Project(plan.Id, plan.Recipe, Controller(context), Outlet().Value,
            order, ability.ability_id, follow.CanRelease, Outlet, range: plan.Range);
        if (shot == null) return false;
        follow.TrackProjectile(shot);
        ArtifactAbilityLifecycle.BeginTimedActivity(ref runtime, position, direction);
        return true;
    }
}
