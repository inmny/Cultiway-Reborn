using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>器形能力共用的参数键、组合尺度和释放边界。</summary>
public partial class ArtifactAbilities
{
    private const string EffectRadius = "effect_radius";
    private const string EffectDuration = "effect_duration";
    private const string EffectCount = "effect_count";
    private const string CounterMultiplier = "counter_multiplier";
    private const string ForceStrength = "force_strength";
    private const string ImpactDelay = "impact_delay";
    private const string ImpactDone = "impact_done";
    internal const string ShieldCapacity = "shield_capacity";
    internal const string ShieldCurrent = "shield_current";
    private const string ShieldRegen = "shield_regen";
    private const string ReflectRatio = "reflect_ratio";
    private const string SpeedBonus = "speed_bonus";
    private const string DrainAmount = "drain_amount";
    private const string RestoreRatio = "restore_ratio";
    private const string StatusStrength = "status_strength";
    private const string YieldMultiplier = "yield_multiplier";
    private const string ConeAngle = "cone_angle";
    private const string StorageCapacity = "storage_capacity";
    private const string StorePerTrigger = "store_per_trigger";
    private const string StoredResourceCost = "stored_resource_cost";
    private const string SummonCount = "summon_count";
    private const string DamageBonus = "damage_bonus";
    private const string RestoreThreshold = "restore_threshold";
    private const string PulseCount = "pulse_count";

    private static readonly ElementComposition SoulComposition =
        new(neg: 0.55f, pos: 0.15f, entropy: 0.3f, normalize: true);

    private static void ConfigureShapeAbilities()
    {
        ConfigureSplittingSwordArray();
        ConfigureReturningBladeGuard();
        ConfigureArmorPiercingSwordAura();
        ConfigureMountainSealFall();
        ConfigureSpellBanningEdict();
        ConfigureMeridianSealing();
        ConfigureCloudRobeShield();
        ConfigureHeavenlyConcealment();
        ConfigureDamageDiversion();
        ConfigureSpellReflection();
        ConfigureTruthRevealingMirror();
        ConfigureSoulCapturingStasis();
        ConfigureDingFireRefinement();
        ConfigureDevouringReturn();
        ConfigureHundredRefinementCore();
        ConfigureMyriadSoulBannerArray();
        ConfigureCommandingBannerField();
        ConfigureSpiritHostManifestation();
        ConfigureSoulShakingChime();
        ConfigurePurifyingChime();
        ConfigureGoldenBellBarrier();
        ConfigureHeavenSwallowingGourd();
        ConfigureSpiritGourdReserve();
        ConfigureFiveEssenceOutpouring();
        ConfigureGaleFanSweep();
        ConfigureDepartingFireFan();
        ConfigureFireballProjection();
        ConfigureCleansingWindFan();
        ConfigureTreasureTowerPrison();
        ConfigureLayeredRealmWard();
        ConfigureTowerShadowProjection();
        ConfigureCelestialPearlGuard();
        ConfigureFivePhasePearlStrike();
        ConfigureLinkedPearlResonance();
        TruthRevealingMirror.area_look = SoulCapturingStasis.area_look = SpellReflection.area_look = ArtifactAreaLook.Mirror;
        SpellBanningEdict.area_look = MeridianSealing.area_look = SuppressionField.area_look = ArtifactAreaLook.Seal;
        HeavenSwallowingGourd.area_look = DevouringReturn.area_look = ArtifactAreaLook.Inward;
        DingFireRefinement.area_look = ArtifactAreaLook.Furnace;
        HeavenSwallowingGourd.area_body = new(4.55f, 3.60f, new Vector3(-19f, -8f, -34f),
            cover: "stopper", aperture: .122f, fill: .20f);
        DingFireRefinement.area_body = new(3.90f, 3.25f, new Vector3(8f, 0f, 6f),
            ArtifactBodyAnchorRef.Appearance("vessel", "mouth"), cover: "lid");
        TreasureTowerPrison.area_look = ArtifactAreaLook.Rampart;
        LayeredRealmWard.area_look = ArtifactAreaLook.Canopy;
        TowerShadowProjection.area_look = ArtifactAreaLook.Shadow;
        MyriadSoulBannerArray.area_look = SpiritHostManifestation.area_look = ArtifactAreaLook.Souls;
        CommandingBannerField.area_look = ArtifactAreaLook.Banner;
        ConfigureFieldBodies();
        FivePhasePearlStrike.area_look = ArtifactAreaLook.Pearl;
        HeavenlyConcealment.area_look = ArtifactAreaLook.Veil;
        ConfigureFollowingBodies();
    }

    /// <summary>同器形借同一套姿态和出力方向，法域材质仍随具体作用。</summary>
    private static void ConfigureFieldBodies()
    {
        TruthRevealingMirror.area_body = new(5.30f, 4.65f, default, fill: .16f,
            motion: new(new(new Vector3(-12f, -68f, -18f), 1.12f),
                new(new Vector3(8f, 5f, 12f), 1.02f), new(new Vector3(12f, -12f, 6f), .88f),
                new(5, -.45f, 1.48f, .84f, .083f, .15f)));
        SpellBanningEdict.area_body = new(4.65f, 4.0f, default,
            outlet: ArtifactBodyAnchorRef.Appearance("base", "center"), fill: .20f,
            motion: new(new(new Vector3(0f, 0f, -24f), 3.25f),
                new(new Vector3(18f, 0f, 9f), .42f), new(new Vector3(10f, 0f, 4f), .78f),
                new(4, -.5f, 6.28f, .32f, .091f, 0f)));
        TreasureTowerPrison.area_body = LayeredRealmWard.area_body = new(5.65f, 4.95f, default, fill: .21f,
            motion: new(new(new Vector3(-16f, 0f, -35f), .87f),
                new(new Vector3(12f, 0f, 4f), 1.06f), new(new Vector3(12f, 0f, 0f), 1.06f),
                new(8, -.63f, 6.28f, .88f, .056f, -.10f)));
        MyriadSoulBannerArray.area_body = CommandingBannerField.area_body = new(5.85f, 5.05f, default,
            fill: .22f, pivot: ArtifactBodyAnchorRef.Appearance("pole", "base"),
            motion: new(new(new Vector3(-10f, 12f, -41f), .54f),
                new(new Vector3(5f, -12f, 24f), .76f), new(new Vector3(7f, 0f, 0f), .60f),
                new(6, -.39f, 2.8f, .79f, .108f, .69f)));
    }

    private static Actor Controller(ArtifactAbilityExecutionContext context)
    {
        return context.controller.GetComponent<ActorBinder>().Actor;
    }

    /// <summary>读取法器当前由实际人物载体或远程分念提供的能力起点。</summary>
    private static Vector3 ControllerPosition(ArtifactAbilityExecutionContext context)
    {
        Actor controller = Controller(context);
        Actor carrier = context.ResolveCarrierActor();
        return carrier != controller
            ? carrier.GetSimPos()
            : ArtifactYuanshenControlService.ResolveOrigin(controller, context.artifact);
    }

    /// <summary>把自疗结算到当前实际人物载体；临时命魂改为恢复完整度。</summary>
    private static float RestoreCarrierHealth(ArtifactAbilityExecutionContext context, float amount)
    {
        Actor carrier = context.ResolveCarrierActor();
        float healed = CombatResourceEffects.RestoreHealthResult(carrier, amount);
        if (healed > 0) Combat.SkillV4.SpellInsights.FromResult(Controller(context),
            Core.Skills.Spells.SpellEventKind.Healed, Combat.BasicSpells.BasicSpellRole.Support);
        return healed;
    }

    private static float ScaledCooldown(ArtifactAbilityComposeContext context, float baseCooldown, float minimum)
    {
        return Mathf.Max(minimum, baseCooldown / Mathf.Max(0.5f, context.scales.Efficiency));
    }

    private static float ScaledCost(ArtifactAbilityComposeContext context, float baseCost)
    {
        float quality=context.recipe.quality_stage*9+context.recipe.quality_level;
        float footprint=1f+2.7f*Mathf.Pow(Mathf.Clamp01(quality/35f),2f);
        return baseCost*Mathf.Sqrt(footprint) / Mathf.Max(0.5f, context.scales.Efficiency);
    }

    private static Vector3 TargetPosition(in ActiveAbilityTarget target)
    {
        return target.Object != null && !target.Object.isRekt()
            ? target.Object.GetSimPos()
            : target.Position;
    }

    private static bool CanPrepareFreeBody(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance _,
        ArtifactAbilityRuntimeEntry __,
        BaseSimObject ___)
    {
        return !context.artifact.HasComponent<ArtifactIndependentMotion>() &&
               !context.artifact.HasComponent<SkillExecutionBodyLease>();
    }

    private static bool CanDeployInRange(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ArtifactAbilityRuntimeEntry _,
        in ActiveAbilityTarget target)
    {
        if (!CanPrepareFreeBody(context, ability, default, target.Object)) return false;
        float range = ability.GetNumber(AttackRange);
        return Toolbox.SquaredDistVec2Float(ControllerPosition(context), TargetPosition(target)) <=
               range * range;
    }

    private static bool CanTargetHostileActor(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ArtifactAbilityRuntimeEntry _,
        in ActiveAbilityTarget target)
    {
        if (target.Object == null || target.Object.isRekt() || !target.Object.isActor()) return false;
        Actor controller = Controller(context);
        Actor victim = target.Object.a;
        if (!SkillTargetRelationResolver.IsHostile(controller, victim)) return false;
        float range = ability.GetNumber(AttackRange) + victim.stats[strings.S.size];
        return Toolbox.SquaredDistVec2Float(ControllerPosition(context), victim.current_position) <= range * range;
    }

    private static bool BeginTimedActivity(
        ArtifactAbilityExecutionContext _,
        ArtifactAbilityInstance __,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget ___,
        ActiveAbilityUseOrigin ____)
    {
        ArtifactAbilityLifecycle.BeginTimedActivity(ref runtime);
        return true;
    }

    private static bool DeployAtTarget(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target,
        ArtifactBodyAnchorRef anchor,
        float? rotation = null,
        System.Action<Entity, ArtifactDeployment> onDeployed = null)
    {
        return ArtifactAbilityLifecycle.Deploy(
            context,
            ability,
            ref runtime,
            TargetPosition(target),
            anchor,
            rotation,
            onDeployed);
    }

    /// <summary>原法宝结清本次维持费后，从实际部署点或声明的投影点开始一次圆面作用。</summary>
    private static void StartPaidArtifactArea(ArtifactAbilityExecutionContext context, ArtifactAbilityAsset asset,
        ArtifactAbilityInstance ability, float interval, string form, ArtifactAreaContact contact,
        ElementComposition element, float damage = 0f, float spin = 0f, Vector2? center = null, float dissolve = .25f)
    {
        Vector2 position = center ?? context.Battle?.Centre ?? (Vector2)context.artifact.GetComponent<ArtifactDeployment>().origin;
        var aim = new ActiveAbilityTarget(null, position);
        // 只替实物在场的本次阵势供力。场地受理失败不消耗术念。
        SpellPledge pledge = default;
        var owner = context.controller.TryGetComponent(out ActorBinder binder) ? binder.AE : null;
        bool aided = owner != null && context.ResolveCarrierActor() == owner.Base &&
            Pledges.Support(owner, context.artifact, out pledge);
        float radius = ability.GetNumber(EffectRadius) * (aided ? 1.25f : 1f);
        if (ArtifactAreaConstruction.Start(context, asset, aim, ActiveAbilityUseOrigin.Reaction, position,
            radius, interval - .01f, contact, form, element, damage, strike: .025f, spin: spin, dissolve: dissolve,
            visualInstance: ability.instance_id, sustainVisual: true) && aided)
            Pledges.Finish(owner, context.artifact, pledge, false);
    }

    /// <summary>活动结束时一并关闭原件还在进行的共同形体。</summary>
    private static void EndArtifactConstruction(ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry _, ArtifactAbilityEndReason __)
    {
        if (!context.controller.IsNull && context.controller.TryGetComponent(out ActorBinder binder))
            ActionSimulation.CancelFromItem(binder.ID, context.artifact.Id, ability.ability_id);
    }

    private static bool CanUseWorldTargetInRange(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ArtifactAbilityRuntimeEntry _,
        in ActiveAbilityTarget target)
    {
        float range = ability.GetNumber(AttackRange);
        return Toolbox.SquaredDistVec2Float(
                   ControllerPosition(context),
                   TargetPosition(target)) <= range * range;
    }

    private static Vector2 DirectionToTarget(
        ArtifactAbilityExecutionContext context,
        in ActiveAbilityTarget target)
    {
        Vector2 direction = (Vector2)TargetPosition(target) - (Vector2)ControllerPosition(context);
        return direction.sqrMagnitude < 0.0001f ? Vector2.up : direction.normalized;
    }

    private static ElementComposition MaterialComposition(ArtifactAbilityExecutionContext context)
    {
        if (context.artifact.IsNull) return ElementComposition.Static.Earth;
        return ArtifactMaterialEffects.ResolveMaterialComposition(
            context.artifact.GetComponent<ArtifactMaterialData>());
    }

    private static void ConfigureShapeAbilityVisuals()
    {
        ConfigureSwordAbilityVisuals();
        ConfigureSealAbilityVisuals();
        ConfigureRobeAbilityVisuals();
        ConfigureMirrorAbilityVisuals();
        ConfigureDingAbilityVisuals();
        ConfigureBannerAbilityVisuals();
        ConfigureGourdAbilityVisuals();
        ConfigureTowerAbilityVisuals();
        ConfigurePearlAbilityVisuals();
    }
}
