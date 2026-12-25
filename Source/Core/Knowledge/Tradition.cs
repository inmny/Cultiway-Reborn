using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Core.Knowledge;

/// <summary>宗门各自记录实际传过的分支。首篇和现行篇是内容标识，书毁后不能靠此读回内容。</summary>
public sealed class Tradition
{
    /// <summary>首个独立改作、目前最受传习的版本。</summary>
    public string Branch, Current;
    /// <summary>最近形成支脉的年份、已传过的版本数。</summary>
    public int Year, Versions;
    /// <summary>有限的传习者名录，同一人重读不累加。首位为入藏者。</summary>
    public List<long> Members = new();

    internal bool Established => Members.Count > 1;
    internal bool Valid => !string.IsNullOrEmpty(Branch) && !string.IsNullOrEmpty(Current) &&
        Members is { Count: > 0 and <= 64 } && Versions > 0;

    /// <summary>首次入藏开支，另一人实际学会后成派。新支超过容量时只替换未传出的旧支。</summary>
    internal static void Record(Sect sect, Chapter page, long actor, bool studying)
    {
        if (sect == null || sect.isRekt() || actor <= 0 || KnowledgeRegistry.Find(page.Key) is not { Branch: { } key } entry) return;
        var tracks = sect.data.Traditions ??= new();
        var line = tracks.Find(row => row.Branch == key);
        if (line == null)
        {
            if (studying) return;
            if (tracks.Count >= 24)
            {
                var unused = tracks.FirstOrDefault(row => !row.Established);
                if (unused == null) return;
                tracks.Remove(unused);
            }
            line = new Tradition { Branch = key, Current = page.Key, Versions = 1,
                Year = WorldCalendar.Year(World.world.getCurWorldTime()) };
            tracks.Add(line);
        }
        if (!studying && KnowledgeRegistry.Find(line.Current) is { } prior && entry.Generation > prior.Generation)
        {
            line.Current = page.Key;
            line.Versions++;
        }
        if (line.Members.Count < 64 && !line.Members.Contains(actor))
        {
            line.Members.Add(actor);
            if (line.Members.Count == 2) line.Year = WorldCalendar.Year(World.world.getCurWorldTime());
        }
    }

    /// <summary>同门已传开的路线优先，仍只考虑本人能读或能用的条目。</summary>
    internal static int Preference(Sect sect, string key)
    {
        if (sect == null || sect.isRekt() || sect.data.Traditions == null ||
            KnowledgeRegistry.Find(key)?.Branch is not { } branch) return 0;
        var line = sect.data.Traditions.Find(row => row.Branch == branch);
        return line?.Established == true ? Math.Min(16, 4 + line.Members.Count) + (key == line.Current ? 4 : 0) : 0;
    }
}
