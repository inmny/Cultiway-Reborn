using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content;

public partial class ArtifactAbilities
{
    /// <summary>把一份冻结的术式交给已装备的器物，沿用原术和原物的付费与收势。</summary>
    public static ArtifactAbilityAsset Inscription { get; private set; }

    private static void ConfigureInscription()
    {
        var asset = Inscription;
        asset.name_key = "Cultiway.Weave.Name";
        asset.SetSemantics(ArtifactSemantics.Delivery.Projection);
        asset.manifestation_cost = .6f;
        asset.control_complexity = .18f;
        asset.use_profile = new ArtifactUseProfile { offensive = .8f, defensive = .35f };
        asset.parameter_schema = [NumberSpec(DamageMultiplier), NumberSpec(StorageCapacity), NumberSpec(Cooldown)];
        asset.ComposeParameters = c =>
        [
            ArtifactAbilityValue.Number(DamageMultiplier, Mathf.Clamp(c.scales.Potency, .55f, 2.2f)),
            ArtifactAbilityValue.Number(StorageCapacity, 12 * c.scales.Capacity),
            ArtifactAbilityValue.Number(Cooldown, ScaledCooldown(c, 4f, 2f))
        ];
        asset.ConfigureLifecycle(new ArtifactAbilityLifecycleProfile
        {
            active_minimum_state = ArtifactControlState.Operating,
            sustain_minimum_state = ArtifactControlState.Operating,
            event_minimum_state = ArtifactControlState.Ready,
            event_consumes_trigger = true,
            Resource = SkillCastResources.Wakan,
            OnAttached = AttachReserve,
            ResolveActivationCost = (c, a) => EnergyCost(c, a.pattern),
            ResolveCooldown = (_, a) => a.GetNumber(Cooldown),
            ResolveDuration = (_, a) => Mathf.Max(1.2f, ArtifactPattern.Port(a.pattern.Spell).Recipe.Windup + .75f)
        });
        asset.Activate(new ArtifactActiveAbilityProfile
        {
            channels = ActiveAbilityChannel.Combat,
            target_mode = ActiveAbilityTargetMode.ObjectOrPoint,
            activation_mode = ActiveAbilityActivationMode.Instant,
            ai_weight = 8,
            ResolveRange = (_, a) => ArtifactPattern.Port(a.pattern.Spell).Spell.Range,
            ResolveEffectRadius = (_, a) => ArtifactPattern.Port(a.pattern.Spell).Spell.Radius,
            HasSupply = (c, a) => !a.pattern.Reactive && Supply(c, a.pattern, false),
            CanUse = AimInscription,
            Projection = ProjectInscription,
            TryUse = LaunchProjection
        });
    }

    /// <summary>充能时实际多付的份额留给下一次使用。</summary>
    private const float Contribution = 6f;

    private static float EnergyCost(ArtifactAbilityExecutionContext context, ArtifactPattern pattern)
    {
        if (pattern.Release == ArtifactRelease.Circle) return 0;
        if (pattern.Release == ArtifactRelease.Stored)
        {
            var pool = context.artifact.GetComponent<ArtifactStorageState>();
            float remaining = ArtifactPattern.Port(pattern.Spell).Spell.Cost -
                ArtifactStorageOperations.GetAmount(pool, ArtifactStorageOperations.AbsorbedPower);
            return Mathf.Max(0, remaining);
        }
        return ArtifactPattern.Port(pattern.Spell).Spell.Cost + (pattern.Release == ArtifactRelease.Reserve ? Contribution : 0);
    }

    private static void AttachReserve(ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability,
        ref ArtifactAbilityRuntimeEntry runtime)
    {
        if (!ability.pattern.Capture && ability.pattern.Release != ArtifactRelease.Reserve) return;
        ArtifactStorageOperations.Configure(ref context.artifact.GetComponent<ArtifactStorageState>(),
            ArtifactStorageOperations.AbsorbedPower, ability.GetNumber(StorageCapacity));
    }

    /// <summary>在同一游戏线程先匹配整组供能节点，再一次提交，单件不能重复占位。</summary>
    internal static bool Supply(ArtifactAbilityExecutionContext context, ArtifactPattern pattern, bool commit)
    {
        const string channel = ArtifactStorageOperations.AbsorbedPower;
        if (pattern.Release == ArtifactRelease.Reserve && commit)
            ArtifactStorageOperations.Store(ref context.artifact.GetComponent<ArtifactStorageState>(), channel, Contribution);
        if (pattern.Release is not (ArtifactRelease.Stored or ArtifactRelease.Circle)) return true;
        float amount = ArtifactPattern.Port(pattern.Spell).Spell.Cost;
        if (pattern.Release == ArtifactRelease.Stored)
        {
            ref var pool = ref context.artifact.GetComponent<ArtifactStorageState>();
            if (ArtifactStorageOperations.GetAmount(pool, channel) <= 0f) return false;
            if (commit) ArtifactStorageOperations.Take(ref pool, channel, amount);
            return true;
        }
        var cycle = SpellConfluence.Cycle;
        float share = amount / cycle.Length;
        var links = context.controller.GetRelations<EquippedArtifactRelation>();
        if (links.Length < cycle.Length) return false;
        var masks = new int[links.Length];
        for (int i = 0; i < links.Length; i++)
        {
            var item = links[i].artifact;
            if (links[i].state == ArtifactControlState.Cold || !item.IsAvailable() ||
                !item.TryGetComponent(out ArtifactStorageState pool) ||
                ArtifactStorageOperations.GetAmount(pool, channel) < share ||
                !item.TryGetComponent(out ArtifactAbilitySet set)) continue;
            foreach (var entry in set.abilities)
            {
                if (entry.pattern?.Release != ArtifactRelease.Reserve) continue;
                int slot = System.Array.IndexOf(cycle, ArtifactPattern.Port(entry.pattern.Spell).Recipe.Material);
                if (slot >= 0) masks[i] |= 1 << slot;
            }
        }
        var selected = ArtifactPattern.Match(masks, cycle.Length);
        if (selected == null) return false;
        if (commit)
            foreach (int index in selected)
                ArtifactStorageOperations.Take(ref links[index].artifact.GetComponent<ArtifactStorageState>(), channel, share);
        return true;
    }

    private static bool AimInscription(ArtifactAbilityExecutionContext context, ArtifactAbilityInstance ability,
        ArtifactAbilityRuntimeEntry runtime, in ActiveAbilityTarget target)
    {
        var spell = ArtifactPattern.Port(ability.pattern.Spell).Spell;
        var source = Controller(context);
        return Vector2.Distance(ControllerPosition(context), TargetPosition(target)) <= spell.Range &&
               spell.CanAim(source, target);
    }

    private static ArtifactProjection[] ProjectInscription(ArtifactAbilityInstance ability)
    {
        var port = ArtifactPattern.Port(ability.pattern.Spell);
        return [new ArtifactProjection(port.Spell.Id, port.Recipe, port.Spell.Range, ability.GetNumber(DamageMultiplier))];
    }
}
