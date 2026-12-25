using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content.Libraries;

/// <summary>同一丹方可以有多个临时、永久或一次性作用，恢复直接使用共用资源操作。</summary>
internal sealed class ElixirBinding
{
    /// <summary>预判与实际执行分开，不能在挑选时改变人物。</summary>
    internal ElixirCheckDelegate Check;
    /// <summary>操作只在实际释放时调用。</summary>
    internal ElixirEffectDelegate Apply;
    /// <summary>实际作用类型。</summary>
    internal ElixirEffectType Mode;
}

/// <summary>把规范语义组合结果同步编译为可执行丹药效果。</summary>
public static class ElixirEffectGenerator
{
    private static readonly Dictionary<string, string> AttributeAlias =
        new(StringComparer.OrdinalIgnoreCase)
        {
            { "hp_max", S.health },
            { "health", S.health },
            { "max_health", S.health },
            { "intelligence", S.intelligence },
            { "wisdom", S.intelligence },
            { "lifespan", S.lifespan },
            { "longevity", S.lifespan }
        };

    public static void GenerateElixirActions(ElixirAsset elixir)
    {
        elixir.consumable_check_action = Crafting.ElixirCourse.CanTake;
        elixir.effect_action = Crafting.ElixirCourse.Take;
        var composition = ElixirEffectComposer.Compose(elixir);
        elixir.EffectKeys = string.Join("/", composition.Atoms.Select(atom => atom.id).OrderBy(id => id, StringComparer.Ordinal));
        elixir.name_key = string.IsNullOrWhiteSpace(elixir.Title) ? composition.Name : elixir.Title;
        elixir.description_key = elixir.Weave == null ? composition.Description : Crafting.DosePlan.Describe(elixir.Weave);
        if (elixir.Weave != null) elixir.EffectKeys = Newtonsoft.Json.JsonConvert.SerializeObject(elixir.Weave);
        if (elixir.Weave != null && !elixir.Weave.Any(part => part.Action == Crafting.DoseAction.Formula))
        {
            // 只选了材料和原术时，不创建、展示或出售未选用的临时属性。
            elixir.Bindings = [];
            elixir.effect_type = elixir.Weave.Any(part => part.Action is Crafting.DoseAction.Health or Crafting.DoseAction.Spirit)
                ? ElixirEffectType.Restore : ElixirEffectType.StatusGain;
            return;
        }
        var bindings = new List<ElixirBinding>();
        foreach (var group in ElixirEffectComposer.Groups(elixir, composition))
        {
            var binding = new ElixirBinding { Mode = group.EffectType };
            if (group.EffectType == ElixirEffectType.StatusGain) ApplyStatus(elixir, group, binding);
            if (group.EffectType == ElixirEffectType.DataGain) ApplyDataGain(group, binding);
            bindings.Add(binding);
        }
        elixir.Bindings = bindings.ToArray();
        elixir.effect_type = bindings[0].Mode;
    }

    private static void ApplyStatus(ElixirAsset elixir, ElixirEffectComposition composition, ElixirBinding binding)
    {
        var stats = FilterAttributes(composition.StatusStats);
        elixir.ExtendsLife = stats.ContainsKey(S.multiplier_lifespan) || stats.ContainsKey(S.lifespan);
        var bonusStats = new BaseStats();
        foreach (var entry in stats) bonusStats[entry.Key] = entry.Value;

        var status = StatusEffectAsset.StartBuild(elixir.id)
            .SetDuration(60f)
            .SetStats(bonusStats)
            .SetSpatialVisual(StatusSpatialForm.Recovery, new Color(.66f, .82f, .44f, .50f))
            .SetName(elixir.name_key + "药效")
            .SetDescription(elixir.description_key)
            .BuildDynamic();
        elixir.craft_action += (_, elixirEntity, _) =>
            elixirEntity.AddComponent(new StatusOverwriteStats { stats = bonusStats });
        binding.Apply = (ActorExtend actor, Entity _, ref Elixir component) =>
        {
            var multiplier = PotencyMultiplier(component.value);
            return StatusService.Apply(actor.Base, status, status.DefaultDuration * multiplier, null,
                statusEntity => statusEntity.AddComponent(new StatusStatsMultiplier { Value = multiplier }),
                StatusMerge.Independent).Changed;
        };
        binding.Check = (ActorExtend actor, Entity _, ref Elixir component) =>
            stats.Count > 0 && StatusService.Find(actor.Base, status, null).IsNull;
    }

    private static void ApplyDataGain(ElixirEffectComposition composition, ElixirBinding binding)
    {
        var attributes = FilterAttributes(composition.DataAttributes);
        var fallbackAttributes = FilterAttributes(composition.FallbackAttributes);
        var traits = NormalizeTraits(composition.DataTraits);
        var operations = composition.DataOperations
            .Where(operation => operation != null)
            .Distinct()
            .ToList();

        switch (composition.DataGainKind)
        {
            case ElixirDataGainKind.OneTime:
                binding.Check = (ActorExtend actor, Entity _, ref Elixir component) =>
                    CanApplyOperation(actor, operations, composition.OperationArgs,
                        PotencyMultiplier(component.value));
                binding.Apply = (ActorExtend actor, Entity _, ref Elixir component) =>
                    ApplyOperations(actor, operations, composition.OperationArgs,
                        PotencyMultiplier(component.value));
                break;
            case ElixirDataGainKind.Trait:
                binding.Check = (ActorExtend actor, Entity _, ref Elixir component) =>
                    traits.Any(trait => !actor.Base.hasTrait(trait)) ||
                    fallbackAttributes.Count > 0 && GetDataGainStack(actor.Base, component.elixir_id) < 3;
                binding.Apply = (ActorExtend actor, Entity _, ref Elixir component) =>
                {
                    if (ApplyTraitGain(actor, traits)) return true;
                    if (!ApplyAttributeGain(actor, fallbackAttributes, PotencyMultiplier(component.value))) return false;
                    IncreaseDataGainStack(actor.Base, component.elixir_id);
                    return true;
                };
                break;
            default:
                binding.Check = (ActorExtend actor, Entity _, ref Elixir component) =>
                    GetDataGainStack(actor.Base, component.elixir_id) < 3;
                binding.Apply = (ActorExtend actor, Entity _, ref Elixir component) =>
                {
                    if (!ApplyAttributeGain(actor, attributes, PotencyMultiplier(component.value))) return false;
                    IncreaseDataGainStack(actor.Base, component.elixir_id);
                    return true;
                };
                break;
        }
    }

    private static float PotencyMultiplier(float value)
    {
        return Mathf.Log(Mathf.Max(0f, value) + 1f) + 1f;
    }

    private static Dictionary<string, float> FilterAttributes(IReadOnlyDictionary<string, float> source)
    {
        Dictionary<string, float> result = new();
        if (source == null) return result;
        foreach (var entry in source)
        {
            if (string.IsNullOrEmpty(entry.Key) || entry.Value == 0f) continue;
            var key = AttributeAlias.TryGetValue(entry.Key, out var mapped) ? mapped : entry.Key;
            if (AssetManager.base_stats_library.has(key)) result[key] = entry.Value;
        }
        return result;
    }

    private static List<string> NormalizeTraits(IEnumerable<string> source)
    {
        return (source ?? Array.Empty<string>())
            .Where(id => !string.IsNullOrEmpty(id) && AssetManager.traits.has(id))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static bool ApplyAttributeGain(
        ActorExtend actor,
        IReadOnlyDictionary<string, float> attributes,
        float multiplier)
    {
        if (attributes == null || attributes.Count == 0) return false;
        ref var record = ref actor.GetOrAddComponent<PermanentStats>();
        record.Stats ??= new BaseStats();
        foreach (var entry in attributes) record.Stats[entry.Key] += entry.Value * multiplier;
        actor.MarkCultiwayStatsDirty();
        return true;
    }

    private static bool ApplyTraitGain(ActorExtend actor, IEnumerable<string> traits)
    {
        var applied = false;
        foreach (var trait in traits)
        {
            if (actor.Base.hasTrait(trait)) continue;
            actor.Base.addTrait(trait);
            applied = true;
        }
        return applied;
    }

    private static bool CanApplyOperation(
        ActorExtend actor,
        IEnumerable<OperationAsset> operations,
        Dictionary<string, string> arguments,
        float multiplier)
    {
        foreach (var asset in operations)
        {
            if (asset?.Action == null || asset.PreCheck == null) continue;
            if (asset.PreCheck(actor, multiplier, arguments)) return true;
        }
        return false;
    }

    private static bool ApplyOperations(
        ActorExtend actor,
        IEnumerable<OperationAsset> operations,
        Dictionary<string, string> arguments,
        float multiplier)
    {
        var applied = false;
        foreach (var asset in operations)
        {
            if (asset?.Action == null || asset.PreCheck == null ||
                !asset.PreCheck(actor, multiplier, arguments)) continue;
            applied |= asset.Action(actor, multiplier, arguments);
        }
        return applied;
    }

    private static int GetDataGainStack(Actor actor, string elixirId)
    {
        actor.data.get(ContentActorDataKeys.ElixirDataGainStackPrefix + elixirId, out int count, 0);
        return count;
    }

    private static void IncreaseDataGainStack(Actor actor, string elixirId)
    {
        var key = ContentActorDataKeys.ElixirDataGainStackPrefix + elixirId;
        actor.data.get(key, out int count, 0);
        actor.data.set(key, count + 1);
    }
}
