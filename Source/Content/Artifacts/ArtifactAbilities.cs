using Cultiway.Abstract;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Events;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.General;
using strings;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>
/// 基础法器能力。能力只声明组合规则、参数、启动入口和领域事件处理，持续空间运动由 SkillExecution 驱动。
/// </summary>
[Dependency(typeof(CultivationSemantics), typeof(ArtifactAtoms), typeof(ArtifactSkillExecutions),
    typeof(StatusEffects), typeof(SkillVfxElements), typeof(SkillCastResources))]
public partial class ArtifactAbilities : ExtendLibrary<ArtifactAbilityAsset, ArtifactAbilities>
{
    private const string DamageMultiplier = "damage_multiplier";
    private const string FlightSpeed = "flight_speed";
    private const string AttackRange = "attack_range";
    private const string TurnRate = "turn_rate";
    private const string PierceDistance = "pierce_distance";
    private const string Cooldown = "cooldown";
    private const string LegacyReadyAt = "ready_at";
    private const string ProgressBonus = "progress_bonus";
    private const string DurationMultiplier = "duration_multiplier";
    private const string QualityBonus = "quality_bonus";
    private const string OpeningCount = "opening_count";
    /// <summary>飞行原件和器物发出的投射物使用相同的可选参数。</summary>
    private static ArtifactAbilityValueSpec[] FlightSpecs =>
    [
        LayoutSpec,
        new ArtifactAbilityValueSpec { key = OpeningCount, kind = ArtifactAbilityValueKind.Integer },
        new ArtifactAbilityValueSpec { key = OpeningTogether, kind = ArtifactAbilityValueKind.Boolean },
    ];

    /// <summary>原料的分化能力决定投影数，共鸣足够时同拍离阵。</summary>
    private static ArtifactAbilityValue[] ComposeFlight(ArtifactAbilityComposeContext context)
    {
        float quantity = context.GetTrait(ArtifactMaterialTraits.Quantity);
        return
        [
            ComposeLayout(context),
            ArtifactAbilityValue.Integer(OpeningCount,
                Mathf.Clamp(1 + Mathf.RoundToInt(quantity * 10f), 1, SpellRingFormation.MaximumOpeningCount)),
            ArtifactAbilityValue.Boolean(OpeningTogether, context.GetTrait(ArtifactMaterialTraits.Resonance) >= quantity),
        ];
    }

    /// <summary>由炼制材料决定的候发阵形，旧器物缺省沿用环阵。</summary>
    private const string OpeningLayout = "opening_layout";
    private const string OpeningTogether = "opening_together";

    /// <summary>主动持续攻击能力；驱动法器加速追踪并反复穿刺敌人，可连续换目标并按施法伤害与法器倍率结算。</summary>
    public static ArtifactAbilityAsset FlyingSwordAttack { get; private set; }

    /// <summary>炼丹生产被动；增加工序进度、缩短炼制耗时并提高成丹品质。</summary>
    public static ArtifactAbilityAsset DingAlchemyAssist { get; private set; }

    protected override bool AutoRegisterAssets() => true;
    protected override string Prefix() => "Cultiway.ArtifactAbility";

    protected override void OnInit()
    {
        ConfigureInscription();
        ConfigureFlyingSwordAttack();
        ConfigureDingAlchemyAssist();
        ConfigureGuardianWard();
        ConfigureMirrorInsight();
        ConfigureVitalityRenewal();
        ConfigureSpiritReservoir();
        ConfigureSuppressionField();
        ConfigureShapeAbilities();
        ConfigureVehicleAbilities();
        ConfigureSectAbilities();
        ConfigureSpiritAbilities();
        ConfigureVisuals();
    }

    private static void ConfigureFlyingSwordAttack()
    {
        FlyingSwordAttack.name_key = "Cultiway.ArtifactAbility.FlyingSwordAttack";
        FlyingSwordAttack.SetSemantics(ArtifactSemantics.Theme.Space);
        FlyingSwordAttack.exclusivity = ArtifactAbilityExclusivity.SpatialAttack;
        FlyingSwordAttack.minimum_score = 1f;
        FlyingSwordAttack.use_profile = new ArtifactUseProfile { offensive = 1f };
        FlyingSwordAttack.control_complexity = 0.35f;
        FlyingSwordAttack.thread_cost = 1;
        FlyingSwordAttack.parameter_schema =
        [
            NumberSpec(DamageMultiplier),
            NumberSpec(FlightSpeed),
            NumberSpec(AttackRange),
            NumberSpec(TurnRate),
            NumberSpec(PierceDistance),
            NumberSpec(Cooldown),
            .. FlightSpecs,
        ];
        // 旧蓝图曾把冷却时间保存在能力私有状态中；仅保留可选规格用于读取，运行时统一使用生命周期冷却。
        FlyingSwordAttack.state_schema =
        [
            new ArtifactAbilityValueSpec
            {
                key = LegacyReadyAt,
                kind = ArtifactAbilityValueKind.Number,
            },
        ];
        FlyingSwordAttack.ScoreRecipe = context =>
        {
            float flight = context.GetTrait(ArtifactMaterialTraits.PiercingFlight);
            return flight * (1f +
                             context.GetTrait(ArtifactMaterialTraits.Mobility) * 0.12f +
                             context.GetTrait(ArtifactMaterialTraits.Spirituality) * 0.06f);
        };
        FlyingSwordAttack.ComposeParameters = context =>
        {
            int quality = Quality(context);
            float edge = Mathf.Min(6f, context.GetTrait(ArtifactMaterialTraits.Edge));
            float mobility = Mathf.Min(6f, context.GetTrait(ArtifactMaterialTraits.Mobility));
            float spirituality = Mathf.Min(6f, context.GetTrait(ArtifactMaterialTraits.Spirituality));
            return
            [
                ArtifactAbilityValue.Number(
                    DamageMultiplier,
                    0.75f + quality * 0.05f + edge * 0.06f + spirituality * 0.025f),
                ArtifactAbilityValue.Number(FlightSpeed, 17f + quality * 0.3f + mobility * 2.2f),
                ArtifactAbilityValue.Number(AttackRange, 15f + quality * 0.2f + spirituality * 1.2f),
                ArtifactAbilityValue.Number(TurnRate, 160f + quality * 2f + mobility * 16f),
                ArtifactAbilityValue.Number(PierceDistance, 2f + quality * 0.035f + edge * 0.12f),
                ArtifactAbilityValue.Number(
                    Cooldown,
                    Mathf.Max(0.8f, 3.4f - quality * 0.055f - mobility * 0.08f)),
                .. ComposeFlight(context),
            ];
        };
        FlyingSwordAttack.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.FlyingSwordAttack.Description"),
            ability.GetNumber(DamageMultiplier),
            ability.GetNumber(FlightSpeed) * ArtifactSpatialAttackExecution.BaseSpeedMultiplier,
            ability.GetNumber(AttackRange),
            ability.GetNumber(TurnRate) * ArtifactSpatialAttackExecution.TurnRateMultiplier,
            ability.GetNumber(PierceDistance),
            ability.GetNumber(Cooldown),
            (FlightOpeningCount(ability) > 1 ? FormationLabel(ability) : "") +
            LM.Get("Cultiway.ArtifactAbility.FlyingSwordAttack.Opening." + (
                FlightOpeningCount(ability) == 1 ? "Orbit" : FlightOpeningTogether(ability) ? "Together" : "InOrder")),
            FlightOpeningCount(ability));
        FlyingSwordAttack.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
        });
        FlyingSwordAttack.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.Object,
            activation_mode = ActiveAbilityActivationMode.Sustained,
            ai_weight = 8,
            ResolveRange = (_, ability) => ability.GetNumber(AttackRange),
            CanPrepare = CanPrepareFlyingSword,
            CanUse = CanLaunchFlyingSword,
            CarriesBody = true,
            TryUse = LaunchFlyingSword,
        });
    }

    /// <summary>阵形只在炼制时确定，恢复原件直接读取已存参数。</summary>
    private static ArtifactAbilityValueSpec LayoutSpec => new() { key = OpeningLayout, kind = ArtifactAbilityValueKind.Integer };

    /// <summary>按材料倾向选择展开姿态，同一份原料的不同投射能力沿用同一规则。</summary>
    private static ArtifactAbilityValue ComposeLayout(ArtifactAbilityComposeContext context)
    {
        float best = 0f;
        SwarmLayout from = SwarmLayout.Ring;
        Consider(ArtifactMaterialTraits.Mobility, SwarmLayout.Wings);
        Consider(ArtifactMaterialTraits.Resonance, SwarmLayout.Halo);
        Consider(ArtifactMaterialTraits.FieldProjection, SwarmLayout.Dome);
        Consider(ArtifactMaterialTraits.Spirituality, SwarmLayout.Spiral);
        Consider(ArtifactMaterialTraits.Capacity, SwarmLayout.Ranks);
        Consider(ArtifactMaterialTraits.Volatility, SwarmLayout.Funnel);
        Consider(ArtifactMaterialTraits.Edge, SwarmLayout.Arc);
        return ArtifactAbilityValue.Integer(OpeningLayout, (int)from);

        void Consider(string key, SwarmLayout layout)
        {
            float value = context.GetTrait(key);
            if (value <= best) return;
            best = value;
            from = layout;
        }
    }

    /// <summary>炼制、实战和演武使用一致的阵形编号。</summary>
    private static SwarmLayout LayoutOf(ArtifactAbilityInstance ability)
    {
        foreach (var value in ability.parameters)
            if (value.key == OpeningLayout && (uint)value.integer <= (uint)SwarmLayout.Arc)
                return (SwarmLayout)value.integer;
        return SwarmLayout.Ring;
    }

    /// <summary>物品详情沿用术式的阵形名称。</summary>
    private static string FormationLabel(ArtifactAbilityInstance ability) => LayoutOf(ability) == SwarmLayout.Ring ? "" :
        LM.Get("Cultiway.SpellDetails.swarm." + LayoutOf(ability)) + " → ";

    /// <summary>组装一次御器的候发规则，真器身算作第一份。</summary>
    internal static SpellSwarm FlightFormation(ArtifactAbilityInstance ability)
    {
        int count = FlightOpeningCount(ability);
        return count < 2 ? null : SpellSwarm.ForBodies(count, LayoutOf(ability),
            FlightOpeningTogether(ability) ? count : 1, SpellRingFormation.MinimumBeat, 310);
    }

    internal static int FlightOpeningCount(ArtifactAbilityInstance ability)
    {
        foreach (var parameter in ability.parameters)
            if (parameter.key == OpeningCount)
                return Mathf.Clamp(parameter.integer, 1, SpellRingFormation.MaximumOpeningCount);
        return 1;
    }

    internal static bool FlightOpeningTogether(ArtifactAbilityInstance ability)
    {
        foreach (var parameter in ability.parameters)
            if (parameter.key == OpeningTogether) return parameter.boolean;
        return false;
    }

    private static void ConfigureDingAlchemyAssist()
    {
        DingAlchemyAssist.name_key = "Cultiway.ArtifactAbility.DingAlchemyAssist";
        DingAlchemyAssist.SetSemantics(ArtifactSemantics.Craft.Alchemy);
        DingAlchemyAssist.exclusivity = ArtifactAbilityExclusivity.AlchemyAssist;
        DingAlchemyAssist.minimum_score = 1f;
        DingAlchemyAssist.use_profile = new ArtifactUseProfile { production = 1f };
        DingAlchemyAssist.control_complexity = 0.2f;
        DingAlchemyAssist.parameter_schema =
        [
            IntegerSpec(ProgressBonus),
            NumberSpec(DurationMultiplier),
            IntegerSpec(QualityBonus),
        ];
        DingAlchemyAssist.ScoreRecipe = context =>
        {
            float vessel = context.GetTrait(ArtifactMaterialTraits.AlchemyVessel);
            return vessel * (1f +
                             context.GetTrait(ArtifactMaterialTraits.Alchemy) * 0.16f +
                             context.GetTrait(ArtifactMaterialTraits.Capacity) * 0.08f);
        };
        DingAlchemyAssist.ComposeParameters = context =>
        {
            int quality = Quality(context);
            float alchemy = Mathf.Min(6f, context.GetTrait(ArtifactMaterialTraits.Alchemy));
            float stability = context.GetTrait(ArtifactMaterialTraits.Stability);
            float spirituality = Mathf.Min(6f, context.GetTrait(ArtifactMaterialTraits.Spirituality));
            return
            [
                ArtifactAbilityValue.Integer(ProgressBonus, 1 + quality / 10 + Mathf.FloorToInt(alchemy * 0.5f)),
                ArtifactAbilityValue.Number(
                    DurationMultiplier,
                    Mathf.Max(0.32f, 0.9f - quality * 0.01f - alchemy * 0.025f - stability * 0.08f)),
                ArtifactAbilityValue.Integer(
                    QualityBonus,
                    1 + quality / 14 + Mathf.FloorToInt(spirituality * 0.25f + stability)),
            ];
        };
        DingAlchemyAssist.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.DingAlchemyAssist.Description"),
            ability.GetInteger(ProgressBonus),
            ability.GetNumber(DurationMultiplier),
            ability.GetInteger(QualityBonus));
        DingAlchemyAssist.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            event_minimum_state = ArtifactControlState.Operating,
        });
        DingAlchemyAssist.Handle<ArtifactProductionStepEvent>(
            (_, _, _, evt) => evt.Process == ArtifactProductionProcesses.Alchemy,
            ApplyAlchemyStepAssist);
        DingAlchemyAssist.Handle<ArtifactProductionResultEvent>(
            (_, _, _, evt) => evt.Process == ArtifactProductionProcesses.Alchemy,
            ApplyAlchemyResultAssist);
    }

    private static bool CanPrepareFlyingSword(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ArtifactAbilityRuntimeEntry runtime,
        BaseSimObject target)
    {
        return (target == null || !target.isRekt()) &&
               !context.artifact.HasComponent<ArtifactIndependentMotion>();
    }

    private static bool CanLaunchFlyingSword(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target)
    {
        if (target.Object == null || target.Object.isRekt()) return false;
        if (context.artifact.HasComponent<ArtifactIndependentMotion>() ||
            context.artifact.HasComponent<SkillExecutionBodyLease>()) return false;

        Actor controller = context.controller.GetComponent<ActorBinder>().Actor;
        Actor carrier = context.ResolveCarrierActor();
        float range = ability.GetNumber(AttackRange) + target.Object.stats[S.size];
        Vector3 origin = carrier != controller
            ? carrier.GetSimPos()
            : ArtifactYuanshenControlService.ResolveOrigin(controller, context.artifact);
        return Toolbox.SquaredDistVec2Float(
                   origin,
                   target.Object.current_position) <=
               range * range;
    }

    private static bool LaunchFlyingSword(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin)
    {
        Entity artifact = context.artifact;
        if (!ArtifactSpatialAttackLauncher.TryLaunch(
                context,
                new ArtifactSpatialAttackLaunchRequest
                {
                    target = target.Object,
                    ability_id = FlyingSwordAttack.id,
                    attack_kingdom = target.AttackKingdom,
                    mode = ArtifactSpatialAttackMode.ContinuousHunt,
                    opening = SpellOpening.Orbit,
                    formation = FlightFormation(ability),
                    strength = SkillContext.DefaultStrength * ability.GetNumber(DamageMultiplier),
                    speed = ability.GetNumber(FlightSpeed) * ArtifactSpatialAttackExecution.BaseSpeedMultiplier,
                    turn_rate = ability.GetNumber(TurnRate) * ArtifactSpatialAttackExecution.TurnRateMultiplier,
                    control_range = ability.GetNumber(AttackRange),
                    pierce_distance = ability.GetNumber(PierceDistance),
                    repeat_cooldown = ability.GetNumber(Cooldown),
                    trail_tint = ArtifactAbilityVisuals.ResolveTheme(artifact, FlyingSwordAttack.visual).glow,
                },
                out Entity execution))
        {
            return false;
        }

        ArtifactAbilityLifecycle.BindExecution(ref runtime, execution);
        return true;
    }

    private static void ApplyAlchemyStepAssist(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactProductionStepEvent evt)
    {
        evt.ProgressGain += ability.GetInteger(ProgressBonus);
        evt.Duration *= ability.GetNumber(DurationMultiplier);
        evt.Feedback.Record(context, ability, runtime, ability.GetInteger(ProgressBonus));
    }

    private static void ApplyAlchemyResultAssist(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactProductionResultEvent evt)
    {
        evt.QualityBonus += ability.GetInteger(QualityBonus);
        evt.Feedback.Record(context, ability, runtime, ability.GetInteger(QualityBonus));
    }

    private static int Quality(ArtifactAbilityComposeContext context)
    {
        return context.recipe.quality_stage * 9 + context.recipe.quality_level;
    }

    private static ArtifactAbilityValueSpec NumberSpec(string key)
    {
        return new ArtifactAbilityValueSpec { key = key, kind = ArtifactAbilityValueKind.Number, required = true };
    }

    private static ArtifactAbilityValueSpec IntegerSpec(string key)
    {
        return new ArtifactAbilityValueSpec { key = key, kind = ArtifactAbilityValueKind.Integer, required = true };
    }
}
