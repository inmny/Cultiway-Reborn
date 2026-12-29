using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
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
        if (!elixir_entity.IsAvailable() || !elixir_entity.HasComponent<Elixir>() ||
            ae?.Base == null || ae.Base.isRekt() || !ae.Base.isAlive()) return false;
        ref Elixir elixir = ref elixir_entity.GetComponent<Elixir>();
        ElixirAsset elixir_asset = Libraries.Manager.ElixirLibrary.get(elixir.elixir_id);
        try
        {
            if (elixir_asset == null || elixir_asset.consumable_check_action?.Invoke(ae, elixir_entity, ref elixir) == false)
                return false;
            if (elixir_asset.effect_action?.Invoke(ae, elixir_entity, ref elixir) != true) return false;
        }
        catch (Exception e)
        {
            ModClass.LogError($"[{elixir_entity.Id}] ElixirAsset({elixir.elixir_id}).consumed_action error: {e}");
            return false;
        }

        ModClass.LogInfo($"[{ae}] consumes {elixir_entity.Id}({elixir.elixir_id})");
        ActorActions.Play(ae.Base, ActorActionId.Drink, ActorActionSource.Activity);
        SpecialItemIconVfx.QueueConsumeElixir(ae.Base, elixir_entity);
        var experiment = Testing.SimulationLab.Active;
        experiment?.Used(elixir_entity, "consume");
        long item = experiment == null ? 0 : elixir_entity.Pid;
        string formula = elixir.elixir_id;
        long dose = HistoryFacts.Item(ae.Base, elixir_entity, "Consume");
        if (dose > 0 && ae.E.TryGetComponent(out Crafting.ElixirCourse course))
            foreach (var track in course.Tracks)
                if (track.Dose == 0 && track.Formula == formula) track.Dose = dose;
        elixir_entity.DeleteEntity();
        experiment?.Session.Record("elixir.consumed", ae.Base.id, item);
        return true;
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
        if (stateRef.MainCultibookId != null && stateRef.MainCultibookId != cultibook.id &&
            !ModClass.I.WorldSaves.Restoring) OpportunityWorld.Current.EndLink(ae.Base.id);
        stateRef.MainCultibookId = cultibook.id;
        stateRef.MainMastery = 0;
        stateRef.AccumulatedTime = 0;
        stateRef.SkillProgress = null;
        stateRef.Notes?.Switch(stateRef.MainCultibookId);
        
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
        // 首次掌握由 Master 记入。已有主修的自然精进只记跨过的关口。
        if (state.MainMastery>0 && (int)(state.MainMastery/25)<(int)(stateRef.MainMastery/25) &&
            state.MainCultibook is { } book && ae.GetMaster(book)<stateRef.MainMastery)
            OpportunityWorld.Current.Study(ae.Base,book,state.MainMastery,stateRef.MainMastery);
        ae.MarkCultiwayStatsDirty();
    }

    /// <summary>转修预估和正式入门共用已知掌握程度。</summary>
    internal static float TransferMastery(float known) => Math.Max(0, known * .8f);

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
        if (stateRef.Notes != null) stateRef.Notes.Changed = GrowthOutlook.Today;
        float successRate = CalculateSwitchSuccessRate(ae, newCultibook);

        if (!Fortune.Chance(ae, FortuneUse.Study, successRate))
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
        if (stateRef.MainCultibookId != newCultibook.id) OpportunityWorld.Current.EndLink(ae.Base.id);
        stateRef.MainCultibookId = newCultibook.id;
        // 如果有了解程度，部分转化为主修掌握程度
        var knownMastery = ae.GetMaster(newCultibook);
        stateRef.MainMastery = TransferMastery(knownMastery);
        stateRef.AccumulatedTime = 0;
        stateRef.SkillProgress = null;
        stateRef.Notes?.Switch(stateRef.MainCultibookId);
        SchoolPractice.Switched(stateRef.Notes, oldCultibook, newCultibook);
        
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

    /// <summary>从当前主修功法领悟一项传承，满足条件但失败时积累进度。</summary>
    public static bool TryComprehendSkill(this ActorExtend ae)
    {
        if (!GeneralSettings.EnableSkillSystems || ae?.Base?.data == null || !ae.Base.isAlive()) return false;
        var book = ae.GetMainCultibook();
        if (book == null || !ae.HasComponent<ActorCultibookState>() ||
            (book.SkillPool?.Count ?? 0) == 0)
            return false;

        ref var state = ref ae.GetComponent<ActorCultibookState>();
        state.InitSkillProgress();
        int level = LearnedSpellV4Abilities.StudyLevel(ae);
        var known = LearnedSpellV4Abilities.KnownRecipes(ae);
        int pages = state.Notes?.Find(book.id)?.Pages ?? 0;
        foreach (var entry in book.SkillPool)
        {
            if (entry == null || entry.SkillContainer.IsNull ||
                !entry.SkillContainer.TryGetComponent(out SkillContainer skill) ||
                state.MainMastery < entry.MasteryThreshold || level < entry.LevelRequirement) continue;

            if (pages != 0 && book.Pattern is { } plan)
            {
                int layer = (int)Math.Ceiling(entry.MasteryThreshold * (plan.Lines.Length - 1) / 100f);
                if ((pages & 1 << layer) == 0) continue;
            }

            string id = skill.SkillEntityAssetID;
            if (ActionLessons.Contains(id))
            {
                if (!ActionLessons.CanLearn(ae, id) || ActionLessons.Knows(ae, id)) continue;
            }
            else if (!LearnedSpellV4Abilities.IsRecipe(id) || known.Contains(id) ||
                     !LearnedSpellV4Abilities.HasSource(ae, entry.SkillContainer)) continue;

            int skillId = entry.SkillContainer.Id;
            var progress = state.SkillProgress;
            progress.TryGetValue(skillId, out float accumulated);
            float chance = entry.BaseChance * (state.MainMastery / 100f) * (ae.GetStat(S.intelligence) / 50f) +
                           accumulated * .1f;
            if (!Fortune.Chance(ae, FortuneUse.Study, chance))
            {
                progress[skillId] = accumulated + entry.BaseChance * .1f;
                continue;
            }

            if (SkillOwnershipService.Learn(ae, entry.SkillContainer, clone: true) != SkillOwnershipResult.Added)
                continue;
            progress.Remove(skillId);
            return true;
        }

        return false;
    }

    /// <summary>
    /// 检查是否已学习相似术法
    /// </summary>
    public static bool HasSimilarSkill(this ActorExtend ae, Entity skillContainer)
    {
        return !skillContainer.IsNull && skillContainer.HasComponent<SkillContainer>() &&
            Core.Skills.SkillOwnershipService.Knows(ae, Core.Skills.Utils.SkillContainerSignature.Build(skillContainer));
    }


    /// <summary>
    /// 评估功法的综合价值（用于转修决策）
    /// </summary>
    /// <returns>评分值，越高越好</returns>
    public static float EvaluateCultibookValue(this ActorExtend ae, CultibookAsset cultibook)
    {
        using var survey = CultivationEnvironmentService.Survey.For(ae);
        return ae.EvaluateCultibookValue(cultibook, survey);
    }

    /// <summary>成批比较的每个元素与单本走同一条规则。调用方提供结果空间。</summary>
    internal static void EvaluateBooks(ActorExtend owner, CultibookAsset[] books, float[] scores)
    {
        using var survey = CultivationEnvironmentService.Survey.For(owner);
        for (int i = 0; i < books.Length; i++) scores[i] = owner.EvaluateCultibookValue(books[i], survey);
    }

    /// <summary>只在同一次决策内共用调查，避免借用旧的环境价值。</summary>
    internal static float EvaluateCultibookValue(this ActorExtend ae, CultibookAsset cultibook,
        CultivationEnvironmentService.Survey survey)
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
        score += OpportunityWorld.Current.SchoolWeight(ae, cultibook);
        if (survey != null) score += survey.Fit(cultibook) * (survey.Outlook.Reconsider ? 22f : 10f);
        if (ae.HasCultisys<Xian>())
        {
            var support = survey?.SupportOfOwner ?? new PathSupport(ae);
            score += support.Supplement(ae, cultibook) * 6;
        }
        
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
            if (cultibook == null || cultibook.GetCultivateMethod()?.CanCultivate?.Invoke(ae) == false) continue;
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
        using var survey = CultivationEnvironmentService.Survey.For(ae);
        var currentScore = mainCultibook != null ? ae.EvaluateCultibookValue(mainCultibook, survey) : 0f;
        
        CultibookAsset bestCultibook = null;
        float bestScore = currentScore;
        
        // 日常转修保留差额，长期低效时降低换修门槛
        float minImprovement = currentScore + Math.Max(1, currentScore * (GrowthOutlook.Read(ae).Reconsider ? .05f : .15f));
        
        foreach (var cultibook in availableCultibooks)
        {
            float score = ae.EvaluateCultibookValue(cultibook, survey);
            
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
        
        if (!Fortune.Chance(ae, FortuneUse.Study, successRate))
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
            stateRef.SkillProgress = null;
            stateRef.Notes?.Switch(stateRef.MainCultibookId);
            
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
