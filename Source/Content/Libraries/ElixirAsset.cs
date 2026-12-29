using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Events;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Semantics;
using Friflo.Engine.ECS;
using NeoModLoader.api.attributes;
using NeoModLoader.General;
using UnityEngine;

namespace Cultiway.Content.Libraries;

public delegate void ElixirCraftDelegate(ActorExtend ae, Entity elixirEntity, Entity[] ingredients);

public delegate bool ElixirEffectDelegate(ActorExtend ae, Entity elixirEntity, ref Elixir elixir);

public delegate bool ElixirCheckDelegate(ActorExtend ae, Entity elixirEntity, ref Elixir elixir);

public class ElixirAsset : Asset, IDeleteWhenUnknown
{
    public ElixirCheckDelegate consumable_check_action;
    public ElixirCraftDelegate craft_action;
    public ElixirEffectDelegate effect_action;
    public ElixirEffectType effect_type;
    /// <summary>状态丹在生成时解析一次主要药性，供城库判断急需的受益人。</summary>
    internal bool ExtendsLife;
    /// <summary>实际编译的药效标识，只供对照。读回时随药效重新取得，不保存译文作比较。</summary>
    [Newtonsoft.Json.JsonIgnore] internal string EffectKeys;
    public ElixirIngredientRequirement[] ingredients = [];
    public ElixirRecipeContext recipe_context;
    public int composition_seed;
    /// <summary>新丹方保留推演出的作用与生效方式，旧方按既有种子还原。</summary>
    public string[] Principles;
    /// <summary>丹方题名，与实际作用分开保存。</summary>
    public string Title;
    /// <summary>作者设定的配伍次序，留空时按实际炉料推演。</summary>
    public Crafting.DosePart[] Weave;
    /// <summary>随丹方一次编译的原有操作，实际服用也经过组合调度。</summary>
    internal ElixirBinding[] Bindings;
    public string name_key;
    public string description_key;

    public string GetName()
    {
        if (string.IsNullOrEmpty(name_key)) name_key = ElixirEffectComposer.Compose(this).Name;
        return LM.Has(name_key) ? LM.Get(name_key) : name_key;
    }

    [Hotfixable]
    public void Craft(ActorExtend ae, Entity craftingElixir, IHasInventory receiver, Entity[] batch)
    {
        var batchLevel = CalculateBatchLevel(batch);
        craftingElixir.AddComponent(MaterialFacts.Record(batch));
        var elixirComponent = new Elixir
        {
            elixir_id = id, Maker = ae.Base.id,
            Batch = batch[0].TryGetComponent(out MaterialLot first) ? first.Batch : null,
            Purity = Crafting.Dispensary.Purification(ae),
            value = CalculateBatchPotency(batch)
        };
        switch (effect_type)
        {
            case ElixirEffectType.Restore:
                craftingElixir.Add(elixirComponent, Tags.Get<TagElixirRestore>());
                break;
            case ElixirEffectType.StatusGain:
                craftingElixir.Add(elixirComponent, Tags.Get<TagElixirStatusGain>());
                break;
            case ElixirEffectType.DataGain:
                craftingElixir.Add(elixirComponent, Tags.Get<TagElixirDataGain>());
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        // 能力结算与配方回调都在材料销毁前执行；这里抛错仍可由半成品失败事务处理。
        craft_action?.Invoke(ae, craftingElixir, batch);
        ArtifactProductionResultEvent productionResult = ArtifactProductionService.DispatchResult(
            ae,
            ArtifactProductionProcesses.Alchemy,
            this,
            craftingElixir);
        var result = new ElixirCraftResultEvent(this, craftingElixir)
        {
            QualityBonus = productionResult.QualityBonus
        };
        ArtifactAbilityDispatcher.Dispatch(ae.E, result);
        int outputCount = ArtifactProductionService.BatchOutput(productionResult);
        // 分丸共享同一炉总药力，成品逐丸记录剂量，品阶也按单丸计算。
        ref var finished = ref craftingElixir.GetComponent<Elixir>();
        finished.value /= outputCount;
        finished.Parts = Crafting.DosePlan.Brew(ae, craftingElixir, this, finished.value);
        int potencyLevel = Mathf.FloorToInt(Mathf.Log10(Mathf.Max(0f, finished.value) + 1f));
        var level = ArtifactProductionService.Grade(productionResult, ItemLevel.FromValue(batchLevel + potencyLevel) + result.QualityBonus);
        string finalName = GetName();

        // 从销毁材料开始即进入不可逆提交区；此后的附加通知不得把已提交成品重新判为失败。
        try
        {
            for (var i = 0; i < batch.Length; i++) batch[i].DeleteEntity();
            craftingElixir.RemoveComponent<CraftingElixir>();
            if (craftingElixir.HasComponent<CraftSession>()) craftingElixir.RemoveComponent<CraftSession>();
            craftingElixir.RemoveTag<TagUncompleted>();
            craftingElixir.AddComponent(new EntityName(finalName));
            if (craftingElixir.HasComponent<ItemLevel>())
                craftingElixir.GetComponent<ItemLevel>() = level;
            else
                craftingElixir.AddComponent(level);

            try
            {
                ArtifactProductionService.AddOutputs(receiver, craftingElixir, outputCount,
                    clone => Testing.SimulationLab.Active?.Finished(clone, ae.Base, "pill." + effect_type));
            }
            catch (Exception exception)
            {
                // 原件已是有效成品且仍有库存所有者；输出转移异常不回滚材料和成品。
                ModClass.LogError($"[ElixirCraft] output transfer failed recipe={id}: {exception}");
            }

            try
            {
                ProductionLifecycle.PublishCompleted(new ProductionCompletedEvent(
                    ae,
                    ArtifactProductionProcesses.Alchemy,
                    this,
                    craftingElixir,
                    level,
                    outputCount));
            }
            catch (Exception exception)
            {
                ModClass.LogError($"[ElixirCraft] completion event failed recipe={id}: {exception}");
            }
            productionResult.Feedback.Publish(ArtifactVisualChannels.CraftResult);
        }
        catch (Exception exception)
        {
            // ECS 定型操作极少失败；即使失败，也将半成品收口为可识别的完成品，避免重复消费。
            ModClass.LogError($"[ElixirCraft] commit finalization failed recipe={id}: {exception}");
            for (var i = 0; i < batch.Length; i++)
            {
                try
                {
                    if (!batch[i].IsNull) batch[i].DeleteEntity();
                }
                catch (Exception ingredientException)
                {
                    ModClass.LogError($"[ElixirCraft] ingredient cleanup failed recipe={id}: {ingredientException}");
                }
            }
            try
            {
                if (craftingElixir.HasComponent<CraftingElixir>())
                    craftingElixir.RemoveComponent<CraftingElixir>();
                if (craftingElixir.HasComponent<CraftSession>())
                    craftingElixir.RemoveComponent<CraftSession>();
                craftingElixir.RemoveTag<TagUncompleted>();
                if (craftingElixir.HasComponent<ItemLevel>())
                    craftingElixir.GetComponent<ItemLevel>() = level;
                else
                    craftingElixir.AddComponent(level);
                if (craftingElixir.HasName)
                    craftingElixir.GetComponent<EntityName>().value = finalName;
                else
                    craftingElixir.AddComponent(new EntityName(finalName));
            }
            catch (Exception fallbackException)
            {
                ModClass.LogError($"[ElixirCraft] commit recovery failed recipe={id}: {fallbackException}");
            }
        }
    }

    public bool QueryInventoryForIngredients(IHasInventory inventory, out Entity[] matchingIngredients)
        => MatchIngredients(inventory.GetItems(), out matchingIngredients);

    /// <summary>从明确给出的库存和待交付物试算，正式开炉仍检查个人库存。</summary>
    internal bool MatchIngredients(IEnumerable<Entity> stock, out Entity[] matchingIngredients)
    {
        matchingIngredients = null;
        if (ingredients == null || ingredients.Length == 0) return false;

        var candidates = stock
            .Where(Crafting.MaterialWorkshop.Available)
            .OrderBy(item => item.Id)
            .Select(item => new Candidate(item, IngredientSemanticService.Build(item)))
            .ToArray();
        if (candidates.Length < ingredients.Length) return false;

        var slots = new SlotOptions[ingredients.Length];
        for (var i = 0; i < ingredients.Length; i++)
        {
            var requirement = ingredients[i];
            var options = candidates
                .Select(candidate => new CandidateOption(
                    candidate.Entity,
                    requirement.Match(candidate.Entity, candidate.Profile)))
                .Where(option => option.Score >= 0f)
                .OrderByDescending(option => option.Score)
                .ThenBy(option => option.Entity.Id)
                .ToArray();
            if (options.Length == 0) return false;
            slots[i] = new SlotOptions(i, options);
        }

        Array.Sort(slots, (left, right) =>
        {
            var countComparison = left.Options.Length.CompareTo(right.Options.Length);
            return countComparison != 0 ? countComparison : left.OriginalIndex.CompareTo(right.OriginalIndex);
        });
        var result = new Entity[ingredients.Length];
        var used = new HashSet<int>();
        if (!TryAssign(slots, 0, used, result)) return false;
        matchingIngredients = result;
        return true;
    }

    private static bool TryAssign(
        SlotOptions[] slots,
        int slotIndex,
        ISet<int> used,
        Entity[] result)
    {
        if (slotIndex >= slots.Length) return true;
        var slot = slots[slotIndex];
        for (var i = 0; i < slot.Options.Length; i++)
        {
            var option = slot.Options[i];
            if (!used.Add(option.Entity.Id)) continue;
            result[slot.OriginalIndex] = option.Entity;
            if (TryAssign(slots, slotIndex + 1, used, result)) return true;
            result[slot.OriginalIndex] = default;
            used.Remove(option.Entity.Id);
        }
        return false;
    }

    private static int CalculateBatchLevel(Entity[] ingredients)
    {
        if (ingredients == null || ingredients.Length == 0) return 0;
        var total = 0;
        for (var i = 0; i < ingredients.Length; i++)
        {
            if (ingredients[i].TryGetComponent(out ItemLevel level)) total += Mathf.Clamp((int)level, 0, 35);
        }
        return Mathf.FloorToInt((float)total / ingredients.Length);
    }

    internal static float CalculateBatchPotency(Entity[] ingredients)
    {
        if (ingredients == null || ingredients.Length == 0) return 0f;
        var dose = 0f;
        var rootStrength = 0f;
        var jindanStrength = 0f;
        for (var i = 0; i < ingredients.Length; i++)
        {
            var ingredient = ingredients[i];
            var portion = new MaterialFacts(ingredient).Lot;
            dose += portion.Units / 100f * (1f + .25f * portion.Activity);
            if (ingredient.TryGetComponent(out ElementRoot root))
                rootStrength += Mathf.Log(1f + Mathf.Max(0f, root.GetStrength()), 2f);
            if (ingredient.TryGetComponent(out Jindan jindan))
                jindanStrength += Mathf.Log(1f + Mathf.Max(0f, jindan.strength), 2f);
        }

        var averageLevel = CalculateBatchLevel(ingredients);
        return dose + averageLevel / 18f + rootStrength * 0.5f + jindanStrength * 0.5f;
    }

    public void OnDelete()
    {
    }

    public int Current { get; set; }

    private readonly struct Candidate
    {
        public readonly Entity Entity;
        public readonly SemanticProfile Profile;

        public Candidate(Entity entity, SemanticProfile profile)
        {
            Entity = entity;
            Profile = profile;
        }
    }

    private readonly struct CandidateOption
    {
        public readonly Entity Entity;
        public readonly float Score;

        public CandidateOption(Entity entity, float score)
        {
            Entity = entity;
            Score = score;
        }
    }

    private readonly struct SlotOptions
    {
        public readonly int OriginalIndex;
        public readonly CandidateOption[] Options;

        public SlotOptions(int originalIndex, CandidateOption[] options)
        {
            OriginalIndex = originalIndex;
            Options = options;
        }
    }
}
