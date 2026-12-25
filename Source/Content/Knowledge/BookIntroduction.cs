using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Language;
using Cultiway.Utils.Extension;
using static Cultiway.Content.Knowledge.Scholarship;

namespace Cultiway.Content.Knowledge;

/// <summary>先读主篇和各篇的联系，再叙本次增删。定稿与预览共用，不依赖读者的修为。</summary>
internal sealed class BookIntroduction
{
    /// <summary>仅保留最近打开的书。按书册自有的首篇区分重印，缓存内容不持有人物、书或术式。</summary>
    private static readonly Dictionary<Chapter, BookIntroduction> recent = new();
    /// <summary>缓存所用的界面语言。</summary>
    private static string language;

    /// <summary>短提要、卷首和展开后的全文。</summary>
    internal readonly string Brief, Opening, Full;

    /// <summary>切换世界、语言或重载资源后，下一次查阅重新取词。</summary>
    internal static void Clear() => recent.Clear();

    /// <summary>只对有目录的成书缓存。原版书沿用自身说明。</summary>
    internal static BookIntroduction For(Book book)
    {
        var chapters = Volume.Contents(book);
        if (chapters.FirstOrDefault() is not { } first) return null;
        if (language != LocalizedTextManager.instance.language)
        {
            Clear();
            language = LocalizedTextManager.instance.language;
        }
        if (recent.TryGetValue(first, out var value)) return value;
        if (recent.Count >= 256) recent.Clear();
        return recent[first] = new BookIntroduction(chapters.ToArray(), Volume.Printing(book));
    }

    /// <summary>短文优先交代用途，全文保留材料、同源关系、修订和目录。</summary>
    internal BookIntroduction(Chapter[] pages, BookEdition edition)
    {
        var outline = new BookOutline(pages);
        var facts = pages.ToDictionary(page => page, PageFacts.Of);
        var main = facts[outline.Main];
        var topics = outline.Subjects;
        bool collection = topics.Length > 1;
        string list = JoinNames(topics.Select(p => Topic(p)?.Name).Distinct());
        var subject = new Referent(outline.Main.Key, outline.Main.Title);
        var plan = new ContentPlan();
        if (collection)
        {
            plan.Add(new Evidence(subject, Meaning.Property, "topics"),
                Phrase.Term("Cultiway.Book.Intro.Collection", CountWord(pages.Length), list), 100);
            plan.Add(new Evidence(subject, Meaning.Relation, "subjects"),
                Phrase.Term("Cultiway.Book.Intro.List", JoinNames(topics.Select(p => p.Title))), 75);
        }
        else plan.Include(main.Body);

        if (outline.Appendix.Length > 0)
            plan.Add(new Evidence(subject, Meaning.Relation, "appendix"),
                Phrase.Term("Cultiway.Book.Intro.Appendix", CountWord(outline.Appendix.Length),
                    JoinNames(outline.Appendix.Select(p => p.Title))), edition == null ? 93 : 20, 1);

        foreach (var link in Relations(topics, facts).Distinct())
            plan.Add(new Evidence(subject, Meaning.Relation, "connection"), Phrase.Literal(link), 77, 1);
        if (edition != null)
        {
            plan.Add(new Evidence(subject, Meaning.Change, "edition"), Phrase.Literal(Revision(pages, edition)), 96, 2);
            if (Amendments(edition) is { Length: > 0 } updates)
                plan.Add(new Evidence(subject, Meaning.Change, "changes"), Phrase.Literal(updates), 98, 2);
            if (!string.IsNullOrWhiteSpace(edition.Note))
                plan.Add(new Evidence(subject, Meaning.Event, "note"), Phrase.Literal(Text("Comment") + edition.Note), 88, 3);
        }

        Brief = plan.Write(WritingStyle.Brief, Chinese ? 45 : 115).Text;
        Opening = plan.Write(WritingStyle.Manual, Chinese ? 94 : 215).Text;
        if (pages.Length > 1)
            plan.Add(new Evidence(subject, Meaning.Relation, "contents"),
                Phrase.Term("Cultiway.Book.Intro.Contents", JoinNames(pages.Select(p => p.Title))), 1, 4);
        else plan.Add(new Evidence(subject, Meaning.Property, "details"), Phrase.Literal(main.Detail), 1, 4);
        Full = plan.Write(WritingStyle.Manual).Text;
    }

    /// <summary>工序看实际部位，推演看直接出处。资料不足时只列目录。</summary>
    private static IEnumerable<string> Relations(Chapter[] topics, Dictionary<Chapter, PageFacts> facts)
    {
        if (topics.Length <= 1) yield break;
        foreach (var page in topics)
        foreach (var other in topics)
        {
            if (other == page) continue;
            if (facts[page].Supplies(facts[other])) yield return Say("Supply", page.Title, other.Title);
            if (KnowledgeRegistry.Find(other.Key)?.Sources.Contains(page.Key) == true)
                yield return Say("Derived", other.Title, page.Title);
        }
        if (topics.Select(p => KnowledgeRegistry.Find(p.Key)?.Branch).Distinct().Count() == 1 &&
            KnowledgeRegistry.Find(topics[0].Key)?.Branch != null) yield return Say("Line");
    }

    /// <summary>按直接底本逐篇核对。贡献和藏书去重不决定一本书是否只加了批注。</summary>
    internal static string Revision(Chapter[] pages, BookEdition edition)
    {
        if (edition == null) return null;
        int revised = edition.Original.Where((key, i) => pages[i].Key != key).Count();
        int added = pages.Length - edition.Original.Length;
        if (revised + added == 0)
            return Say(string.IsNullOrWhiteSpace(edition.Note) ? "Unchanged" : "Commentary", edition.Title);
        var counts = new List<string>();
        if (revised > 0) counts.Add(Say("Revised", CountWord(revised)));
        if (added > 0) counts.Add(Say("Appended", CountWord(added)));
        int kept = edition.Original.Length - revised;
        if (kept > 0) counts.Add(Say("Retained", CountWord(kept)));
        return Say("Based", edition.Title, JoinNames(counts));
    }

    /// <summary>差异项用当前语言展开。未知的旧字段可跳过，不破坏本册其余内容。</summary>
    internal static string Amendments(BookEdition edition, int? part = null)
    {
        if (edition?.Changes == null) return null;
        var items = new List<string>();
        foreach (var group in edition.Changes.Where(c => !part.HasValue || c.Index == part).GroupBy(c => c.Index))
        {
            var changes = new List<string>();
            foreach (var change in group)
            {
                if (Enum.TryParse<ChangeKind>(change.Action, out var kind) &&
                    new Difference(change.Aspect, kind, null, null).Describe(false) is { Length: > 0 } text)
                    changes.Add(text);
            }
            if (changes.Count > 0) items.Add(Say("Amend", CountWord(group.Key + 1), JoinNames(changes)));
        }
        return Prose(items.ToArray());
    }
}
