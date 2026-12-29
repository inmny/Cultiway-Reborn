using System;
using System.Linq;
using Cultiway.Content.Events;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Utils;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using static Cultiway.Content.Knowledge.Scholarship;

namespace Cultiway.Content.Knowledge;

/// <summary>推演和生产只在正式交付时登记。原玩法决定所需材料、条件及成败。</summary>
internal static class ResearchService
{
    /// <summary>生产研究以选定的做法为参考。物件加工后可能已消耗，立项时核实并保留出处。</summary>
    internal static bool Refer(ActorExtend actor, Chapter page)
    {
        if (Topic(page)?.Experiment != true || !Sources(actor).Any(p => p.Key == page.Key)) return false;
        KnowledgeRegistry.Register(page, null);
        actor.E.AddComponent(new ResearchProject
        {
            Reference = page.Key, Title = page.Title, Year = WorldCalendar.Year(World.world.getCurWorldTime())
        });
        return true;
    }

    /// <summary>角色已经掌握的术式才能作为本次推演的直接来源。</summary>
    internal static void RecordSpell(ActorExtend actor, Entity skill, bool created, params string[] sources)
    {
        var parents = actor.GetLearnedSkillsInOrder().Where(s => s != skill &&
            s.TryGetComponent(out SkillContainer value) && sources.Contains(value.SkillEntityAssetID));
        var chapters = parents.Select(SpellPage).ToArray();
        if (created) Complete(actor, SpellPage(skill), chapters);
        else
        {
            // 领悟世界已有的配方时，学习者不取得创作者署名。
            foreach (var chapter in chapters) KnowledgeRegistry.Register(chapter, null);
            KnowledgeRegistry.Register(SpellPage(skill), null, chapters.Select(p => p.Key).ToArray());
        }
    }

    /// <summary>保留功法实际结构，排除名称、文案和本次注册的随机编号。</summary>
    internal static string MethodRules(CultibookAsset method) => JsonConvert.SerializeObject(new
    {
        Level = (int)method.Level, method.Lines, method.Clause, method.ElementReq, method.CultivateMethodId, method.ElementAffinityThreshold,
        method.MinLevel, method.MaxLevel, method.Semantics, method.ConflictConditions, method.SynergyConditions,
        Stats = method.FinalStats?._stats_list?.OrderBy(s => s.id, StringComparer.Ordinal).Select(s => new { s.id, s.value }),
        Pool = method.SkillPool?.Select(s => new
        {
            Skill = SkillContainerSignature.Build(s.SkillContainer), s.MasteryThreshold, s.LevelRequirement, s.BaseChance
        }).OrderBy(s => s.Skill, StringComparer.Ordinal)
    });

    /// <summary>成品事件发生在转交之后，允许工匠记下本人研究的图谱。</summary>
    internal static void Produced(ProductionCompletedEvent result) => Product(result.Producer, result.Product);

    internal static void Product(ActorExtend actor, Entity item)
    {
        if (actor == null || item.IsNull || !actor.E.TryGetComponent(out ResearchProject project)) return;
        var topic = Topics.FirstOrDefault(t => t.Experiment && project.Reference.StartsWith(t.Key + "/", StringComparison.Ordinal));
        if (topic?.Record?.Invoke(item) is { } page) Complete(actor, page);
    }

    /// <summary>只接受定稿。未改变内容不消耗研究选题，已在世界中出现过的结果沿用原署名。</summary>
    internal static void Complete(ActorExtend actor, Chapter page, params Chapter[] parents)
    {
        if (page == null) return;
        var topic = Topic(page);
        var keys = parents.Where(p => p != null).Select(p => p.Key).ToList();
        bool project = actor.E.TryGetComponent(out ResearchProject active) && topic?.Experiment == true &&
            active.Reference.StartsWith(page.Kind + "/", StringComparison.Ordinal) && KnowledgeRegistry.Find(active.Reference) != null;
        if (project) keys.Add(active.Reference);
        if (keys.Contains(page.Key)) return;
        foreach (var parent in parents) KnowledgeRegistry.Register(parent, null);
        KnowledgeRegistry.Register(page, actor.Base, keys.ToArray());
        Organizations.Registry.Observe(actor.Base.id,"Result",page.Key);
        if (keys.Count > 0 && topic?.Practice != null) StudyNotes.Remember(actor, page);
        if (project) actor.E.RemoveComponent<ResearchProject>();
    }
}
