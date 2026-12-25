using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Knowledge;

/// <summary>原本和增订本共用学习入口，增订本只补读读者尚未掌握的部分。</summary>
internal static class Editions
{
    /// <summary>只允许以仍能查阅的本门原件为底本。</summary>
    internal static bool Available(Actor actor, Book book) => SectScripturePolicy.CanAccess(actor, book) &&
        (actor.hasTag("can_read_any_book") || actor.hasLanguage() && actor.language.id == book.data.language_id);

    /// <summary>修订须保留至少一章或有实际传承关系。单篇改写必须能追溯到底稿。</summary>
    internal static BookEdition Prepare(Actor actor, long parent, string note, Chapter[] pages)
    {
        var book = World.world.books.get(parent);
        if (!Available(actor, book)) return null;
        var original = Volume.Contents(book).ToArray();
        if (original.Length == 0 || original.Length > pages.Length) return null;
        for (int i = 0; i < original.Length; i++)
        {
            if (original[i].Kind != pages[i].Kind) return null;
            if (original[i].Key == pages[i].Key)
            {
                // 旧篇仍用原稿，防止抄入现场半径、降低深度或替换原作者的术式。
                pages[i] = original[i];
            }
            else if (original.Length == 1 && KnowledgeRegistry.Find(pages[i].Key)?.Sources.Contains(original[i].Key) != true)
                return null;
        }
        var source = original.Select(p => p.Key).ToArray();
        if (!pages.Any(p => source.Contains(p.Key) || KnowledgeRegistry.Find(p.Key)?.Sources.Any(source.Contains) == true))
            return null;
        var edition = new BookEdition
        {
            Parent = parent, Root = Volume.Printing(book)?.Root ?? parent, Editor = actor.id,
            Title = book.data.name, Author = book.data.author_name, Original = source,
            Note = note?.Trim(), Year = WorldCalendar.Year(World.world.getCurWorldTime())
        };
        return edition.Valid ? edition : null;
    }

    /// <summary>原本仍可反复精研。新版按本人已会的内容跳过旧篇，首次阅读则正常学习全册。</summary>
    internal static IEnumerable<Chapter> Remaining(ActorExtend reader, Book book)
    {
        var chapters = Volume.Contents(book);
        if (Volume.Printing(book) == null) return chapters;
        return chapters.Where(page => Scholarship.Topic(page) is { } topic &&
            !(topic.Known?.Invoke(reader, page) ?? (topic.Score(reader, page, book.GetExtend()) <= 0)));
    }

    /// <summary>贡献和耗时按同一份目录折算。</summary>
    internal static float Fraction(Actor actor, Book book)
    {
        if (Volume.Printing(book) == null) return 1;
        int count = Volume.Contents(book).Count();
        return count == 0 ? 1 : (float)Remaining(actor.GetExtend(), book).Count() / count;
    }
}
