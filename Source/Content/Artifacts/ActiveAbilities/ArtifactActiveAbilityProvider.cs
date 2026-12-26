using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Artifacts.ActiveAbilities;

/// <summary>
/// 将每件已装备法器上的主动能力实例分别暴露给统一主动能力系统。
/// </summary>
internal sealed class ArtifactActiveAbilityProvider : Combat.ISpatialAbility, Core.Combat.Tactical.ICombatCounterTiming
{
    /// <summary>器物启动至少留出原有起势时间。真正的能力受理、冷却和借用由原物品复核。</summary>
    float Core.Combat.Tactical.ICombatCounterTiming.CounterSeconds(ActiveAbilityHandle handle, Actor target) =>
        Core.Skills.Spells.SpellRingFormation.FirstRelease;

    public const string ProviderId = "content.artifact";

    public string Id => ProviderId;

    /// <summary>从能力定义取得实际投送能力，未提供相应形体的器物不在异地尝试启动。</summary>
    public bool SupportsSpace(ActorExtend caster, ActiveAbilityHandle handle) =>
        TryResolve(caster, handle, out var entry) && entry.Asset.active_use?.Spatial == true && entry.Ability.pattern?.InScene() != false;

    public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
    {
        var relations = caster.E.GetRelations<EquippedArtifactRelation>();
        for (int i = 0; i < relations.Length; i++)
        {
            EquippedArtifactRelation relation = relations[i];
            Entity artifact = relation.artifact;
            if (artifact.HasComponent<Crafting.DeviceAttachment>() || !artifact.IsAvailable() || !artifact.TryGetComponent(out ArtifactAbilitySet abilitySet)) continue;
            for (int j = 0; j < abilitySet.abilities.Length; j++)
            {
                ArtifactAbilityInstance ability = abilitySet.abilities[j];
                ArtifactAbilityAsset asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
                if (asset?.active_use == null || ability.pattern?.Reactive == true ||
                    !YuanshenNodeCastingService.CanUseArtifactFromFocusedNode(caster, asset.use_profile) ||
                    !ArtifactAbilityLifecycle.MeetsState(
                        relation.state,
                        asset.lifecycle.active_minimum_state)) continue;
                output.Add(new ActiveAbilityHandle(Id, artifact, ability.instance_id));
            }
        }
    }

    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle)
    {
        return TryResolve(caster, handle, out ResolvedAbility resolved)
            ? resolved.Asset.active_use.channels
            : ActiveAbilityChannel.None;
    }

    /// <inheritdoc/>
    public ActiveAbilityExecution Execution(ActorExtend caster, ActiveAbilityHandle handle)
    {
        ResolvedAbility resolved = Resolve(caster, handle);
        return Rules(resolved);
    }

    private static ActiveAbilityExecution Rules(ResolvedAbility resolved)
    {
        ArtifactActiveAbilityProfile profile = resolved.Asset.active_use;
        return new ActiveAbilityExecution(
            profile.channels,
            profile.target_mode,
            profile.activation_mode,
            canCastConcurrently: true);
    }

    /// <inheritdoc/>
    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle)
    {
        ResolvedAbility resolved = Resolve(caster, handle);
        Entity artifact = handle.Source;
        string artifactName = artifact.HasName ? artifact.Name.value : artifact.GetComponent<ItemShape>().Type.id;
        string label = resolved.Ability.pattern?.Spell != null ? resolved.Ability.pattern.Describe() : resolved.Asset.GetName();
        string name = $"{label} · {artifactName}";
        ItemShapeAsset shape = artifact.GetComponent<ItemShape>().Type;
        Sprite icon = shape.GetIcon?.Invoke(artifact);
        return new ActiveAbilityDescriptor(name, icon, Rules(resolved));
    }

    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (!TryResolve(caster, handle, out ResolvedAbility resolved) ||
            !YuanshenNodeCastingService.CanUseArtifactFromFocusedNode(caster, resolved.Asset.use_profile))
            return new ActiveAbilityControlState(ActiveAbilityControlBlockReason.Unavailable);

        ArtifactAbilityExecutionContext context = new(caster.E, handle.Source, resolved.Relation.state);
        float cooldown = Mathf.Max(0f, (float)(resolved.Runtime.cooldown_until -
            ArtifactAbilityLifecycle.CooldownClock(resolved.Asset, context)));
        if (resolved.Runtime.activity_kind != ArtifactAbilityActivityKind.None)
        {
            return new ActiveAbilityControlState(
                ActiveAbilityControlBlockReason.Unavailable,
                cooldown,
                true);
        }

        if (cooldown > 0f)
            return new ActiveAbilityControlState(ActiveAbilityControlBlockReason.Cooldown, cooldown);
        if (!ArtifactAbilityLifecycle.CanPayActivationCost(resolved.Asset, context, resolved.Ability))
            return new ActiveAbilityControlState(ActiveAbilityControlBlockReason.InsufficientResource);
        return resolved.Asset.CanPrepareActive(context, resolved.Ability, resolved.Runtime, null)
            ? ActiveAbilityControlState.Ready
            : new ActiveAbilityControlState(ActiveAbilityControlBlockReason.Unavailable);
    }

    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        if (!TryResolve(caster, handle, out ResolvedAbility resolved) ||
            !YuanshenNodeCastingService.CanUseArtifactFromFocusedNode(caster, resolved.Asset.use_profile)) return false;
        ArtifactAbilityExecutionContext context = new(caster.E, handle.Source, resolved.Relation.state);
        return resolved.Asset.CanPrepareActive(
            context,
            resolved.Ability,
            resolved.Runtime,
            target);
    }

    public bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target)
    {
        if (!TryResolve(caster, handle, out ResolvedAbility resolved) ||
            !YuanshenNodeCastingService.CanUseArtifactFromFocusedNode(caster, resolved.Asset.use_profile)) return false;
        ArtifactAbilityExecutionContext context = new(caster.E, handle.Source, resolved.Relation.state);
        return resolved.Asset.CanUseActive(
            context,
            resolved.Ability,
            resolved.Runtime,
            target);
    }

    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        return TryResolve(caster, handle, out ResolvedAbility resolved)
            ? Mathf.Max(0, resolved.Asset.active_use.ai_weight)
            : 0;
    }

    /// <summary>直接复用法器能力资产声明的用途权重，避免战斗层按能力 ID 写死。</summary>
    public ActiveAbilityTacticalProfile ResolveTacticalProfile(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        BaseSimObject target)
    {
        if (!TryResolve(caster, handle, out ResolvedAbility resolved) ||
            !YuanshenNodeCastingService.CanUseArtifactFromFocusedNode(caster, resolved.Asset.use_profile))
            return new ActiveAbilityTacticalProfile(0f, 0f, 0f, 0f, 0f, 0f, 1f);

        ArtifactUseProfile use = resolved.Asset.use_profile;
        ArtifactAbilityExecutionContext context =
            new(caster.E, handle.Source, resolved.Relation.state);
        float resource = resolved.Asset.lifecycle.ResolveActivationCost?.Invoke(
            context,
            resolved.Ability) ?? 0f;
        float power = Mathf.Max(
            0.1f,
            resolved.Asset.active_use.ai_weight * 0.1f +
            use.offensive + use.defensive + use.support);
        float radius = Mathf.Max(0f, resolved.Asset.active_use.ResolveEffectRadius?.Invoke(
            context,
            resolved.Ability) ?? 0f);
        return new ActiveAbilityTacticalProfile(
            use.offensive,
            use.defensive,
            use.support,
            0f,
            power,
            resource,
            1f + radius * 0.25f);
    }

    public float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        if (!TryResolve(caster, handle, out ResolvedAbility resolved) ||
            !YuanshenNodeCastingService.CanUseArtifactFromFocusedNode(caster, resolved.Asset.use_profile)) return 0f;
        ArtifactAbilityExecutionContext context = new(caster.E, handle.Source, resolved.Relation.state);
        return resolved.Asset.active_use.ResolveRange?.Invoke(context, resolved.Ability) ?? 0f;
    }

    public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (!TryResolve(caster, handle, out ResolvedAbility resolved) ||
            !YuanshenNodeCastingService.CanUseArtifactFromFocusedNode(caster, resolved.Asset.use_profile)) return 0f;
        ArtifactAbilityExecutionContext context = new(caster.E, handle.Source, resolved.Relation.state);
        return resolved.Asset.active_use.ResolveEffectRadius?.Invoke(context, resolved.Ability) ?? 0f;
    }

    public bool TryUse(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin)
    {
        if (!TryResolve(caster, handle, out ResolvedAbility resolved) ||
            !YuanshenNodeCastingService.CanUseArtifactFromFocusedNode(caster, resolved.Asset.use_profile)) return false;

        ArtifactAbilityRuntime runtime = handle.Source.GetComponent<ArtifactAbilityRuntime>();
        ArtifactAbilityExecutionContext context = new(caster.E, handle.Source, resolved.Relation.state);
        bool used = resolved.Asset.TryUseActive(
            context,
            resolved.Ability,
            ref runtime.abilities[resolved.AbilityIndex],
            target,
            origin);
        if (handle.Source.IsNull) return false;
        if (used)
        {
            ref ArtifactAbilityRuntimeEntry entry = ref runtime.abilities[resolved.AbilityIndex];
            if (entry.activity_kind != ArtifactAbilityActivityKind.None)
            {
                Actor carrier = context.ResolveCarrierActor();
                entry.activity_carrier_actor_id = carrier == null ? 0L : carrier.data.id;
                entry.activity_effect_scale = context.effect_scale;
            }
            else
            {
                entry.activity_carrier_actor_id = 0L;
                entry.activity_effect_scale = 0f;
            }
        }

        handle.Source.GetComponent<ArtifactAbilityRuntime>() = runtime;
        return used;
    }

    private static ResolvedAbility Resolve(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (!TryResolve(caster, handle, out ResolvedAbility resolved))
        {
            throw new System.InvalidOperationException($"法器主动能力实例不存在: {handle.EntryId}");
        }

        return resolved;
    }

    private static bool TryResolve(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        out ResolvedAbility resolved)
    {
        resolved = default;
        Entity artifact = handle.Source;
        if (artifact.IsNull || !artifact.HasComponent<ArtifactAbilitySet>() ||
            artifact.HasComponent<Crafting.DeviceAttachment>() && artifact != Crafting.InscribedDevices.Ordering) return false;

        var relations = caster.E.GetRelations<EquippedArtifactRelation>();
        EquippedArtifactRelation relation = default;
        for (int i = 0; i < relations.Length; i++)
        {
            if (relations[i].artifact != artifact) continue;
            relation = relations[i];
            break;
        }

        if (relation.artifact != artifact) return false;

        ArtifactAbilitySet abilitySet = artifact.GetComponent<ArtifactAbilitySet>();
        ArtifactAbilityRuntime abilityRuntime = artifact.GetComponent<ArtifactAbilityRuntime>();
        for (int i = 0; i < abilitySet.abilities.Length; i++)
        {
            if (abilitySet.abilities[i].instance_id != handle.EntryId) continue;
            ArtifactAbilityInstance ability = abilitySet.abilities[i];
            ArtifactAbilityAsset asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
            resolved = new ResolvedAbility(relation, ability, abilityRuntime.abilities[i], asset, i);
            return asset?.active_use != null;
        }

        return false;
    }

    private readonly struct ResolvedAbility
    {
        public readonly EquippedArtifactRelation Relation;
        public readonly ArtifactAbilityInstance Ability;
        public readonly ArtifactAbilityRuntimeEntry Runtime;
        public readonly ArtifactAbilityAsset Asset;
        public readonly int AbilityIndex;

        public ResolvedAbility(
            EquippedArtifactRelation relation,
            ArtifactAbilityInstance ability,
            ArtifactAbilityRuntimeEntry runtime,
            ArtifactAbilityAsset asset,
            int abilityIndex)
        {
            Relation = relation;
            Ability = ability;
            Runtime = runtime;
            Asset = asset;
            AbilityIndex = abilityIndex;
        }
    }
}