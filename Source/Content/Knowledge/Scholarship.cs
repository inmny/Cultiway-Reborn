using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Knowledge;

/// <summary>知识只提供来源、学习和实际用途。收藏、收费、抄写、排序和界面共用。</summary>
internal sealed class Subject(string key)
{
    internal readonly string Key = key, Icon = "cultiway/icons/books/" + key;
    /// <summary>只在界面取图时读取本章定稿，选题和战斗不生成贴图。</summary>
    internal Action<Visuals.BookArt, Chapter> Illustrate;
    internal string Name => Scholarship.Text(Key);
    internal Func<BookTypeAsset> Binding = () => BookTypes.Compendium;
    internal Func<ActorExtend, Chapter, bool> Known;
    internal bool Experiment;
    /// <summary>提供已确认术式的编号。只在本人也学会相应法术时参与推演。</summary>
    internal Func<ActorExtend, Chapter, IEnumerable<string>> References;
    /// <summary>该门类可以验收的做法，输入来自同一张书案。</summary>
    internal Func<ResearchInputs, IEnumerable<Proposal>> Combine;
    internal Func<ActorExtend, IEnumerable<Chapter>> Sources;
    internal Func<Entity, Chapter> Record;
    internal Func<Chapter, bool> Valid = _ => true;
    internal Func<ActorExtend, Chapter, BookExtend, float> Score =
        (actor, chapter, _) => StudyNotes.Read(actor).Any(note => note.Key == chapter.Key) ? 0 : 150;
    internal Func<ActorExtend, Chapter, bool> Study = StudyNotes.Remember;
    internal Action<BookExtend, Chapter> Attach;
    internal Func<BookExtend, Chapter> Legacy;
    /// <summary>读取定稿供卷首、逐篇解读和版本比较。无需查看者或作者在场。</summary>
    internal Func<Chapter, PageFacts> Read;
    internal Func<ActorExtend, Chapter, bool> Practice;
    internal Func<ActorExtend, Chapter, string> Requirement;
}

/// <summary>书册、著书任务、城市和宗门共用一份知识目录。不缓存人物、书或临时物件。</summary>
internal static partial class Scholarship
{
    internal const int Limit = 12;
    internal static string Text(string key) => ("Cultiway.Book." + key).Localize();
    internal static string Format(string key, params object[] args) => string.Format(Text(key), args);

    internal static readonly Subject Method = new("Method")
    {
        Binding = () => BookTypes.Cultibook,
        Illustrate = (art, p) => art.Method(Libraries.Manager.CultibookLibrary.get(p.Id)),
        References = (_, p) => Libraries.Manager.CultibookLibrary.get(p.Id)?.SkillPool?
            .Where(s => !s.SkillContainer.IsNull).Select(s => SpellId(s.SkillContainer)) ?? [],
        Known = (a, p) => Libraries.Manager.CultibookLibrary.get(p.Id) is { } method && a.GetMaster(method) > 0,
        Sources = a => a.GetAllMaster<CultibookAsset>().Where(x => x.Item2 > 0).Select(x => MethodPage(x.Item1, x.Item2)),
        Study = (a, p) =>
        {
            var method = Libraries.Manager.CultibookLibrary.get(p.Id);
            if (method == null) return false;
            if (a.GetMainCultibook() == null) a.SetMainCultibook(method);
            if (a.GetMainCultibook() == method)
            {
                if (a.GetMainCultibookMastery() >= 100) return false;
                a.AddMainCultibookMastery(1);
                a.Master(method, a.GetMainCultibookMastery());
            }
            else
            {
                float known = a.GetMaster(method);
                if (known >= 50) return false;
                a.Master(method, Mathf.Min(known + 1, 50));
            }
            return true;
        },
        Score = (a, p, _) => SectScriptureStudyPlanner.MethodScore(a, Libraries.Manager.CultibookLibrary.get(p.Id)),
        Attach = (b, p) => b.Master(Libraries.Manager.CultibookLibrary.get(p.Id), p.Depth),
        Legacy = b => b.E.TryGetComponent(out Cultibook old) && old.Asset != null
            ? MethodPage(old.Asset, b.GetMaster(old.Asset)) : null,
        Read = ReadMethod
    };

    internal static readonly Subject Medicine = new("Medicine")
    {
        Binding = () => BookTypes.Elixirbook,
        Illustrate = (art, p) => art.Medicine(Libraries.Manager.ElixirLibrary.get(p.Id)),
        Combine = DevelopMedicine,
        Known = (a, p) => Libraries.Manager.ElixirLibrary.get(p.Id) is { } medicine && a.GetMaster(medicine) > 0,
        Experiment = true,
        Sources = a => a.GetAllMaster<ElixirAsset>().Where(x => x.Item2 > 0).Select(x => MedicinePage(x.Item1, x.Item2)),
        Study = (a, p) =>
        {
            var formula = Libraries.Manager.ElixirLibrary.get(p.Id);
            if (formula == null || a.GetMaster(formula) >= Cultiway.Const.SectConst.ScriptureStudyElixirMasteryCap) return false;
            a.Master(formula, a.GetMaster(formula) + 1);
            return true;
        },
        Score = (a, p, b) => SectScriptureStudyPlanner.MedicineScore(a, Libraries.Manager.ElixirLibrary.get(p.Id), b),
        Attach = (b, p) => b.Master(Libraries.Manager.ElixirLibrary.get(p.Id), p.Depth),
        Legacy = b => b.E.TryGetComponent(out Elixirbook old) && old.Asset != null
            ? MedicinePage(old.Asset, b.GetMaster(old.Asset)) : null,
        Read = ReadMedicine
    };

    internal static readonly Subject Spell = new("Spell")
    {
        Binding = () => BookTypes.Skillbook,
        Illustrate = (art, p) => { if (!p.Skill.IsNull) art.Spell(SpellId(p.Skill)); },
        Combine = DevelopSpell,
        Known = (a, p) => SkillOwnershipService.Knows(a, p.Id),
        Sources = a => a.GetLearnedSkillsInOrder().Where(Transferable).Select(SpellPage),
        Study = (a, p) => Transferable(p.Skill) && SkillOwnershipService.Learn(a, p.Skill, clone: true) == SkillOwnershipResult.Added,
        Score = (a, p, b) => Transferable(p.Skill) ? SectScriptureStudyPlanner.SpellScore(a, p.Skill, b) : 0,
        Attach = (b, p) => b.E.AddRelation(new SkillMasterRelation { SkillContainer = p.Skill }),
        Legacy = b => b.E.TryGetComponent(out Skillbook old) && !old.SkillContainer.IsNull
            ? SpellPage(old.SkillContainer) : null,
        Read = ReadSpell
    };

    internal static readonly Subject[] Topics = [Method, Spell, Medicine, .. Designs()];
    private static readonly Dictionary<string, Subject> topics = Topics.ToDictionary(s => s.Key);
    internal static Subject Topic(Chapter page) => page?.Kind != null && topics.TryGetValue(page.Kind, out var topic) ? topic : null;
    /// <summary>读档先验证目录，再由各玩法检查结构。缺失的配方不能进入复现操作。</summary>
    internal static bool Valid(Chapter page)
    {
        if (page == null || string.IsNullOrEmpty(page.Id) || string.IsNullOrEmpty(page.Kind) ||
            float.IsNaN(page.Depth) || float.IsInfinity(page.Depth) || page.Depth < 0) return false;
        return Topic(page)?.Valid(page) ?? true;
    }

    internal static Chapter MethodPage(CultibookAsset asset, float depth) => new()
        { Kind = Method.Key, Id = asset.id, Title = asset.Name, Rank = asset.Level, Depth = depth };
    internal static Chapter MedicinePage(ElixirAsset asset, float depth) => new()
        { Kind = Medicine.Key, Id = asset.id, Title = asset.GetName() + Text("Medicine"), Depth = depth,
            Rank = asset.recipe_context.quality_stage * 9 };
    internal static Chapter SpellPage(Entity skill) => new()
        { Kind = Spell.Key, Id = SkillContainerSignature.Build(skill), Skill = skill, Depth = 100, Title = SkillName(skill) };
    private static bool Transferable(Entity skill) => !skill.IsNull && !skill.HasComponent<SourceGrantedSkill>() &&
        skill.TryGetComponent(out SkillContainer value) && value.Asset != null && !value.Asset.SealedOnly;
    private static string SkillName(Entity skill)
    {
        string id = skill.GetComponent<SkillContainer>().SkillEntityAssetID;
        if (SpellV4Catalog.TryGet(id, out var spell)) return spell.Label.Localize();
        return skill.HasName && !string.IsNullOrEmpty(skill.Name.value) ? skill.Name.value : id.Localize();
    }

    /// <summary>原版读完和主动研读都从同一处交付，未满足条件的章节可留待下次。</summary>
    internal static int Study(Actor actor, Book book)
    {
        var reader = actor.GetExtend();
        if (!reader.HasCultisys<Xian>()) return 0;
        int learned = 0;
        var acquired = new List<Chapter>();
        foreach (var page in Editions.Remaining(reader, book).ToArray())
        {
            var topic = Topic(page);
            bool known = topic?.Known?.Invoke(reader, page) == true;
            if (topic?.Study(reader, page) != true) continue;
            if (!known) acquired.Add(page);
            learned++;
            if (reader.sect is { } sect && SectScripturePolicy.CanAccess(actor, book))
                Tradition.Record(sect, page, actor.id, true);
        }
        if (learned > 0) Inquiry.Observe(reader, Motive.Reading, learned);
        if (acquired.Count > 0)
        {
            // 学习在此之前已经结算。不能因为附带的记事失败重复交付。
            try { BookVoices.Learned(actor, book, acquired.ToArray()); }
            catch (Exception error) { ModClass.LogError(error.ToString()); }
        }
        return learned;
    }

    /// <summary>目录按所学、实物和已经读懂的图谱合并，同一内容只展示一次。</summary>
    internal static IEnumerable<Chapter> Sources(ActorExtend actor)
    {
        var seen = new HashSet<string>();
        foreach (var topic in Topics)
        {
            if (topic.Sources == null) continue;
            foreach (var page in topic.Sources(actor))
                if (seen.Add(page.Key)) yield return page;
        }
        foreach (var page in StudyNotes.Read(actor))
            if (Topic(page) != null && seen.Add(page.Key)) yield return page;
        foreach (var item in actor.GetItems())
        {
            if (!item.IsAvailable()) continue;
            foreach (var topic in Topics)
                if (topic.Record?.Invoke(item) is { } page && seen.Add(page.Key)) yield return page;
        }
    }

    /// <summary>旧书保留原书号、作者、已有掌握关系和技能实体，不在恢复时触发重写或奖励。</summary>
    internal static void Upgrade(BookExtend book)
    {
        if (book.HasComponent<Volume>()) return;
        foreach (var topic in Topics)
            if (topic.Legacy?.Invoke(book) is { } chapter)
            {
                book.AddComponent(new Volume { Chapters = [chapter] });
                return;
            }
    }

    /// <summary>成书时冻结内容。创建或入藏失败，由同一清理入口收回书和本册复制的技能。</summary>
    internal static Book Write(Actor actor, IReadOnlyList<Chapter> pages, BookEdition edition = null)
    {
        if (pages.Count is < 1 or > Limit || pages.Any(p => Topic(p) == null) ||
            pages.Select(p => p.Key).Distinct().Count() != pages.Count) return null;
        var type = pages.Count == 1 ? Topic(pages[0]).Binding() : BookTypes.Compendium;
        var book = World.world.books.NewBook(actor, type);
        if (book == null) return null;
        var copies = new List<Chapter>();
        try
        {
            var record = book.GetExtend();
            foreach (var page in pages)
            {
                var copy = page.Copy();
                copies.Add(copy);
                Topic(copy).Attach?.Invoke(record, copy);
            }
            var contents = copies.ToArray();
            record.AddComponent(new Volume
            {
                Chapters = contents, Edition = edition, Imprint = BookVoices.Sign(actor, contents)
            });
            // 原版功法提示和道统入口仍从单册书签读取功法。
            if (type == BookTypes.Cultibook) record.AddComponent(new Cultibook(pages[0].Id));
            record.AddComponent(ItemLevel.FromValue(copies.Max(p => p.Rank)));
            book.data.name = BookVoices.Title(contents, edition);
            return book;
        }
        catch (Exception ex)
        {
            ModClass.LogError(ex.ToString());
            Discard(book, copies);
            return null;
        }
    }

    internal static void Discard(Book book, IEnumerable<Chapter> copies = null)
    {
        foreach (var page in copies ?? Volume.Contents(book))
            if (!page.Skill.IsNull) page.Skill.DeleteEntity();
        World.world.books.DisposeUncommittedBook(book);
    }
}
