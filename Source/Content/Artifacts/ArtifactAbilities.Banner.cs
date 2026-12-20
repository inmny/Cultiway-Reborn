using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Visuals.PixelFx;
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
using strings;
using UnityEngine;
using System;
using Cultiway.Content.Visuals;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Visuals;

namespace Cultiway.Content;

public partial class ArtifactAbilities
{
    /// <summary>可部署万魂幡阵；持续伤害敌人、抽取灵气并施加弱化。</summary>
    public static ArtifactAbilityAsset MyriadSoulBannerArray { get; private set; }

    /// <summary>可部署号令法域；持续为范围内友军施加提高伤害的启明增益。</summary>
    public static ArtifactAbilityAsset CommandingBannerField { get; private set; }

    /// <summary>召役主动能力；击杀可储存魂力，施放时消耗魂力与灵气召唤多名限时魂体。</summary>
    public static ArtifactAbilityAsset SpiritHostManifestation { get; private set; }

    private static void ConfigureMyriadSoulBannerArray()
    {
        MyriadSoulBannerArray.name_key = "Cultiway.ArtifactAbility.MyriadSoulBannerArray";
        MyriadSoulBannerArray.SetSemantics(
            ArtifactSemantics.Delivery.Deployment,
            ArtifactSemantics.Delivery.Field,
            ArtifactSemantics.Element.Neg,
            ArtifactSemantics.Theme.Soul);
        MyriadSoulBannerArray.exclusivity = ArtifactAbilityExclusivity.SoulField;
        MyriadSoulBannerArray.manifestation_cost = 1.45f;
        MyriadSoulBannerArray.AddSynergies(
            ArtifactSemantics.Theme.Soul,
            ArtifactSemantics.Effect.Devouring,
            ArtifactSemantics.Delivery.Field);
        MyriadSoulBannerArray.AddConflicts(ArtifactSemanticRules.PurificationField);
        MyriadSoulBannerArray.minimum_score = 1f;
        MyriadSoulBannerArray.use_profile = new ArtifactUseProfile { offensive = 0.8f, support = 0.25f };
        MyriadSoulBannerArray.control_complexity = 0.52f;
        MyriadSoulBannerArray.thread_cost = 2;
        MyriadSoulBannerArray.parameter_schema =
        [
            NumberSpec(AttackRange), NumberSpec(EffectRadius), NumberSpec(EffectDuration),
            NumberSpec(DamageMultiplier), NumberSpec(DrainAmount), NumberSpec(StatusDuration),
            NumberSpec(Cooldown), NumberSpec(ActivationCost), NumberSpec(MaintenanceCost),
        ];
        MyriadSoulBannerArray.ScoreRecipe = context =>
            context.GetTrait(ArtifactMaterialTraits.Soul) *
            (0.55f + context.GetTrait(ArtifactMaterialTraits.FieldProjection) * 0.45f +
             context.GetTrait(ArtifactMaterialTraits.Devouring) * 0.25f +
             context.GetTrait(ArtifactMaterialTraits.Neg) * 0.15f);
        MyriadSoulBannerArray.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(AttackRange, 8f * context.scales.Range),
            ArtifactAbilityValue.Number(EffectRadius, 3.2f * context.scales.Range),
            ArtifactAbilityValue.Number(EffectDuration, 6f * context.scales.Duration),
            ArtifactAbilityValue.Number(DamageMultiplier, 0.13f * context.scales.Potency),
            ArtifactAbilityValue.Number(DrainAmount, 1.3f * context.scales.Potency),
            ArtifactAbilityValue.Number(StatusDuration, 1.4f * context.scales.Duration),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 15f, 4.5f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 4.5f)),
            ArtifactAbilityValue.Number(MaintenanceCost, ScaledCost(context, 0.48f)),
        ];
        MyriadSoulBannerArray.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.MyriadSoulBannerArray.Description"),
            ability.GetNumber(AttackRange), ability.GetNumber(EffectRadius),
            ability.GetNumber(DamageMultiplier), ability.GetNumber(EffectDuration));
        MyriadSoulBannerArray.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            tick_minimum_state = ArtifactControlState.Operating,
            tick_interval = 0.5f,
            tick_requires_activity = true,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => ability.GetNumber(EffectDuration),
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            ResolveMaintenanceCost = (_, ability) => ability.GetNumber(MaintenanceCost),
            Resource = SkillCastResources.Wakan,
            OnTick = ApplyMyriadSoulBannerArray,
            OnActivityEnded = EndArtifactConstruction,
        });
        MyriadSoulBannerArray.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.Point,
            activation_mode = ActiveAbilityActivationMode.Sustained,
            ai_weight = 7,
            ResolveRange = (_, ability) => ability.GetNumber(AttackRange),
            ResolveEffectRadius = (_, ability) => ability.GetNumber(EffectRadius),
            CanPrepare = CanPrepareFreeBody,
            CanUse = CanDeployInRange,
            TryUse = DeploySoulBannerArray,
        });
    }

    private static bool DeploySoulBannerArray(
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
            ArtifactBodyAnchorRef.Appearance("cloth", "focus"));
    }

    private static void ApplyMyriadSoulBannerArray(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry _,
        float interval)
    {
        float drain = ability.GetNumber(DrainAmount) * context.effect_scale;
        float duration = ability.GetNumber(StatusDuration);
        var carrier = ArtifactAbilityLifecycle.ResolveSkillContext(context);
        var contact = new ArtifactAreaContact((source, target, result) =>
        {
            using var scope = SkillCasterContextService.Enter(in carrier);
            result.Report(SpellEventKind.ResourceDrained, result.Drain(target, drain),
                ArtifactResultMark.Spirit);
            result.Status(source, target, StatusEffects.Weaken, duration, ArtifactResultMark.Bind, S.multiplier_damage, -.12f);
        });
        StartPaidArtifactArea(context, MyriadSoulBannerArray, ability, interval, "myriad_banner", contact,
            SoulComposition, SkillContext.DefaultStrength * ability.GetNumber(DamageMultiplier));
    }

    private static void ConfigureCommandingBannerField()
    {
        CommandingBannerField.name_key = "Cultiway.ArtifactAbility.CommandingBannerField";
        CommandingBannerField.SetSemantics(
            ArtifactSemantics.Delivery.Deployment,
            ArtifactSemantics.Delivery.Field,
            ArtifactSemantics.Effect.Amplification);
        CommandingBannerField.exclusivity = ArtifactAbilityExclusivity.CommandField;
        CommandingBannerField.manifestation_cost = 1.25f;
        CommandingBannerField.AddSynergies(
            ArtifactSemantics.Role.Support,
            ArtifactSemantics.Theme.Sound,
            ArtifactSemantics.Form.Sustain);
        CommandingBannerField.AddConflicts(ArtifactSemanticRules.Concealment);
        CommandingBannerField.minimum_score = 1f;
        CommandingBannerField.use_profile = new ArtifactUseProfile { support = 1f, offensive = 0.3f };
        CommandingBannerField.control_complexity = 0.4f;
        CommandingBannerField.thread_cost = 1;
        CommandingBannerField.parameter_schema =
        [
            NumberSpec(AttackRange), NumberSpec(EffectRadius), NumberSpec(EffectDuration),
            NumberSpec(StatusDuration), NumberSpec(DamageBonus), NumberSpec(Cooldown),
            NumberSpec(ActivationCost), NumberSpec(MaintenanceCost),
        ];
        CommandingBannerField.ScoreRecipe = context =>
            (context.GetTrait(ArtifactMaterialTraits.FieldProjection) +
             context.GetTrait(ArtifactMaterialTraits.Amplification) * 0.75f) *
            (0.5f + context.GetTrait(ArtifactMaterialTraits.Sound) * 0.25f +
             context.GetTrait(ArtifactMaterialTraits.Sustain) * 0.3f +
             context.GetTrait(ArtifactMaterialTraits.Pos) * 0.16f);
        CommandingBannerField.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(AttackRange, 7f * context.scales.Range),
            ArtifactAbilityValue.Number(EffectRadius, 3.4f * context.scales.Range),
            ArtifactAbilityValue.Number(EffectDuration, 7f * context.scales.Duration),
            ArtifactAbilityValue.Number(StatusDuration, 1.5f * context.scales.Duration),
            ArtifactAbilityValue.Number(DamageBonus, Mathf.Clamp(0.08f * context.scales.Potency, 0.08f, 0.42f)),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 16f, 5f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 3.8f)),
            ArtifactAbilityValue.Number(MaintenanceCost, ScaledCost(context, 0.38f)),
        ];
        CommandingBannerField.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.CommandingBannerField.Description"),
            ability.GetNumber(EffectRadius), ability.GetNumber(DamageBonus),
            ability.GetNumber(EffectDuration), ability.GetNumber(Cooldown));
        CommandingBannerField.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            tick_minimum_state = ArtifactControlState.Operating,
            tick_interval = 0.5f,
            tick_requires_activity = true,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => ability.GetNumber(EffectDuration),
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            ResolveMaintenanceCost = (_, ability) => ability.GetNumber(MaintenanceCost),
            Resource = SkillCastResources.Wakan,
            OnTick = ApplyCommandingBannerField,
            OnActivityEnded = EndArtifactConstruction,
        });
        CommandingBannerField.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat | ActiveAbilityChannel.World,
            target_mode = ActiveAbilityTargetMode.Point,
            activation_mode = ActiveAbilityActivationMode.Sustained,
            ai_weight = 5,
            ResolveRange = (_, ability) => ability.GetNumber(AttackRange),
            ResolveEffectRadius = (_, ability) => ability.GetNumber(EffectRadius),
            CanPrepare = CanPrepareFreeBody,
            CanUse = CanDeployInRange,
            TryUse = DeployCommandingBannerField,
        });
    }

    private static bool DeployCommandingBannerField(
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
            ArtifactBodyAnchorRef.Appearance("cloth", "focus"));
    }

    private static void ApplyCommandingBannerField(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry _,
        float interval)
    {
        float duration = ability.GetNumber(StatusDuration), damageBonus = ability.GetNumber(DamageBonus);
        var carrier = ArtifactAbilityLifecycle.ResolveSkillContext(context);
        var contact = new ArtifactAreaContact((source, target, result) =>
        {
            using var scope = SkillCasterContextService.Enter(in carrier);
            result.Status(source, target, StatusEffects.Enlighten, duration, ArtifactResultMark.Ward, S.multiplier_damage, damageBonus);
        }, CombatTargeting.TargetDisposition.Friendly);
        StartPaidArtifactArea(context, CommandingBannerField, ability, interval, "command_banner", contact,
            ElementComposition.Static.empty);
    }

    private static void ConfigureSpiritHostManifestation()
    {
        SpiritHostManifestation.name_key = "Cultiway.ArtifactAbility.SpiritHostManifestation";
        SpiritHostManifestation.SetSemantics(
            ArtifactSemantics.Effect.Summon,
            ArtifactSemantics.Theme.Soul,
            ArtifactSemantics.Effect.Storage);
        SpiritHostManifestation.exclusivity = ArtifactAbilityExclusivity.SpiritHost;
        SpiritHostManifestation.manifestation_cost = 1.6f;
        SpiritHostManifestation.AddSynergies(
            ArtifactSemantics.Theme.Soul,
            ArtifactSemantics.Effect.Storage,
            ArtifactSemantics.Form.Sustain);
        SpiritHostManifestation.AddConflicts(ArtifactSemanticRules.SoulPurification);
        SpiritHostManifestation.minimum_score = 1f;
        SpiritHostManifestation.use_profile = new ArtifactUseProfile { offensive = 0.75f, support = 0.35f };
        SpiritHostManifestation.control_complexity = 0.65f;
        SpiritHostManifestation.thread_cost = 2;
        SpiritHostManifestation.parameter_schema =
        [
            NumberSpec(AttackRange), NumberSpec(EffectDuration), NumberSpec(StorageCapacity),
            NumberSpec(StorePerTrigger), NumberSpec(StoredResourceCost), IntegerSpec(SummonCount),
            NumberSpec(Cooldown), NumberSpec(ActivationCost),
        ];
        SpiritHostManifestation.ScoreRecipe = context =>
            (context.GetTrait(ArtifactMaterialTraits.Soul) +
             context.GetTrait(ArtifactMaterialTraits.Storage) * 0.65f) *
            (0.5f + context.GetTrait(ArtifactMaterialTraits.Sustain) * 0.3f +
             context.GetTrait(ArtifactMaterialTraits.Spirituality) * 0.18f);
        SpiritHostManifestation.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(AttackRange, 8f * context.scales.Range),
            ArtifactAbilityValue.Number(EffectDuration, 8f * context.scales.Duration),
            ArtifactAbilityValue.Number(StorageCapacity, 8f * context.scales.Capacity),
            ArtifactAbilityValue.Number(StorePerTrigger, Mathf.Max(0.5f, context.scales.Potency * 0.75f)),
            ArtifactAbilityValue.Number(StoredResourceCost, 2f),
            ArtifactAbilityValue.Integer(SummonCount, Mathf.Clamp(Mathf.FloorToInt(context.scales.Capacity), 1, 5)),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 18f, 6f)),
            ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 3f)),
        ];
        SpiritHostManifestation.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.SpiritHostManifestation.Description"),
            ability.GetNumber(StorageCapacity), ability.GetNumber(StorePerTrigger),
            ability.GetInteger(SummonCount), ability.GetNumber(EffectDuration));
        SpiritHostManifestation.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            event_minimum_state = ArtifactControlState.Ready,
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => ability.GetNumber(EffectDuration),
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            Resource = SkillCastResources.Wakan,
            OnAttached = ConfigureSoulStorage,
            OnActivityEnded = EndArtifactConstruction,
        });
        SpiritHostManifestation.Handle<ArtifactKillEvent>(StoreSoulEssence);
        SpiritHostManifestation.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.ObjectOrPoint,
            activation_mode = ActiveAbilityActivationMode.Sustained,
            ai_weight = 6,
            ResolveRange = (_, ability) => ability.GetNumber(AttackRange),
            CanUse = CanUseWorldTargetInRange,
            HasSupply = CanManifestSpiritHost,
            CarriesBody = true,
            TryUse = ManifestSpiritHost,
        });
    }

    private static void ConfigureSoulStorage(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry _)
    {
        ref ArtifactStorageState storage = ref context.artifact.GetComponent<ArtifactStorageState>();
        ArtifactStorageOperations.Configure(ref storage, ArtifactStorageOperations.SoulEssence,
            ability.GetNumber(StorageCapacity));
    }

    private static void StoreSoulEssence(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactKillEvent evt)
    {
        if (evt.Victim == null) return;
        ref ArtifactStorageState storage = ref context.artifact.GetComponent<ArtifactStorageState>();
        float stored = ArtifactStorageOperations.Store(
            ref storage,
            ArtifactStorageOperations.SoulEssence,
            ability.GetNumber(StorePerTrigger) * context.effect_scale);
        if (stored > 0f)
        {
            ArtifactAreaDrawing.React(context, SpiritHostManifestation, ability.instance_id,
                new SpellEvent(SpellEventKind.ResourceDrained, SpatialActorPose.Foot(evt.Victim), evt.Victim.id, stored),
                ArtifactResultMark.Spirit, SpatialActorPose.Foot(evt.Victim));
            ArtifactAbilityVisuals.Emit(
                context,
                ability,
                runtime,
                ArtifactVisualChannels.Drain,
                new Vector3(evt.Victim.current_position.x, evt.Victim.current_position.y, evt.Victim.position_height + .18f),
                target: evt.Victim, intensity: stored);
        }
    }

    private static bool CanManifestSpiritHost(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability)
    {
        if (!context.artifact.TryGetComponent(out ArtifactStorageState storage)) return false;
        return ArtifactStorageOperations.GetAmount(storage, ArtifactStorageOperations.SoulEssence) >=
               ability.GetNumber(StoredResourceCost);
    }

    private static bool ManifestSpiritHost(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin)
    {
        Vector3 point = context.Battle != null ? (Vector3)context.Battle.Centre : TargetPosition(target);
        Vector2 center = new(Mathf.Floor(point.x) + .5f, Mathf.Floor(point.y) + .5f);
        BaseSimObject victim = target.Object;
        float cost = ability.GetNumber(StoredResourceCost);
        if (context.Battle != null) return Summon();
        if (!SpiritHostConstruction.Start(context, target, origin, center, Summon)) return false;
        ArtifactAbilityLifecycle.BeginTimedActivity(ref runtime, center);
        return true;

        bool Summon()
        {
            if (context.artifact.IsNull) return Spawn();
            ref ArtifactStorageState storage = ref context.artifact.GetComponent<ArtifactStorageState>();
            float taken = ArtifactStorageOperations.Take(ref storage, ArtifactStorageOperations.SoulEssence, cost);
            if (taken >= cost && Spawn()) return true;
            ArtifactStorageOperations.Store(ref storage, ArtifactStorageOperations.SoulEssence, taken);
            return false;
        }

        bool Spawn() => ArtifactSummonService.SummonSpirits(context, ability.instance_id, center, victim,
                    ability.GetInteger(SummonCount), ability.GetNumber(EffectDuration), ability.GetNumber(StorePerTrigger),
                    spirit =>
                    {
                        var body = ArtifactAreaDrawing.BeginBody(context, SpiritHostManifestation, ability.instance_id,
                            center, .62f);
                        body?.Pulse(World.world.getCurWorldTime());
                        ArtifactAreaDrawing.Show(context, SpiritHostManifestation,
                            new SpellEvent(SpellEventKind.Arrived, SpatialActorPose.Foot(spirit), spirit.id),
                            ArtifactResultMark.Summon);
                    }) > 0;
    }

    private static void ConfigureBannerAbilityVisuals()
    {
        ArtifactLocalVisualCue harvest = new(ArtifactLocalVisualKind.SoulGathering)
        {
            anchor = ArtifactVisualAnchorKind.Point,
            color_role = ArtifactVisualColorRole.Glow,
            scale = .075f,
            alpha = .88f,
            loop = false,
        };
        SpiritHostManifestation.Visualize(
            Theme(SkillVfxElements.Entropy.AccentColor)
                .Signal(
                    ArtifactVisualChannels.Drain,
                    harvest,
                    .52f,
                    "artifact.spirit_host.harvest",
                    ArtifactVisualStackPolicy.MergeIntensity
                )
        );
    }
}
