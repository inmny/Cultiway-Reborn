using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Sects;

public static class SectScriptureStudyPlanner
{
    public static bool CanPlan(Actor actor)
    {
        if (!CanStartStudy(actor)) return false;

        ActorExtend actorExtend = actor.GetExtend();
        Sect sect = actorExtend.sect;
        IReadOnlyList<long> bookIds = sect.Scriptures.BookIds;
        for (int i = 0; i < bookIds.Count; i++)
        {
            Book book = World.world.books.get(bookIds[i]);
            if (!CanReadBook(actor, book)) continue;
            float score = GetStudyScore(actor, actorExtend, sect, book) * SectTraitRules.GetStudyScoreMultiplier(sect, book);
            if (score > 0f) return true;
        }

        return false;
    }

    public static bool TryCreatePlan(Actor actor, out SectScriptureStudyPlan plan)
    {
        plan = default;

        if (!CanStartStudy(actor)) return false;

        ActorExtend actorExtend = actor.GetExtend();
        Sect sect = actorExtend.sect;
        var candidates = new List<StudyCandidate>();
        IReadOnlyList<long> bookIds = sect.Scriptures.BookIds;
        for (int i = 0; i < bookIds.Count; i++)
        {
            Book candidate = World.world.books.get(bookIds[i]);
            if (!CanReadBook(actor, candidate)) continue;

            float score = GetStudyScore(actor, actorExtend, sect, candidate) * SectTraitRules.GetStudyScoreMultiplier(sect, candidate);
            if (score <= 0f) continue;

            candidates.Add(new StudyCandidate(candidate, score));
        }

        if (candidates.Count == 0) return false;

        candidates.Sort((left, right) => right.Score.CompareTo(left.Score));
        int count = Mathf.Min(SectConst.ScriptureStudyTopCandidateCount, candidates.Count);
        var picked = Fortune.Choose(actorExtend, candidates, count, static candidate => candidate.Score, out var commit);
        int cost = SectScripturePolicy.GetReadCost(actor, picked.Book);
        plan = new SectScriptureStudyPlan(picked.Book, cost, picked.Score, candidates.Count, commit);
        return true;
    }

    private static bool CanStartStudy(Actor actor)
    {
        if (actor == null || actor.isRekt()) return false;
        if (!actor.hasCity()) return false;
        if (!actor.hasLanguage() && !actor.hasTag("can_read_any_book")) return false;

        ActorExtend ae = actor.GetExtend();
        if (!Knowledge.Scholarship.Student(ae)) return false;

        Sect sect = ae.sect;
        return sect != null && !sect.isRekt() && sect.Scriptures.Count > 0;
    }

    internal static bool CanReadBook(Actor actor, Book book, bool local = false)
    {
        if (book == null || book.isRekt()) return false;
        if (!book.isReadyToBeRead()) return false;
        if (!actor.hasTag("can_read_any_book") && (!actor.hasLanguage() || book.data.language_id != actor.language.id)) return false;

        return local || SectScripturePolicy.CanAccess(actor, book)
               && SectScripturePolicy.CanAffordRead(actor, book);
    }

    internal static float GetStudyScore(Actor actor, ActorExtend ae, Sect sect, Book book)
    {
        float score = 0;
        foreach (var page in Knowledge.Editions.Remaining(ae, book))
        {
            if (!Knowledge.Scholarship.Qualified(ae, page)) continue;
            float interest = Knowledge.Scholarship.Topic(page)?.Score(ae, page, book.GetExtend()) ?? 0;
            if (interest > 0) score = Mathf.Max(score, interest + Core.Knowledge.Tradition.Preference(sect, page.Key));
        }
        return score;
    }

    internal static float MethodScore(ActorExtend ae, CultibookAsset cultibook)
    {
        var sect = ae.sect;
        if (cultibook == null) return 0f;

        using var survey = CultivationEnvironmentService.Survey.For(ae);
        CultibookAsset mainCultibook = ae.GetMainCultibook();
        float score = 0f;
        if (mainCultibook == cultibook)
        {
            float missingMastery = 100f - ae.GetMainCultibookMastery();
            if (missingMastery <= 0f) return 0f;
            score = 350f + missingMastery;
        }
        else if (mainCultibook == null)
        {
            score = 300f;
        }
        else
        {
            float knownMastery = ae.GetMaster(cultibook);
            if (knownMastery < SectConst.ScriptureStudyKnownCultibookCap)
            {
                score = 120f + SectConst.ScriptureStudyKnownCultibookCap - knownMastery;
            }

            float valueDelta = ae.EvaluateCultibookValue(cultibook, survey) - ae.EvaluateCultibookValue(mainCultibook, survey);
            if (valueDelta > 0f)
            {
                score += 80f + valueDelta * 4f;
            }
        }

        if (score <= 0f) return 0f;

        score += 90 * PathSupport.Interest(ae, cultibook, survey);
        score += OpportunityWorld.Current.SchoolWeight(ae, cultibook) * 4;
        if (sect != null && sect.GetDoctrineCultibook() == cultibook)
        {
            score += 120f;
        }

        if (ae.HasElementRoot())
        {
            score += ElementRootAffinityResolver.Resolve(ae.GetElementRoot(), cultibook).Combined * 80f;
        }

        if (ae.TryGetComponent(out Xian xian))
        {
            score = ApplyCultibookLevelFit(score, cultibook, xian.CurrLevel);
        }

        if (score > 0) score += OpportunityWorld.Current.Affinity(ae.Base.current_tile, cultibook.id);
        return score + (int)cultibook.Level * 3f;
    }

    private static float ApplyCultibookLevelFit(float score, CultibookAsset cultibook, int actorLevel)
    {
        if (actorLevel < cultibook.MinLevel)
        {
            int gap = cultibook.MinLevel - actorLevel;
            return gap > 2 ? 0f : score * 0.35f;
        }

        if (actorLevel > cultibook.MaxLevel)
        {
            return score * 0.6f;
        }

        return score + 50f;
    }

    internal static float SpellScore(ActorExtend ae, Entity skillContainer, BookExtend bookExtend)
    {
        if (skillContainer.IsNull || !skillContainer.HasComponent<SkillContainer>()) return 0f;
        if (ae.HasSimilarSkill(skillContainer)) return 0f;

        float score = 160f + GetItemLevelScore(bookExtend) * 2f;
        if (IsMainCultibookSkill(ae, skillContainer, out int levelRequirement))
        {
            score += 120f;
            if (ae.TryGetComponent(out Xian xian) && xian.CurrLevel >= levelRequirement)
            {
                score += 60f;
            }
        }

        return score;
    }

    private static bool IsMainCultibookSkill(ActorExtend ae, Entity skillContainer, out int levelRequirement)
    {
        levelRequirement = 0;

        using var survey = CultivationEnvironmentService.Survey.For(ae);
        CultibookAsset mainCultibook = ae.GetMainCultibook();
        if (mainCultibook?.SkillPool == null) return false;

        for (int i = 0; i < mainCultibook.SkillPool.Count; i++)
        {
            SkillPoolEntry entry = mainCultibook.SkillPool[i];
            if (entry.SkillContainer.IsNull || !entry.SkillContainer.HasComponent<SkillContainer>()) continue;
            if (!SkillContainerUtils.IsSimilar(entry.SkillContainer, skillContainer)) continue;

            levelRequirement = entry.LevelRequirement;
            return true;
        }

        return false;
    }

    internal static float MedicineScore(ActorExtend ae, ElixirAsset elixir, BookExtend bookExtend)
    {
        if (elixir == null) return 0f;

        float mastery = ae.GetMaster(elixir);
        if (mastery >= SectConst.ScriptureStudyElixirMasteryCap) return 0f;

        return 120f + SectConst.ScriptureStudyElixirMasteryCap - mastery + GetItemLevelScore(bookExtend) * 2f;
    }

    private static int GetItemLevelScore(BookExtend bookExtend)
    {
        if (!bookExtend.HasComponent<ItemLevel>()) return 0;

        return bookExtend.GetComponent<ItemLevel>();
    }

    private readonly struct StudyCandidate
    {
        public StudyCandidate(Book book, float score)
        {
            Book = book;
            Score = score;
        }

        public Book Book { get; }
        public float Score { get; }
    }
}
