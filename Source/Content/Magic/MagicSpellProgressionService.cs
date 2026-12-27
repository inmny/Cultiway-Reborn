using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Components;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Utils;
using Cultiway.Utils;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>
/// 负责记录法术使用积累，并在主动研究任务中完成个人改进和魔网上传。
/// </summary>
public static class MagicSpellProgressionService
{
    /// <summary>
    /// 记录一次由施法者自身支付资源并完成的施法序列；齐射、连射和散射产生的多发弹体仍只计作一次使用。
    /// 卷轴、符箓等预付载体不代表施法者掌握或练习了该法术，因此不进入个人使用积累。
    /// </summary>
    public static void RecordCompletedCast(ActorExtend actor, Entity castContainer, int emittedCount,
        SkillCastFundingSource fundingSource)
    {
        if (fundingSource == SkillCastFundingSource.Prepaid) return;

        // 只处理活着的魔法师实际完成的施法序列；空序列和非 mana 技能不产生使用积累。
        if (actor == null || actor.Base.isRekt() || emittedCount <= 0 || !actor.HasCultisys<Magic>()) return;
        if (!SkillCastResourceResolver.UsesResource(castContainer, SkillCastResources.Mana)) return;

        // 先同步技能所有权和知识关系。若旧版本刚被替换，则按法术族找到施法者当前掌握的版本。
        MagicKnowledgeService.Synchronize(actor);
        var trackedContainer = ResolveTrackedContainer(actor, castContainer);
        if (trackedContainer.IsNull || !MagicKnowledgeService.Ensure(actor, trackedContainer)) return;

        // 每个完成的施法序列固定增加一点进度；达到阈值后只解锁主动研究任务，不在战斗事件中改进。
        var now = GetWorldTime();
        ref var knowledge = ref actor.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(trackedContainer);
        knowledge.TotalCastCount++;
        ref var mage = ref actor.GetCultisys<Magic>();
        mage.practice.Record(mage.level, 1);
        knowledge.ImprovementProgress += Testing.SimulationLab.Rate("study", actor.Base);
        knowledge.LastUsedWorldTime = now;
    }

    /// <summary>
    /// 判断魔法师是否至少有一个法术已经满足主动改进条件。
    /// </summary>
    public static bool ShouldImprove(ActorExtend actor)
    {
        if (!CanImprove(actor)) return false;
        MagicKnowledgeService.Synchronize(actor);

        if (Trial(actor, out var draft)) return Due(draft);
        var now = GetWorldTime();
        foreach (var relation in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
        {
            if (TryResolveReadySpell(actor, relation.SkillContainer, now, out _, out _, out _)) return true;
        }
        return false;
    }

    /// <summary>
    /// 无副作用地判断现有知识关系中是否存在已经达到改良阈值的法术。
    /// </summary>
    public static bool CanImproveNow(ActorExtend actor)
    {
        if (!CanImprove(actor)) return false;

        if (Trial(actor, out var draft)) return Due(draft);
        var now = GetWorldTime();
        foreach (var knowledge in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
        {
            var source = knowledge.SkillContainer;
            if (source.IsNull || !actor.OwnsLearnedSkill(source)) continue;
            if (!SkillCastResourceResolver.UsesResource(source, SkillCastResources.Mana)) continue;

            var profile = MagicSpellProfile.ResolveReadOnly(source);
            if (profile == null || now < knowledge.NextImprovementAttemptWorldTime) continue;
            var threshold = ResolveImprovementThreshold(actor, profile, knowledge.ImprovementCount);
            if (knowledge.ImprovementProgress >= threshold) return true;
        }
        return false;
    }

    /// <summary>
    /// 每次研究只进行一步，先提出试稿，后续任务按实效验收并发表。
    /// </summary>
    public static bool TryImproveAndPublish(ActorExtend actor)
    {
        if (!CanImprove(actor)) return false;
        MagicKnowledgeService.Synchronize(actor);

        var now = GetWorldTime();
        if (Trial(actor, out var draft)) return Due(draft) && Review(actor, draft, now);
        using var readySpells = new ListPool<Entity>();
        foreach (var relation in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
        {
            if (TryResolveReadySpell(actor, relation.SkillContainer, now, out _, out _, out _))
                readySpells.Add(relation.SkillContainer);
        }
        if (!readySpells.Any()) return false;

        var source = readySpells.GetRandom();
        if (!TryResolveReadySpell(actor, source, now, out _, out var knowledge, out _))
            return false;
        if (BeginTrial(actor, source, knowledge)) return true;

        // 失败不消耗使用积累，只设置下一次允许执行研究任务的时间。
        if (actor.OwnsLearnedSkill(source) && MagicKnowledgeService.Ensure(actor, source))
        {
            ref var current = ref actor.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(source);
            current.NextImprovementAttemptWorldTime = now +
                                                      MagicSetting.MagicSpellImprovementRetryYears *
                                                      TimeScales.SecPerYear;
        }
        return false;
    }

    private static bool TryResolveReadySpell(ActorExtend actor, Entity source, double now,
        out MagicSpellProfile profile, out MagicSpellKnowledgeRelation knowledge, out float threshold)
    {
        profile = null;
        knowledge = default;
        threshold = 0f;
        if (source.IsNull || !actor.OwnsLearnedSkill(source)) return false;
        if (!SkillCastResourceResolver.UsesResource(source, SkillCastResources.Mana)) return false;
        if (!MagicKnowledgeService.Ensure(actor, source)) return false;

        profile = MagicSpellProfile.Resolve(source);
        if (profile == null) return false;
        knowledge = actor.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(source);
        if (now < knowledge.NextImprovementAttemptWorldTime) return false;

        threshold = ResolveImprovementThreshold(actor, profile, knowledge.ImprovementCount);
        return knowledge.ImprovementProgress >= threshold;
    }

    private static bool CanImprove(ActorExtend actor)
    {
        return actor != null && !actor.Base.isRekt() && actor.HasCultisys<Magic>();
    }

    /// <summary>
    /// 根据法术环位、既有改进次数和施法者智力计算下一次改进所需的使用积累。
    /// </summary>
    public static float ResolveImprovementThreshold(ActorExtend actor, MagicSpellProfile profile,
        int improvementCount)
    {
        var ringFactor = 1f + Mathf.Max(0, profile?.Ring ?? 0) *
            MagicSetting.MagicSpellImprovementRingUseFactor;
        var improvementFactor = 1f + Mathf.Max(0, improvementCount) *
            MagicSetting.MagicSpellImprovementCountUseFactor;
        var intelligence = actor == null ? 0f : Mathf.Max(0f, actor.GetStat(S.intelligence));
        var intelligenceFactor = Mathf.Sqrt(1f + intelligence /
            MagicSetting.MagicSpellImprovementIntelligenceScale);
        return Mathf.Max(1f, MagicSetting.MagicSpellImprovementBaseUses * ringFactor * improvementFactor /
                             intelligenceFactor);
    }

    /// <summary>
    /// 新稿只占一个临时试用位。正式知识和原作都保留到验收。
    /// </summary>
    private static bool BeginTrial(ActorExtend actor, Entity source, MagicSpellKnowledgeRelation knowledge)
    {
        // 当前魔法等级决定候选允许达到的最高环位，避免改进出施法者无法理解的版本。
        ref var magic = ref actor.GetCultisys<Magic>();
        int seed = unchecked((int)actor.Base.id * 73856093 ^ (int)knowledge.TotalCastCount * 19349663);
        var candidate = MagicSpellImprovementPlanner.SelectCandidate(actor, source,
            Cultisyses.GetMaxSpellRing(magic.CurrLevel), seed, out bool templateAdded);
        if (candidate.IsNull) return false;

        string candidateId = candidate.GetComponent<SkillContainer>().SkillEntityAssetID;
        // 若施法者已经掌握结构完全相同的其他技能，则该候选不能替换源技能。
        var candidateSignature = SkillContainerSignature.Build(candidate);
        if (candidateSignature == SkillContainerSignature.Build(source) || HasOwnedDuplicate(actor, source, candidateSignature))
        {
            SpellV4Creations.Discard(candidate, candidateId, templateAdded);
            return false;
        }

        if (SkillOwnershipService.Learn(actor, candidate) != SkillOwnershipResult.Added)
        {
            SpellV4Creations.Discard(candidate, candidateId, templateAdded);
            return false;
        }
        actor.E.AddRelation(new MagicSpellKnowledgeRelation
        {
            SkillContainer = candidate, LearnedWorldTime = GetWorldTime(),
            Source = MagicSpellKnowledgeSource.SelfCreated, TrialOf = SkillContainerSignature.Build(source)
        });
        return true;
    }

    /// <summary>取得正在试用的真实术式，演武和人物说明可据此识别试稿。</summary>
    public static Entity CurrentTrial(ActorExtend actor) =>
        actor != null && Trial(actor, out var draft) ? draft.SkillContainer : default;

    internal static bool Trial(ActorExtend actor, out MagicSpellKnowledgeRelation trial)
    {
        foreach (var note in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
            if (note.TrialOf != null && !note.SkillContainer.IsNull && actor.OwnsLearnedSkill(note.SkillContainer))
            {
                trial = note;
                return true;
            }
        trial = default;
        return false;
    }

    internal static bool Draft(ActorExtend actor, Entity skill) =>
        MagicKnowledgeService.Contains(actor, skill) &&
        actor.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(skill).TrialOf != null;

    private static bool Due(MagicSpellKnowledgeRelation trial) => trial.Effective > 0 || trial.TotalCastCount >= 3 ||
        GetWorldTime() - trial.LearnedWorldTime >= 2 * TimeScales.SecPerYear;

    /// <summary>由日程在出手之后验收。多次落空、超时或失去原作时撤回试稿，不改动原作。</summary>
    private static bool Review(ActorExtend actor, MagicSpellKnowledgeRelation trial, double now)
    {
        var candidate = trial.SkillContainer;
        Entity source = default;
        foreach (var note in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
            if (note.TrialOf == null && !note.SkillContainer.IsNull &&
                SkillContainerSignature.Build(note.SkillContainer) == trial.TrialOf)
            {
                source = note.SkillContainer;
                break;
            }
        var manager = MagicWebManager.Instance;
        var profile = MagicSpellProfile.ResolveReadOnly(candidate);
        if (source.IsNull || trial.Effective <= 0 || manager == null || profile == null ||
            profile.Ring > Cultisyses.GetMaxSpellRing(actor.GetCultisys<Magic>().level) ||
            !TryResolveReadySpell(actor, source, now, out _, out var knowledge, out var threshold))
        {
            SkillOwnershipService.Forget(actor, candidate);
            actor.E.RemoveRelation<MagicSpellKnowledgeRelation>(candidate);
            if (!source.IsNull)
                actor.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(source).NextImprovementAttemptWorldTime =
                    now + MagicSetting.MagicSpellImprovementRetryYears * TimeScales.SecPerYear;
            return false;
        }
        var publish = manager.TryPublish(candidate, actor);
        if (!publish.Success) return false;
        var canonical = publish.Container;
        var basis = Knowledge.Scholarship.SpellPage(source);
        if (canonical != candidate && SkillOwnershipService.Replace(actor, candidate, canonical) != SkillOwnershipResult.Replaced)
            return false;
        if (SkillOwnershipService.Forget(actor, source) != SkillOwnershipResult.Forgotten) return false;
        actor.E.RemoveRelation<MagicSpellKnowledgeRelation>(candidate);
        actor.E.RemoveRelation<MagicSpellKnowledgeRelation>(source);
        actor.E.AddRelation(new MagicSpellKnowledgeRelation
        {
            SkillContainer = canonical,
            LearnedWorldTime = now,
            Source = MagicSpellKnowledgeSource.SelfCreated,
            TotalCastCount = knowledge.TotalCastCount + trial.TotalCastCount,
            Effective = trial.Effective,
            Pinned = knowledge.Pinned,
            ImprovementProgress = Mathf.Max(0f, knowledge.ImprovementProgress - threshold),
            ImprovementCount = knowledge.ImprovementCount + 1,
            LastUsedWorldTime = trial.LastUsedWorldTime,
            LastImprovedWorldTime = now,
            NextImprovementAttemptWorldTime = now +
                                              MagicSetting.MagicSpellImprovementRetryYears *
                                              TimeScales.SecPerYear
        });
        // 本次上传和采用都属于明确访问，刷新动态魔网条目的存活时间。
        manager.Touch(canonical);
        actor.GetCultisys<Magic>().research?.Published(actor, canonical.GetComponent<SkillContainer>().SkillEntityAssetID);
        Knowledge.Scholarship.Credit(actor, nameof(Magic), 6);
        Society.Academy.Contribute(actor, 3);
        Knowledge.ResearchService.Complete(actor, Knowledge.Scholarship.SpellPage(canonical), basis);
        ModClass.LogInfo($"[{actor}] 改进并上传法术: {source.Id} -> {canonical.Id} ({publish.Status})");
        return true;
    }

    /// <summary>
    /// 判断施法者除待替换源技能外，是否已经掌握结构签名相同的技能。
    /// </summary>
    private static bool HasOwnedDuplicate(ActorExtend actor, Entity source, string signature)
    {
        foreach (var owned in actor.GetLearnedSkillsInOrder())
        {
            if (owned.IsNull || owned == source) continue;
            if (SkillContainerSignature.Build(owned) == signature) return true;
        }
        return false;
    }

    /// <summary>
    /// 取得本次使用应累计到的当前技能版本；旧版本刚被替换时按法术族映射到新版本。
    /// </summary>
    private static Entity ResolveTrackedContainer(ActorExtend actor, Entity castContainer)
    {
        if (actor.OwnsLearnedSkill(castContainer)) return castContainer;
        var castProfile = MagicSpellProfile.Resolve(castContainer);
        if (castProfile == null) return default;

        foreach (var relation in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
        {
            var known = relation.SkillContainer;
            if (known.IsNull || !actor.OwnsLearnedSkill(known)) continue;
            var knownProfile = MagicSpellProfile.Resolve(known);
            if (knownProfile?.FamilySignature == castProfile.FamilySignature) return known;
        }
        return default;
    }

    /// <summary>
    /// 返回当前世界时间；尚未进入世界时返回零。
    /// </summary>
    private static double GetWorldTime()
    {
        return World.world?.map_stats?.world_time ?? 0d;
    }
}
