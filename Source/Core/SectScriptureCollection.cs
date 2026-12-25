using System.Collections.Generic;
using Cultiway.Content;
using Cultiway.Abstract;
using System.Linq;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Utils;
using Cultiway.Debug;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Core;

/// <summary>
/// 管理宗门藏经阁中的藏书索引、去重和分类统计。
/// </summary>
public sealed class SectScriptureCollection
{
    private readonly Sect _sect;

    internal SectScriptureCollection(Sect sect)
    {
        _sect = sect;
    }

    public IReadOnlyList<long> BookIds => _sect.data.ScriptureBookIDs;
    public int Count => _sect.data.ScriptureBookIDs.Count;

    internal void Reset()
    {
        _sect.data.ScriptureBookIDs = new List<long>();
        RefreshStats();
    }

    public bool Add(Book book)
    {
        if (book == null || book.isRekt()) return false;
        if (Contains(book))
        {
            SectVerifyLog.Log("ScriptureAddSkip", $"sect={SectVerifyLog.Sect(_sect)} book={SectVerifyLog.Book(book)} reason=duplicate");
            return false;
        }

        _sect.data.ScriptureBookIDs.Add(book.id);
        RefreshStats();
        SectVerifyLog.Log("ScriptureAdd", $"sect={SectVerifyLog.Sect(_sect)} book={SectVerifyLog.Book(book)} cultibooks={_sect.data.CultibookCount} elixirs={_sect.data.ElixirRecipeCount} skills={_sect.data.SkillbookCount}");
        return true;
    }

    /// <summary>按内容而非题名查重。合订本只要补足一章即有收藏价值。</summary>
    private bool Contains(Book book)
    {
        if (_sect.data.ScriptureBookIDs.Contains(book.id)) return true;
        var index = Volume.Index(BookIds);
        if (Volume.Printing(book)?.CommentKey is { } key && !index.ContainsKey(key)) return false;
        return !Volume.Contents(book).Any(page => Volume.Adds(index, page));
    }

    /// <summary>合订本在每个实际包含的分类下各出现一次。</summary>
    internal IEnumerable<Book> Shelf(string kind = null) => BookIds.Select(id => World.world.books.get(id))
        .Where(book => book != null && !book.isRekt() && (kind == null || Volume.Contents(book).Any(p => p.Kind == kind)));

    /// <summary>一册可以属于多个门类，同一门类在一册只计一次。保留原版三项统计入口。</summary>
    internal Dictionary<string, int> SubjectCounts() => Shelf()
        .SelectMany(book => Volume.Contents(book).Select(page => page.Kind).Distinct())
        .GroupBy(kind => kind).ToDictionary(group => group.Key, group => group.Count());

    internal void RefreshStats()
    {
        var counts = SubjectCounts();
        int CountFor(BookTypeAsset type) => type.GetExtend<BookTypeAssetExtend>().subject is { } key && counts.TryGetValue(key, out int n) ? n : 0;
        _sect.data.CultibookCount = CountFor(BookTypes.Cultibook);
        _sect.data.ElixirRecipeCount = CountFor(BookTypes.Elixirbook);
        _sect.data.SkillbookCount = CountFor(BookTypes.Skillbook);
    }
}
