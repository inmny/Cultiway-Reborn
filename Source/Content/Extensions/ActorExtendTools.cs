using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Modifiers;
using Cultiway.Core.Skills.Utils;
using Cultiway.Core.Semantics;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.api.attributes;
using strings;
using UnityEngine;

namespace Cultiway.Content.Extensions;

public static class ActorExtendTools
{
    /// <summary>
    ///     使用丹药
    /// </summary>
    /// <remarks>一旦使用成功，丹药实体将被删除</remarks>
    /// <returns>是否使用成功 </returns>
    [Hotfixable]
    public static bool TryConsumeElixir(this ActorExtend ae, Entity elixir_entity)
    {
        ref Elixir elixir = ref elixir_entity.GetComponent<Elixir>();
        ElixirAsset elixir_asset = Libraries.Manager.ElixirLibrary.get(elixir.elixir_id);
        try
        {
            if (elixir_asset.consumable_check_action?.Invoke(ae, elixir_entity, ref elixir) ?? true)
                elixir_asset.effect_action?.Invoke(ae, elixir_entity, ref elixir);
            else
                return false;
        }
        catch (Exception e)
        {
            ModClass.LogError($"[{elixir_entity.Id}] ElixirAsset({elixir.elixir_id}).consumed_action error: {e}");
            return false;
        }

        ModClass.LogInfo($"[{ae}] consumes {elixir_entity.Id}({elixir.elixir_id})");
        SpecialItemIconVfx.QueueConsumeElixir(ae.Base, elixir_entity);
        elixir_entity.DeleteEntity();
        return true;
    }

    [Hotfixable]
    public static void EnhanceSkillRandomly(this ActorExtend ae, string source)
    {
        if (!GeneralSettings.EnableSkillSystems) return;
        if (ae == null || ae.all_skills == null || ae.all_skills.Count == 0) return;
        
        var targetSkill = SelectSkillForEnhancement(ae);
        if (targetSkill.IsNull || !targetSkill.HasComponent<SkillContainer>()) return;

        var skillLevel = GetSkillModifierLevel(targetSkill);
        var successRate = CalculateEnhanceSuccessRate(ae, source, skillLevel);
        if (Randy.randomChance(successRate))
        {
            if (TryEnhanceSkillContainer(ae, targetSkill)) ae.MarkCultiwaySkillCacheDirty();
            return;
        }

        _ = TryCreateBranchPrototype(ae, source, targetSkill, skillLevel);
    }
    public static bool RestoreWakan(this ActorExtend ae, float value)
    {
        if (value <= 0) return false;
        if (!ae.HasCultisys<Xian>()) return false;
        ref Xian xian = ref ae.GetCultisys<Xian>();
        float available = Mathf.Max(0f, ae.GetWakanRestoreLimit() - xian.wakan);
        return WakanResourceService.Gain(ae, ref xian, Mathf.Min(value, available)) > 0f;
    }

    // 储存值只能保留单精度，服用判断和实际恢复用同一个可存储的上限。
    internal static float GetWakanRestoreLimit(this ActorExtend ae) =>
        (float)((double)ae.Base.stats[BaseStatses.MaxWakan.id] * XianSetting.WakanRestoreLimit);

    public static bool HasCultibook(this ActorExtend ae)
    {
        return ae.HasMaster<CultibookAsset>();
    }
/*
    public static CultibookMasterRelation GetCultibookMasterRelation(this ActorExtend ae)
    {
        return ae.E.GetRelations<CultibookMasterRelation>().First();
    }

    public static void SetCultibookMasterRelation(this ActorExtend ae, Entity cultibook, float master_value)
    {
        if (ae.E.GetRelations<CultibookMasterRelation>().Any())
        {
            ae.E.GetRelation<CultibookMasterRelation, Entity>(cultibook).MasterValue = master_value;
        }
        else
        {
            ae.E.AddRelation(new CultibookMasterRelation()
            {
                Cultibook = cultibook,
                MasterValue = master_value
            });
        }
    }
*/
    public static ref Yuanying GetYuanying(this ActorExtend ae)
    {
        return ref ae.GetComponent<Yuanying>();
    }
    public static ref Jindan GetJindan(this ActorExtend ae)
    {
        return ref ae.GetComponent<Jindan>();
    }
    public static ref XianBase GetXianBase(this ActorExtend ae)
    {
        return ref ae.GetComponent<XianBase>();
    }


    /// <summary>
    /// 获取主修功法Asset
    /// </summary>
    public static CultibookAsset GetMainCultibook(this ActorExtend ae)
    {
        if (!ae.TryGetComponent(out ActorCultibookState state)) return null;
        if (!state.HasMainCultibook) return null;
        return state.MainCultibook;
    }

    /// <summary>
    /// 设置主修功法
    /// </summary>
    public static void SetMainCultibook(this ActorExtend ae, CultibookAsset cultibook)
    {
        if (cultibook == null) return;

        ActorCultibookState state;
        if (!ae.HasComponent<ActorCultibookState>())
        {
            state = new ActorCultibookState();
            ae.AddComponent(state);
        }

        ref var stateRef = ref ae.GetComponent<ActorCultibookState>();
        stateRef.MainCultibookId = cultibook.id;
        stateRef.MainMastery = 0;
        stateRef.AccumulatedTime = 0;
        stateRef.InitSkillProgress();
        
        // 管理定时修炼标记
        UpdateTimedCultivationTag(ae, cultibook);
        ae.MarkCultiwayStatsDirty();
    }

    /// <summary>
    /// 获取主修掌握程度
    /// </summary>
    public static float GetMainCultibookMastery(this ActorExtend ae)
    {
        if (!ae.TryGetComponent(out ActorCultibookState state)) return 0;
        return state.MainMastery;
    }

    /// <summary>
    /// 增加主修掌握程度
    /// </summary>
    public static void AddMainCultibookMastery(this ActorExtend ae, float amount)
    {
        if (!ae.TryGetComponent(out ActorCultibookState state)) return;
        ref var stateRef = ref ae.GetComponent<ActorCultibookState>();
        stateRef.MainMastery = Mathf.Clamp(stateRef.MainMastery + amount, 0, 100);
        ae.MarkCultiwayStatsDirty();
    }

    /// <summary>
    /// 转修功法（将新功法设为主修）
    /// </summary>
    public static bool TrySwitchMainCultibook(this ActorExtend ae, CultibookAsset newCultibook)
    {
        if (newCultibook == null) return false;

        ActorCultibookState state;
        if (!ae.TryGetComponent(out state))
        {
            // 如果没有主修功法，直接设置
            ae.SetMainCultibook(newCultibook);
            return true;
        }

        ref var stateRef = ref ae.GetComponent<ActorCultibookState>();
        var oldCultibook = stateRef.MainCultibook;

        // 计算转修成功率
        float successRate = CalculateSwitchSuccessRate(ae, newCultibook);

        if (!Randy.randomChance(successRate))
        {
            // 转修失败，损失灵力
            // TODO: 额外的惩罚
            if (ae.HasCultisys<Xian>())
            {
                ref var xian = ref ae.GetCultisys<Xian>();
                WakanResourceService.Set(ae, ref xian, xian.wakan * 0.5f);
            }
            return false;
        }

        // 转修成功
        if (oldCultibook != null)
        {
            // 将原主修变为了解（保留部分掌握程度）
            var oldMastery = stateRef.MainMastery;
            ae.Master(oldCultibook, oldMastery * 0.5f);
        }

        // 设置新主修功法
        stateRef.MainCultibookId = newCultibook.id;
        // 如果有了解程度，部分转化为主修掌握程度
        var knownMastery = ae.GetMaster(newCultibook);
        stateRef.MainMastery = knownMastery > 0 ? knownMastery * 0.8f : 0;
        stateRef.AccumulatedTime = 0;
        stateRef.InitSkillProgress();
        
        // 管理定时修炼标记
        UpdateTimedCultivationTag(ae, newCultibook);
        ae.MarkCultiwayStatsDirty();

        return true;
    }

    /// <summary>
    /// 更新定时修炼标记（根据主修功法响应的触发阶段）
    /// </summary>
    private static void UpdateTimedCultivationTag(ActorExtend ae, CultibookAsset cultibook)
    {
        if (cultibook == null)
        {
            ae.E.RemoveTag<TimedCultivationTag>();
            return;
        }
        
        var method = cultibook.GetCultivateMethod();
        if (method != null && method.Handles(CultivationTriggerKind.TimedTick))
        {
            ae.E.AddTag<TimedCultivationTag>();
        }
        else
        {
            ae.E.RemoveTag<TimedCultivationTag>();
        }
    }

    /// <summary>
    /// 计算转修成功率
    /// </summary>
    private static float CalculateSwitchSuccessRate(ActorExtend ae, CultibookAsset newCultibook)
    {
        float baseRate = 0.7f;
        
        // 智力加成
        float intelligence = ae.GetStat(S.intelligence);
        float intelligenceBonus = Mathf.Min(intelligence / 100f * 0.2f, 0.2f);
        
        // 灵根契合度加成
        float affinity = 0;
        if (ae.HasElementRoot())
        {
            affinity = ElementRootAffinityResolver.Resolve(ae.GetElementRoot(), newCultibook).Combined;
        }
        float affinityBonus = affinity * 0.1f;
        
        // 境界惩罚（金丹后转修更难）
        float levelPenalty = 0;
        if (ae.HasCultisys<Xian>())
        {
            ref var xian = ref ae.GetCultisys<Xian>();
            if (xian.CurrLevel > 3)
            {
                levelPenalty = (xian.CurrLevel - 3) * 0.05f;
            }
        }

        return Mathf.Clamp01(baseRate + intelligenceBonus + affinityBonus - levelPenalty);
    }

    /// <summary>
    /// 尝试领悟法术（从主修功法的法术池中）
    /// </summary>
    public static bool TryComprehendSkill(this ActorExtend ae)
    {
        var mainCultibook = ae.GetMainCultibook();
        if (mainCultibook == null) return false;
        if ((mainCultibook.SkillPool == null || mainCultibook.SkillPool.Count == 0) &&
            (mainCultibook.ConstructionPool == null || mainCultibook.ConstructionPool.Count == 0)) return false;

        if (!ae.TryGetComponent(out ActorCultibookState state)) return false;
        ref var stateRef = ref ae.GetComponent<ActorCultibookState>();
        stateRef.InitSkillProgress();
        if (Cultiway.Content.Skills.ConstructedAbilityService.TryComprehend(ae, mainCultibook, ref stateRef))
            return true;

        foreach (var entry in mainCultibook.SkillPool ?? Enumerable.Empty<SkillPoolEntry>())
        {
            // 检查技能容器是否有效
            if (entry.SkillContainer.IsNull || !entry.SkillContainer.HasComponent<SkillContainer>()) continue;
            var skillId = entry.SkillContainer.Id;

            // 检查掌握程度阈值
            if (stateRef.MainMastery < entry.MasteryThreshold) continue;

            // 检查境界要求
            if (ae.HasCultisys<Xian>())
            {
                ref var xian = ref ae.GetCultisys<Xian>();
                if (xian.CurrLevel < entry.LevelRequirement) continue;
            }

            // 检查是否已学习
            if (ae.HasSimilarSkill(entry.SkillContainer)) continue;

            // 计算领悟概率
            float masteryFactor = stateRef.MainMastery / 100f;
            float intelligence = ae.GetStat(S.intelligence);
            float intelligenceFactor = intelligence / 50f;
            float chance = entry.BaseChance * masteryFactor * intelligenceFactor;

            // 检查领悟进度
            if (stateRef.SkillProgress != null && stateRef.SkillProgress.TryGetValue(skillId, out var progress))
            {
                // 如果已经有进度，增加成功率
                chance += progress * 0.1f;
            }

            if (Randy.randomChance(chance))
            {
                // 领悟成功，直接学习技能容器（克隆）
                ae.LearnSkill(entry.SkillContainer, true);
                Cultiway.Content.Skills.ConstructedAbilityService.NotifyCultivation(ae);
                return true;
            }
            else
            {
                // 领悟失败，增加进度
                if (stateRef.SkillProgress == null) stateRef.SkillProgress = new Dictionary<int, float>();
                if (!stateRef.SkillProgress.ContainsKey(skillId))
                {
                    stateRef.SkillProgress[skillId] = 0;
                }
                stateRef.SkillProgress[skillId] += entry.BaseChance * 0.1f;
            }
        }

        return false;
    }

    /// <summary>
    /// 从功法中学习技能
    /// </summary>
    private static void LearnSkillFromCultibook(this ActorExtend ae, string skillEntityAssetId)
    {
        var skillEntityAsset = ModClass.I.SkillServices.SkillLib.get(skillEntityAssetId);
        if (skillEntityAsset == null)
        {
            ModClass.LogError($"无法找到技能资源: {skillEntityAssetId}");
            return;
        }

        // 创建技能容器
        var skillContainer = new SkillContainerBuilder(skillEntityAsset).Build(SkillContainerBuildMode.Runtime, ae.Base);

        // 学习技能
        ae.LearnSkill(skillContainer, false);

        ModClass.LogInfo($"[{ae}] 从功法领悟了技能: {skillEntityAssetId}");
    }

    /// <summary>
    /// 检查是否已学习相似术法
    /// </summary>
    public static bool HasSimilarSkill(this ActorExtend ae, Entity skillContainer)
    {
        if (ae.all_skills == null || ae.all_skills.Count == 0) return false;
        
        foreach (var skillEntity in ae.all_skills)
        {
            if (!skillEntity.HasComponent<SkillContainer>()) continue;
            if (!SkillContainerUtils.IsSimilar(skillEntity, skillContainer)) continue;
            return true;
        }
        
        return false;
    }


    private static HashSet<string> CollectModifierIds(Entity skill_container_entity)
    {
        var ids = new HashSet<string>();
        if (skill_container_entity.IsNull) return ids;

        foreach (var component_type in skill_container_entity.GetComponentTypes())
        {
            if (!typeof(IModifier).IsAssignableFrom(component_type)) continue;
            var modifier = (IModifier)skill_container_entity.GetComponent(component_type);
            ids.Add(modifier.ModifierAsset.id);
            if (modifier is PlaceholderModifier placeholder && placeholder.ModifierAssetIds != null)
            {
                ids.UnionWith(placeholder.ModifierAssetIds);
            }
        }

        return ids;
    }

    private static Entity SelectSkillForEnhancement(ActorExtend ae)
    {
        var skillList = new List<Entity>();
        var accumWeight = new List<float>();
        float total = 0f;

        foreach (var skill in ae.all_skills)
        {
            if (skill.IsNull || !skill.HasComponent<SkillContainer>()) continue;
            if (skill.GetComponent<SkillContainer>().Asset.SpecializedExecution.HasValue) continue;
            var level = GetSkillModifierLevel(skill);
            var weight = 1f / (1f + level * ContentSetting.SkillEnhanceLowLevelWeightFactor);
            if (weight <= 0f) continue;
            total += weight;
            accumWeight.Add(total);
            skillList.Add(skill);
        }

        if (skillList.Count == 0) return default;
        return skillList[RdUtils.RandomIndexWithAccumWeight(accumWeight)];
    }

    private static int GetSkillModifierLevel(Entity skillContainerEntity)
    {
        return CollectModifierIds(skillContainerEntity).Count;
    }

    private static float CalculateEnhanceSuccessRate(ActorExtend ae, string source, int skillLevel)
    {
        var baseChance = source switch
        {
            SkillEnhanceSources.SmallUpgradeSuccess => ContentSetting.SkillEnhanceBaseChanceSmallSuccess,
            SkillEnhanceSources.SmallUpgradeFailed => ContentSetting.SkillEnhanceBaseChanceSmallFailed,
            SkillEnhanceSources.LargeUpgradeSuccess => ContentSetting.SkillEnhanceBaseChanceLargeSuccess,
            SkillEnhanceSources.LargeUpgradeFailed => ContentSetting.SkillEnhanceBaseChanceLargeFailed,
            _ => ContentSetting.SkillEnhanceBaseChanceSmallFailed
        };

        var intelligence = Mathf.Max(0f, ae.GetStat(S.intelligence));
        var intelligenceBonus = intelligence * ContentSetting.SkillEnhanceIntelligenceBonusFactor;
        var levelPenalty = skillLevel * ContentSetting.SkillEnhancePerModifierPenalty;
        return Mathf.Clamp(baseChance + intelligenceBonus - levelPenalty,
            ContentSetting.SkillEnhanceChanceMin,
            ContentSetting.SkillEnhanceChanceMax);
    }

    private static bool TryEnhanceSkillContainer(ActorExtend ae, Entity targetSkill)
    {
        if (!targetSkill.HasComponent<SkillContainer>()) return false;

        var targetContainer = targetSkill.GetComponent<SkillContainer>();
        var sameEntitySkills = new List<Entity>();
        foreach (var skill in ae.all_skills)
        {
            if (skill.IsNull || skill.Id == targetSkill.Id) continue;
            if (!skill.HasComponent<SkillContainer>()) continue;
            var container = skill.GetComponent<SkillContainer>();
            if (container.SkillEntityAssetID != targetContainer.SkillEntityAssetID) continue;
            sameEntitySkills.Add(skill);
        }

        var existingIds = CollectModifierIds(targetSkill);
        var conflictKeys = CollectConflictKeys(existingIds);
        var candidateAssets = new List<SkillModifierAsset>();
        var candidateAccumWeights = new List<float>();
        float total = 0f;

        foreach (SkillModifierAsset asset in ModClass.I.SkillServices.ModifierLib.list)
        {
            if (asset == null) continue;
            if (asset.id == PlaceholderModifier.PlaceholderAssetId) continue;
            if (asset.IsDisabled) continue;
            if (asset.OnAddOrUpgrade == null) continue;

            var baseWeight = asset.Rarity.Weight() * asset.WeightMod;
            if (baseWeight <= 0f) continue;

            var alreadyHas = existingIds.Contains(asset.id);
            if (!alreadyHas && asset.ConflictKeys.Any(conflictKeys.Contains)) continue;

            var weight = baseWeight * (alreadyHas
                ? ContentSetting.SkillEnhanceExistingModifierWeight
                : ContentSetting.SkillEnhanceNewModifierWeight);
            weight *= targetContainer.Asset.GetModifierWeightMultiplier(asset);
            if (weight <= 0f) continue;

            var similarityPenalty = EvaluateCandidateSimilarityPenalty(targetSkill, sameEntitySkills, asset);
            if (similarityPenalty <= 0f) continue;

            total += weight * similarityPenalty;
            candidateAccumWeights.Add(total);
            candidateAssets.Add(asset);
        }

        if (candidateAssets.Count == 0) return false;

        var chosenAsset = candidateAssets[RdUtils.RandomIndexWithAccumWeight(candidateAccumWeights)];
        var builder = new SkillContainerBuilder(targetSkill);
        if (!(chosenAsset.OnAddOrUpgrade?.Invoke(builder) ?? false)) return false;

        builder.Build(SkillContainerBuildMode.Runtime, ae.Base);
        return true;
    }

    private static float EvaluateCandidateSimilarityPenalty(Entity targetSkill, IReadOnlyList<Entity> sameEntitySkills, SkillModifierAsset candidate)
    {
        var simulated = targetSkill.Store.CloneEntity(targetSkill);
        try
        {
            var builder = new SkillContainerBuilder(simulated);
            if (!(candidate.OnAddOrUpgrade?.Invoke(builder) ?? false))
            {
                return 0f;
            }

            builder.Build();

            if (sameEntitySkills == null || sameEntitySkills.Count == 0)
            {
                return 1f;
            }

            float maxSimilarity = 0f;
            foreach (var otherSkill in sameEntitySkills)
            {
                if (otherSkill.IsNull || !otherSkill.HasComponent<SkillContainer>()) continue;
                maxSimilarity = Mathf.Max(maxSimilarity, ComputeSkillSimilarity(simulated, otherSkill));
            }

            if (maxSimilarity >= ContentSetting.SkillEnhanceSimilarityRejectThreshold)
            {
                return 0f;
            }

            return Mathf.Clamp01(1f - maxSimilarity * ContentSetting.SkillEnhanceSimilarityPenaltyScale);
        }
        finally
        {
            if (!simulated.IsNull)
            {
                simulated.AddTag<TagRecycle>();
            }
        }
    }

    private static bool TryCreateBranchPrototype(ActorExtend ae, string source, Entity sourceSkill, int sourceSkillLevel)
    {
        var branchChance = ContentSetting.SkillBranchBaseChanceOnEnhanceFail
                           + sourceSkillLevel * ContentSetting.SkillBranchPerModifierBonus;
        if (source == SkillEnhanceSources.LargeUpgradeFailed)
        {
            branchChance += 0.15f;
        }
        branchChance = Mathf.Clamp(branchChance, 0f, ContentSetting.SkillBranchMaxChance);
        if (!Randy.randomChance(branchChance)) return false;

        if (!sourceSkill.HasComponent<SkillContainer>()) return false;
        var sourceAsset = sourceSkill.GetComponent<SkillContainer>().Asset;
        if (sourceAsset == null) return false;

        var candidates = CollectSameSeriesSkillAssets(sourceAsset);
        if (candidates.Count == 0) return false;

        candidates.Shuffle();
        foreach (var candidate in candidates)
        {
            var prototype = new SkillContainerBuilder(candidate).Build(SkillContainerBuildMode.Runtime, ae.Base);
            if (prototype.IsNull || !prototype.HasComponent<SkillContainer>())
            {
                if (!prototype.IsNull) prototype.AddTag<TagRecycle>();
                continue;
            }

            var duplicated = false;
            foreach (var ownedSkill in ae.all_skills)
            {
                if (ownedSkill.IsNull || !ownedSkill.HasComponent<SkillContainer>()) continue;
                if (IsSkillStructureDuplicate(prototype, ownedSkill))
                {
                    duplicated = true;
                    break;
                }
                var similarity = ComputeSkillSimilarity(prototype, ownedSkill);
                if (similarity < ContentSetting.SkillBranchDuplicateRejectThreshold) continue;
                duplicated = true;
                break;
            }

            if (duplicated)
            {
                prototype.AddTag<TagRecycle>();
                continue;
            }

            ae.LearnSkill(prototype, false);
            return true;
        }

        return false;
    }

    private static List<SkillEntityAsset> CollectSameSeriesSkillAssets(SkillEntityAsset sourceAsset)
    {
        var result = new List<SkillEntityAsset>();
        foreach (var candidate in ModClass.I.SkillServices.SkillLib.list)
        {
            if (candidate == null || !candidate.CanBeLearned || candidate.SpecializedExecution.HasValue) continue;
            if (candidate.PrefabEntity.IsNull || !candidate.PrefabEntity.HasComponent<SkillEntity>()) continue;
            if (candidate.Type != sourceAsset.Type) continue;
            if (!IsSameSeriesSkillEntity(sourceAsset, candidate)) continue;
            result.Add(candidate);
        }

        if (result.Count == 0 && sourceAsset != null)
        {
            result.Add(sourceAsset);
        }

        return result;
    }

    private static bool IsSkillStructureDuplicate(Entity a, Entity b)
    {
        if (!a.HasComponent<SkillContainer>() || !b.HasComponent<SkillContainer>()) return false;

        var containerA = a.GetComponent<SkillContainer>();
        var containerB = b.GetComponent<SkillContainer>();
        if (containerA.SkillEntityAssetID != containerB.SkillEntityAssetID) return false;

        var modifiersA = CollectModifierIds(a);
        var modifiersB = CollectModifierIds(b);
        if (!modifiersA.SetEquals(modifiersB)) return false;

        var hasTrajectoryA = a.TryGetComponent(out Trajectory trajectoryA);
        var hasTrajectoryB = b.TryGetComponent(out Trajectory trajectoryB);
        if (hasTrajectoryA != hasTrajectoryB) return false;
        if (hasTrajectoryA && trajectoryA.ID != trajectoryB.ID) return false;

        if ((containerA.OnTravel == null) != (containerB.OnTravel == null)) return false;
        if (containerA.OnTravel != null && containerB.OnTravel != null && containerA.OnTravel != containerB.OnTravel) return false;

        return true;
    }

    private static bool IsSameSeriesSkillEntity(SkillEntityAsset sourceAsset, SkillEntityAsset candidateAsset)
    {
        if (sourceAsset == null || candidateAsset == null) return false;
        if (sourceAsset == candidateAsset) return true;

        var sourceSemantics = SkillSemanticCollector.NewSet();
        var candidateSemantics = SkillSemanticCollector.NewSet();
        SkillSemanticCollector.CollectAssetSemantics(sourceAsset, sourceSemantics);
        SkillSemanticCollector.CollectAssetSemantics(candidateAsset, candidateSemantics);
        if (sourceSemantics.Overlaps(candidateSemantics))
        {
            return true;
        }

        return GetPrimaryElementIndex(sourceAsset.Element) == GetPrimaryElementIndex(candidateAsset.Element);
    }

    private static int GetPrimaryElementIndex(ElementComposition composition)
    {
        var values = composition.AsArray();
        var index = 0;
        var maxValue = float.MinValue;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] <= maxValue) continue;
            maxValue = values[i];
            index = i;
        }

        return index;
    }

    private static HashSet<SkillConflictKey> CollectConflictKeys(HashSet<string> modifierIds)
    {
        var keys = new HashSet<SkillConflictKey>();
        foreach (var id in modifierIds)
        {
            var asset = ModClass.I.SkillServices.ModifierLib.get(id);
            if (asset == null) continue;
            keys.UnionWith(asset.ConflictKeys);
        }

        return keys;
    }

    private static HashSet<SemanticAsset> CollectModifierSemantics(HashSet<string> modifierIds)
    {
        var semantics = SkillSemanticCollector.NewSet();
        foreach (var id in modifierIds)
        {
            var asset = ModClass.I.SkillServices.ModifierLib.get(id);
            if (asset == null) continue;
            SkillSemanticCollector.CollectDescriptorSemantics(asset.Semantics, semantics);
        }

        return semantics;
    }

    private static float ComputeSkillSimilarity(Entity a, Entity b)
    {
        if (!a.HasComponent<SkillContainer>() || !b.HasComponent<SkillContainer>()) return 0f;

        var aModifierIds = CollectModifierIds(a);
        var bModifierIds = CollectModifierIds(b);
        var modifierSimilarity = ComputeJaccardSimilarity(aModifierIds, bModifierIds);

        var aSemantics = CollectModifierSemantics(aModifierIds);
        var bSemantics = CollectModifierSemantics(bModifierIds);
        var semanticSimilarity = ComputeJaccardSimilarity(aSemantics, bSemantics);

        var hasTrajectoryA = a.TryGetComponent(out Trajectory trajectoryA);
        var hasTrajectoryB = b.TryGetComponent(out Trajectory trajectoryB);
        var motionSimilarity = 0f;
        if (hasTrajectoryA && hasTrajectoryB)
        {
            motionSimilarity = trajectoryA.ID == trajectoryB.ID ? 1f : 0f;
        }

        var aContainer = a.GetComponent<SkillContainer>();
        var bContainer = b.GetComponent<SkillContainer>();
        if (aContainer.OnTravel != null && bContainer.OnTravel != null && aContainer.OnTravel == bContainer.OnTravel)
        {
            motionSimilarity = Mathf.Max(motionSimilarity, 1f);
        }

        return Mathf.Clamp01(modifierSimilarity * 0.5f + semanticSimilarity * 0.25f + motionSimilarity * 0.25f);
    }

    private static float ComputeJaccardSimilarity<T>(HashSet<T> a, HashSet<T> b)
    {
        if ((a == null || a.Count == 0) && (b == null || b.Count == 0))
        {
            return 0f;
        }

        int intersection = 0;
        if (a != null && b != null)
        {
            foreach (var value in a)
            {
                if (b.Contains(value)) intersection++;
            }
        }

        var union = (a?.Count ?? 0) + (b?.Count ?? 0) - intersection;
        if (union <= 0) return 0f;
        return intersection / (float)union;
    }

    /// <summary>
    /// 评估功法的综合价值（用于转修决策）
    /// </summary>
    /// <returns>评分值，越高越好</returns>
    public static float EvaluateCultibookValue(this ActorExtend ae, CultibookAsset cultibook)
    {
        if (cultibook == null) return 0f;
        
        float score = 0f;
        
        // 1. 品阶评分（0-36分）
        // 人级(Stage 0, Level 0-8) = 0-8分
        // 地级(Stage 1, Level 0-8) = 9-17分
        // 天级(Stage 2, Level 0-8) = 18-26分
        // 仙级(Stage 3, Level 0-8) = 27-35分
        int stageLevel = cultibook.Level.Stage * 9 + cultibook.Level.Level;
        score += stageLevel;
        
        // 2. 灵根契合度评分（0-10分）
        float affinity = 1f;
        if (ae.HasElementRoot())
        {
            affinity = ElementRootAffinityResolver.Resolve(ae.GetElementRoot(), cultibook).Combined;
        }
        score += affinity * 10f;
        
        return score;
    }

    /// <summary>
    /// 获取所有可转修的功法（包括了解的功法和身上的功法书）
    /// </summary>
    public static List<CultibookAsset> GetAvailableCultibooksForSwitch(this ActorExtend ae)
    {
        var result = new List<CultibookAsset>();
        var mainCultibook = ae.GetMainCultibook();
        
        // 1. 添加了解的功法（排除当前主修）
        var knownCultibooks = ae.GetAllMaster<CultibookAsset>();
        foreach (var (cultibook, mastery) in knownCultibooks)
        {
            if (cultibook == null) continue;
            if (mainCultibook != null && cultibook.id == mainCultibook.id) continue;
            
            // 检查境界要求
            if (ae.HasCultisys<Xian>())
            {
                ref var xian = ref ae.GetCultisys<Xian>();
                if (cultibook.MinLevel > xian.CurrLevel || cultibook.MaxLevel < xian.CurrLevel) continue;
            }
            
            // 检查灵根要求
            if (ae.HasElementRoot())
            {
                if (!cultibook.ElementReq.Check(ae.GetElementRoot())) continue;
            }
            
            result.Add(cultibook);
        }
        
        return result;
    }

    /// <summary>
    /// 选择最佳转修功法（评估所有可用功法，选择评分最高的）
    /// </summary>
    public static CultibookAsset SelectBestCultibookToSwitch(this ActorExtend ae)
    {
        var availableCultibooks = ae.GetAvailableCultibooksForSwitch();
        if (availableCultibooks.Count == 0) return null;
        
        var mainCultibook = ae.GetMainCultibook();
        var currentScore = mainCultibook != null ? ae.EvaluateCultibookValue(mainCultibook) : 0f;
        
        CultibookAsset bestCultibook = null;
        float bestScore = currentScore;
        
        // 需要显著提升（至少15%）才值得转修
        float minImprovement = currentScore * 1.15f;
        
        foreach (var cultibook in availableCultibooks)
        {
            float score = ae.EvaluateCultibookValue(cultibook);
            
            // 如果新功法评分明显更高，考虑转修
            if (score > bestScore && score >= minImprovement)
            {
                bestScore = score;
                bestCultibook = cultibook;
            }
        }
        
        return bestCultibook;
    }

    /// <summary>
    /// 尝试改进功法（创建新功法并转修）
    /// </summary>
    public static bool TryImproveCultibook(this ActorExtend ae)
    {
        var mainCultibook = ae.GetMainCultibook();
        if (mainCultibook == null) return false;
        
        float mastery = ae.GetMainCultibookMastery();
        if (mastery < 100f) return false;
        
        var actor = ae.Base;
        if (actor.city == null) return false;
        var city = actor.city;
        if (city.getBuildingWithBookSlot() == null) return false;
        
        // 计算成功率（基于智慧）
        float intelligence = ae.GetStat(S.intelligence);
        // 基础成功率50%，智慧每10点增加1%成功率，最高90%
        float successRate = Mathf.Clamp(0.5f + intelligence / 10f * 0.01f, 0.5f, 0.9f);
        
        if (!Randy.randomChance(successRate))
        {
            return false;
        }
        
        var improvedCultibook = BookManagerTools.CreateImprovedCultibook(mainCultibook, ae);
        if (improvedCultibook == null) return false;
        
        var newBook = World.world.books.WriteCultibookBook(actor, improvedCultibook, 100);
        if (newBook == null || !World.world.books.TryStoreBookInCity(actor, newBook)) return false;
        
        ae.Master(improvedCultibook, 100);
        
        // 无代价转修到改进版功法
        // 将原主修变为了解
        if (ae.HasComponent<ActorCultibookState>())
        {
            ref var stateRef = ref ae.GetComponent<ActorCultibookState>();
            var oldMastery = stateRef.MainMastery;
            ae.Master(mainCultibook, oldMastery * 0.5f);
            
            // 直接设置新主修功法（无代价）
            stateRef.MainCultibookId = improvedCultibook.id;
            stateRef.MainMastery = 100f;
            stateRef.AccumulatedTime = 0;
            stateRef.InitSkillProgress();
            
            UpdateTimedCultivationTag(ae, improvedCultibook);
            ae.MarkCultiwayStatsDirty();
        }
        else
        {
            ae.SetMainCultibook(improvedCultibook);
            ae.AddMainCultibookMastery(80f);
        }
        
        return true;
    }
}
