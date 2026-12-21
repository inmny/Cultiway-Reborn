using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Components;
using Cultiway.Content.Events;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using NeoModLoader.General;
using UnityEngine;
using System;
using Cultiway.Content.Visuals;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Visuals;

namespace Cultiway.Content;

public partial class ArtifactAbilities
{
    private const string PulsesRemaining = "pulses_remaining";
    private const string ResonanceRestore = "resonance_restore";
    private const float PearlInterval = .22f;
    internal const float PearlBaseMultiplier = .32f;

    /// <summary>一轮五行直接使用已登记的基础术，器物只接管出手点和节拍。</summary>
    internal static readonly (string Id, SpellRecipe Recipe, float Range)[] PearlShots =
    [
        ("v4.ricochet_needle", PearlShot(RicochetNeedleV4.Recipe),
            RicochetNeedleCast.Range),
        ("v4.bouncing_seed", PearlShot(BouncingSeedV4.Recipe), BouncingSeedCast.Range),
        ("v4.water_orb", PearlShot(WaterOrbV4.Recipe), WaterOrbCast.Range),
        (SpellV4Content.FireballId, PearlShot(SpellV4Content.Fireball), SpellV4Content.PlainFire.Range),
        ("v4.lob_stone", PearlShot(RoundThrowV4.LobStone), LobStoneCast.Range),
    ];

    /// <summary>充能护体被动；维持可自动恢复的护盾池，吸收持有者受到的伤害。</summary>
    public static ArtifactAbilityAsset CelestialPearlGuard { get; private set; }

    /// <summary>按金木水火土轮流从珠芯投出基础术。</summary>
    public static ArtifactAbilityAsset FivePhasePearlStrike { get; private set; }

    /// <summary>施法共鸣被动；角色施法后按实际发射数量恢复灵气，并受计数上限与冷却限制。</summary>
    public static ArtifactAbilityAsset LinkedPearlResonance { get; private set; }

    private static void ConfigureCelestialPearlGuard()
    {
        CelestialPearlGuard.name_key = "Cultiway.ArtifactAbility.CelestialPearlGuard";
        CelestialPearlGuard.SetSemantics(
            ArtifactSemantics.Effect.Shield,
            ArtifactSemantics.Motion.Orbit,
            ArtifactSemantics.Effect.Resonance);
        CelestialPearlGuard.exclusivity = ArtifactAbilityExclusivity.RechargingShield;
        CelestialPearlGuard.manifestation_cost = 1.05f;
        CelestialPearlGuard.AddSynergies(
            ArtifactSemantics.Effect.Ward,
            ArtifactSemantics.Effect.Resonance,
            ArtifactSemantics.Form.Sustain);
        CelestialPearlGuard.AddConflicts(ArtifactSemanticRules.BodyDeployment);
        CelestialPearlGuard.minimum_score = 1f;
        CelestialPearlGuard.use_profile = new ArtifactUseProfile { defensive = 1f, support = 0.2f };
        CelestialPearlGuard.control_complexity = 0.28f;
        CelestialPearlGuard.parameter_schema = [NumberSpec(ShieldCapacity), NumberSpec(ShieldRegen)];
        CelestialPearlGuard.state_schema =
        [
            new ArtifactAbilityValueSpec
            {
                key = ShieldCurrent,
                kind = ArtifactAbilityValueKind.Number,
                required = true,
            },
        ];
        CelestialPearlGuard.ScoreRecipe = context =>
            (context.GetTrait(ArtifactMaterialTraits.Ward) +
             context.GetTrait(ArtifactMaterialTraits.Resonance) * 0.55f) *
            (0.55f + context.GetTrait(ArtifactMaterialTraits.Sustain) * 0.3f +
             context.GetTrait(ArtifactMaterialTraits.Mobility) * 0.2f +
             context.GetTrait(ArtifactMaterialTraits.Spirituality) * 0.14f);
        CelestialPearlGuard.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(ShieldCapacity, 22f * context.scales.Capacity * context.scales.Potency),
            ArtifactAbilityValue.Number(ShieldRegen, 2.6f * context.scales.Efficiency * context.scales.Duration),
        ];
        CelestialPearlGuard.ComposeInitialState = context =>
        [
            ArtifactAbilityValue.Number(
                ShieldCurrent,
                22f * context.scales.Capacity * context.scales.Potency),
        ];
        CelestialPearlGuard.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.CelestialPearlGuard.Description"),
            ability.GetNumber(ShieldCapacity), ability.GetNumber(ShieldRegen));
        CelestialPearlGuard.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            event_minimum_state = ArtifactControlState.Ready,
            tick_minimum_state = ArtifactControlState.Operating,
            tick_interval = 0.5f,
            OnAttached = ClampRecoveringShield,
            CanTick = (_, ability, runtime) =>
                runtime.GetNumber(ShieldCurrent) < ability.GetNumber(ShieldCapacity),
            OnTick = RechargeArtifactShield,
        });
        CelestialPearlGuard.Handle<ArtifactIncomingDamageEvent>(
            (_, _, runtime, evt) => evt.Damage > 0f && runtime.GetNumber(ShieldCurrent) > 0f,
            AbsorbWithRecoveringShield);
    }

    private static void ConfigureFivePhasePearlStrike()
    {
        FivePhasePearlStrike.name_key = "Cultiway.ArtifactAbility.FivePhasePearlStrike";
        FivePhasePearlStrike.SetSemantics(
            ArtifactSemantics.Delivery.Projection,
            ArtifactSemantics.Theme.Elemental,
            ArtifactSemantics.Effect.MultiHit);
        FivePhasePearlStrike.exclusivity = ArtifactAbilityExclusivity.ElementalBarrage;
        FivePhasePearlStrike.manifestation_cost = 1.25f;
        FivePhasePearlStrike.AddSynergies(
            ArtifactSemantics.Effect.Resonance,
            ArtifactSemantics.Delivery.Projection,
            ArtifactSemantics.Theme.Elemental);
        FivePhasePearlStrike.AddConflicts(ArtifactSemanticRules.SingleHeavyStrike);
        FivePhasePearlStrike.minimum_score = 1f;
        FivePhasePearlStrike.use_profile = new ArtifactUseProfile { offensive = 0.95f };
        FivePhasePearlStrike.control_complexity = 0.42f;
        FivePhasePearlStrike.thread_cost = 1;
        FivePhasePearlStrike.parameter_schema =
        [
            NumberSpec(AttackRange), NumberSpec(DamageMultiplier),
            IntegerSpec(PulseCount), LayoutSpec, NumberSpec(EffectDuration), NumberSpec(Cooldown),
            NumberSpec(ActivationCost),
            // 旧法珠存过圆面半径，读入原件时仍允许这项参数。
            new ArtifactAbilityValueSpec { key = EffectRadius, kind = ArtifactAbilityValueKind.Number, required = false },
        ];
        FivePhasePearlStrike.state_schema =
        [
            new ArtifactAbilityValueSpec
            {
                key = PulsesRemaining,
                kind = ArtifactAbilityValueKind.Integer,
                required = true,
            },
        ];
        FivePhasePearlStrike.ScoreRecipe = context =>
            (context.GetTrait(ArtifactMaterialTraits.Projection) +
             context.GetTrait(ArtifactMaterialTraits.Resonance) * 0.52f) *
            (0.52f + context.GetTrait(ArtifactMaterialTraits.Spirituality) * 0.24f +
             context.GetTrait(ArtifactMaterialTraits.Volatility) * 0.22f);
        FivePhasePearlStrike.ComposeParameters = context =>
        {
            int pulses = Mathf.Clamp(Mathf.FloorToInt(context.scales.Capacity) + 2, PearlShots.Length, 8);
            return
            [
                ArtifactAbilityValue.Number(AttackRange, 9f * context.scales.Range),
                ArtifactAbilityValue.Number(DamageMultiplier, PearlBaseMultiplier * context.scales.Potency),
                ArtifactAbilityValue.Integer(PulseCount, pulses),
                ComposeLayout(context),
                ArtifactAbilityValue.Number(EffectDuration, pulses * PearlInterval + .15f),
                ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 9.5f, 2.8f)),
                ArtifactAbilityValue.Number(ActivationCost, ScaledCost(context, 3.5f)),
            ];
        };
        FivePhasePearlStrike.ComposeInitialState = _ =>
            [ArtifactAbilityValue.Integer(PulsesRemaining, 0)];
        FivePhasePearlStrike.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.FivePhasePearlStrike.Description"),
            ability.GetNumber(AttackRange), PearlShotCount(ability),
            ability.GetNumber(DamageMultiplier) / PearlBaseMultiplier);
        FivePhasePearlStrike.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            tick_minimum_state = ArtifactControlState.Operating,
            tick_interval = PearlInterval,
            tick_requires_activity = true,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
            ResolveDuration = (_, ability) => ability.GetNumber(EffectDuration) +
                (PearlShotCount(ability) - ability.GetInteger(PulseCount)) * PearlInterval + .25f,
            ResolveActivationCost = (_, ability) => ability.GetNumber(ActivationCost),
            Resource = SkillCastResources.Wakan,
            CanTick = (_, _, runtime) => runtime.GetInteger(PulsesRemaining) > 0,
            OnTick = PulseFivePhasePearlStrike,
            OnActivityEnded = EndFivePhasePearlStrike,
        });
        FivePhasePearlStrike.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.ObjectOrPoint,
            activation_mode = ActiveAbilityActivationMode.Sustained,
            ai_weight = 8,
            ResolveRange = (_, ability) => ability.GetNumber(AttackRange),
            CanUse = CanUseWorldTargetInRange,
            Projection = ProjectPearls,
            TryUse = BeginFivePhasePearlStrike,
        });
    }

    private static bool BeginFivePhasePearlStrike(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin _)
    {
        Vector3 point = TargetPosition(target);
        runtime.SetInteger(PulsesRemaining, PearlShotCount(ability));
        ArtifactAreaDrawing.BeginBody(context, FivePhasePearlStrike, ability.instance_id, point,
            element: MaterialComposition(context));
        ArtifactAbilityLifecycle.BeginTimedActivity(
            ref runtime,
            point,
            point - ControllerPosition(context));
        runtime.next_tick_at = runtime.activity_started_at + PearlInterval;
        return true;
    }

    /// <summary>沿用基础术的作用和画法，从真实珠面起手。</summary>
    private static SpellRecipe PearlShot(SpellRecipe basis) =>
        RecipeComposer.Compose(basis, new SpellAffix { Origin = SpellOrigins.AtSource, Windup = 0f, Trajectory = basis.ElevatedTrajectory });

    /// <summary>从同一珠面展开，最后收在珠身周围。每份仍沿用各自基础术的投送方式。</summary>
    internal static SpellSwarm PearlFormation(ArtifactAbilityInstance ability)
    {
        var formation = SpellSwarm.ForBodies(PearlShotCount(ability), LayoutOf(ability), 1,
            Mathf.RoundToInt(PearlInterval * 1000f), 310);
        formation.Extent = 5;
        return formation;
    }

    /// <summary>旧法珠再次发动时也至少轮转完整一轮。</summary>
    internal static int PearlShotCount(ArtifactAbilityInstance ability) =>
        Mathf.Max(PearlShots.Length, ability.GetInteger(PulseCount));

    private static ArtifactProjection[] ProjectPearls(ArtifactAbilityInstance ability)
    {
        var formation = PearlFormation(ability);
        var rows = new ArtifactProjection[formation.Count];
        float scale = ability.GetNumber(DamageMultiplier) / PearlBaseMultiplier;
        for (int i = 0; i < rows.Length; i++)
        {
            var row = PearlShots[i % PearlShots.Length];
            rows[i] = new ArtifactProjection(row.Id, formation.Assign(row.Recipe, i), row.Range, scale);
        }
        return rows;
    }

    /// <summary>珠面就绪后一次排好全部候发位。只有确实离阵的法体才报告出手和接触。</summary>
    private static void PulseFivePhasePearlStrike(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        float _)
    {
        int remaining = runtime.GetInteger(PulsesRemaining);
        Vector2 target = runtime.activity_position;
        Actor carrier = Controller(context);
        var body = ArtifactAreaDrawing.BeginBody(context, FivePhasePearlStrike, ability.instance_id, target,
            element: MaterialComposition(context));
        double now = World.world.getCurWorldTime();
        if (body == null || !body.TrySampleOutlet(now, out Vector3 source)) return;

        var follow = context.Follow;
        if (follow == null) return;
        var original = follow.Order;
        var data = original.RuntimeData;
        var shots = ProjectPearls(ability);
        data.EffectScale = shots[0].Scale;
        var order = new ActiveAbilityTarget(null, target, attackKingdom: original.AttackKingdom,
            runtimeData: data, worldScope: original.WorldScope);
        var formation = PearlFormation(ability);
        int first = formation.Count - remaining;
        for (int index = first; index < formation.Count; index++)
        {
            var plan = shots[index];
            var shot = WorldSpellCast.Project(plan.Id, plan.Recipe, carrier, source, order,
                FivePhasePearlStrike.id, () => !body.Closing,
                () => body.TrySampleOutlet(World.world.getCurWorldTime(), out var outlet) ? outlet : null,
                range: plan.Range);
            if (shot == null) continue;
            follow.TrackProjectile(shot, () => body.Pulse(World.world.getCurWorldTime()));
        }
        runtime.SetInteger(PulsesRemaining, 0);
        runtime.activity_until = now + SpellRingFormation.FirstRelease + formation.Delay(formation.Count - 1) * .001d + .15d;
    }

    private static void EndFivePhasePearlStrike(
        ArtifactAbilityExecutionContext _,
        ArtifactAbilityInstance __,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactAbilityEndReason ___)
    {
        runtime.SetInteger(PulsesRemaining, 0);
    }

    private static void ConfigureLinkedPearlResonance()
    {
        LinkedPearlResonance.name_key = "Cultiway.ArtifactAbility.LinkedPearlResonance";
        LinkedPearlResonance.SetSemantics(ArtifactSemantics.Effect.Resonance, ArtifactSemantics.Resource.Reserve);
        LinkedPearlResonance.exclusivity = ArtifactAbilityExclusivity.SkillCastResonance;
        LinkedPearlResonance.manifestation_cost = 0.9f;
        LinkedPearlResonance.AddSynergies(
            ArtifactSemantics.Effect.Resonance,
            ArtifactSemantics.Resource.Spirituality,
            ArtifactSemantics.Form.Sustain);
        LinkedPearlResonance.minimum_score = 1f;
        LinkedPearlResonance.use_profile = new ArtifactUseProfile { support = 0.65f, cultivate = 0.55f };
        LinkedPearlResonance.control_complexity = 0.2f;
        LinkedPearlResonance.parameter_schema =
        [
            NumberSpec(ResonanceRestore), IntegerSpec(EffectCount), NumberSpec(Cooldown),
        ];
        LinkedPearlResonance.ScoreRecipe = context =>
            context.GetTrait(ArtifactMaterialTraits.Resonance) *
            (0.6f + context.GetTrait(ArtifactMaterialTraits.Spirituality) * 0.32f +
             context.GetTrait(ArtifactMaterialTraits.Sustain) * 0.2f +
             context.GetTrait(ArtifactMaterialTraits.Capacity) * 0.12f);
        LinkedPearlResonance.ComposeParameters = context =>
        [
            ArtifactAbilityValue.Number(ResonanceRestore, 1.6f * context.scales.Efficiency),
            ArtifactAbilityValue.Integer(EffectCount, Mathf.Clamp(Mathf.FloorToInt(context.scales.Capacity) + 1, 2, 8)),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(context, 2.4f, 0.7f)),
        ];
        LinkedPearlResonance.DescribeInstance = ability => string.Format(
            LM.Get("Cultiway.ArtifactAbility.LinkedPearlResonance.Description"),
            ability.GetNumber(ResonanceRestore), ability.GetInteger(EffectCount),
            ability.GetNumber(Cooldown));
        LinkedPearlResonance.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            event_minimum_state = ArtifactControlState.Ready,
            event_consumes_trigger = true,
            ResolveCooldown = (_, ability) => ability.GetNumber(Cooldown),
        });
        LinkedPearlResonance.Handle<ArtifactSkillCastEvent>(
            (_, _, _, evt) => evt.EmittedCount > 0,
            ApplyLinkedPearlResonance);
    }

    private static void ApplyLinkedPearlResonance(
        ArtifactAbilityExecutionContext context,
        ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime,
        ArtifactSkillCastEvent evt)
    {
        int counted = Mathf.Min(evt.EmittedCount, ability.GetInteger(EffectCount));
        float restored = CombatResourceEffects.RestoreWakan(
            Controller(context),
            ability.GetNumber(ResonanceRestore) * Mathf.Sqrt(counted) * context.effect_scale);
        if (restored <= 0f) return;
        Actor carrier = Controller(context);
        ArtifactAreaDrawing.React(context, LinkedPearlResonance, ability.instance_id,
            new SpellEvent(SpellEventKind.ResourceRestored, SpatialActorPose.Foot(carrier) +
                Vector3.forward * SpatialActorPose.Height(carrier) * .54f, carrier.id, restored), ArtifactResultMark.Return);
        ArtifactAbilityVisuals.Emit(context, ability, runtime, ArtifactVisualChannels.Restore, intensity: restored);
    }

    private static void ConfigurePearlAbilityVisuals()
    {
        ConfigureCelestialPearlGuardVisuals();
        ConfigureLinkedPearlResonanceVisuals();
    }

    private static void ConfigureCelestialPearlGuardVisuals()
    {
        ArtifactOrbitProjectionVisualCue pearls = new ArtifactOrbitProjectionVisualCue
        {
            anchor = ArtifactVisualAnchorKind.Controller,
            ResolveCount = context =>
                Mathf.Clamp(
                    Mathf.CeilToInt(
                        3f
                        * context.runtime.GetNumber(ShieldCurrent)
                        / Mathf.Max(1f, context.ability.GetNumber(ShieldCapacity))
                    ),
                    1,
                    3
                ),
            radius = 0.72f,
            vertical_ratio = 0.42f,
            angular_speed = 104f,
            rotation_offset = 0f,
            alpha = 0.72f,
            pulse_amplitude = 0.07f,
            radial_facing = false,
        };
        CelestialPearlGuard.Visualize(Theme(SkillVfxElements.Water.AccentColor)
            .Loop("celestial_pearl_guard", pearls, HasRecoveringShield, "artifact.celestial_pearl_guard",
                ArtifactVisualStackPolicy.Strongest, RecoveringShieldRatio)
            .Signal(ArtifactVisualChannels.Guard, ShieldImpact(.11f), .3f,
                "artifact.celestial_pearl_guard.hit", ArtifactVisualStackPolicy.Strongest));
    }

    private static void ConfigureLinkedPearlResonanceVisuals()
    {
        ArtifactOrbitProjectionVisualCue resonance = new ArtifactOrbitProjectionVisualCue
        {
            anchor = ArtifactVisualAnchorKind.Controller,
            count = 3,
            radius = .48f,
            vertical_ratio = .34f,
            angular_speed = 230f,
            rotation_offset = 0f,
            alpha = .78f,
            pulse_amplitude = .07f,
            radial_facing = false,
        };
        LinkedPearlResonance.Visualize(
            Theme(SkillVfxElements.Pos.AccentColor)
                .Signal(
                    ArtifactVisualChannels.Restore,
                    resonance,
                    .46f,
                    "artifact.linked_pearl_resonance",
                    ArtifactVisualStackPolicy.SinglePerController
                )
        );
    }
}
