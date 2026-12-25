using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Knowledge;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Sects;

/// <summary>选题与交稿共用同一份藏书条件。传递书目和去向编号，交稿前才重新取得实物。</summary>
internal static class SectScriptureContributionPlanner
{
    internal sealed class Shelf(string id, string name, ScriptureBookDestination destination, IEnumerable<long> books)
    {
        internal readonly string Id = id, Name = name;
        internal readonly ScriptureBookDestination Destination = destination;
        private readonly Dictionary<string, float> index = Volume.Index(books);
        internal bool Adds(Chapter chapter) => Volume.Adds(index, chapter);
        internal bool Accepts(Chapter[] chapters, BookEdition edition) =>
            chapters.Any(Adds) || edition?.CommentKey is { } key && !index.ContainsKey(key);
    }

    internal static IEnumerable<Shelf> Shelves(Actor actor)
    {
        if (actor == null || actor.isRekt() || !actor.isAlive() || !actor.hasCity() ||
            !actor.hasLanguage() || !actor.hasCulture()) yield break;
        var sect = actor.GetExtend().sect;
        if (SectScripturePolicy.CanContribute(actor, sect))
            yield return new Shelf("sect:" + sect.id, sect.name, ScriptureBookDestination.ForSect(sect), sect.Scriptures.BookIds);
        var city = actor.getCity();
        if (city != null && !city.isRekt() && city.hasBookSlots())
            yield return new Shelf("city:" + city.id, city.name, ScriptureBookDestination.ForCity(city), city.getBooks());
    }

    /// <summary>先补宗门缺卷，其次补本城。只从有实际增益的主题中选择。</summary>
    internal static bool TryWrite(Actor actor)
    {
        var shelves = Shelves(actor).ToArray();
        if (shelves.Length == 0) return false;
        var sources = Scholarship.Sources(actor.GetExtend()).ToArray();
        if (shelves[0].Id.StartsWith("sect:", StringComparison.Ordinal) &&
            Knowledge.Inquiry.Publish(actor.GetExtend(), shelves[0], sources)) return true;
        foreach (var shelf in shelves)
        {
            var options = sources.Where(shelf.Adds).ToArray();
            if (options.Length == 0) continue;
            return ScriptureWritingService.Store(actor, shelf, [options[UnityEngine.Random.Range(0, options.Length)]]);
        }
        return false;
    }
}
