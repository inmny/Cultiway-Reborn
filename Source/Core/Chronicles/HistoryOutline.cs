using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Core.Chronicles;

/// <summary>一次阅读的材料分组。只引用本次检索已取到的事实，可在后台运行。</summary>
public sealed class HistoryOutline
{
    /// <summary>一条经历的起止、转折和完整证据。</summary>
    public sealed class Episode
    {
        /// <summary>同一事件只归入一组，详细年表另保留原顺序。</summary>
        internal readonly List<Fact> Events = new();
        /// <summary>最能代表本段的结果。</summary>
        public Fact Pivot { get; private set; }
        /// <summary>按先后排列的原始回执。</summary>
        public IReadOnlyList<Fact> Evidence => Events;
        /// <summary>一次行动的收尾时刻，用于将穿插经历放回传记。</summary>
        internal Fact Last => Events[Events.Count - 1];
        /// <summary>转折优先，其次看实际证据和重要性。</summary>
        internal static int Weight(Fact fact) => (fact.Major ? 5 : 0) + (fact.Cause != 0 || fact.Links.Count > 0 ? 1 : 0) +
            (fact.Kind switch
            {
                "Advance" or "Found" or "Family" or "Succeed" or "Improve" or "Revise" or "End" or "Peace" or "Death" => 4,
                "Study" or "LearnVolume" or "Lecture" or "Publish" or "Annotate" or "Compose" or "Forge" or "Repair" or "Recover" or "Inherit" => 2,
                _ => 0
            });

        /// <summary>同分取后事，给出过程的实际落点。</summary>
        internal void Add(Fact fact)
        {
            if (Pivot == null || Weight(fact) >= Weight(Pivot)) Pivot = fact;
            Events.Add(fact);
        }
    }

    /// <summary>语义相同的旧资料也可串联。只认同一主体的同一目标、同一件物品或同一次往返。</summary>
    private static string Thread(Fact f, string view)
    {
        if (f.Process.Length > 0) return "@" + f.Process;
        string key = f.Lead.Key;
        var item = f.Role("item").Key;
        if (f.Kind == "Loot" && key == view) return key + "/loot/" + f.Role("previous").Key;
        if (f.Kind == "Loot" && f.Role("previous").Key == view) return key + "/former/" + view;
        if (item != null && f.Kind is not ("Kill" or "Gather")) return item;
        string teacher = f.Role("teacher").Key;
        if (teacher != null) return key + "/teacher/" + teacher;
        return f.Kind switch
        {
            "Failed" or "Advance" => $"{key}/advance/{f.Subject}/{f.Value}",
            "Decline" or "Dry" or "Recover" => key + "/condition",
            "Enter" or "Exit" => key + "/visit/" + f.At.Space,
            "Born" when f.Parties.Any(p => p.Role == "parent" && p.Key == view) => view + "/children",
            "Kill" when key == view => view + "/combat/" + f.At.Space,
            "Work" or "Train" or "Fight" or "Gather" or "Cleanse" or "Wound" or "Cut" => key + "/" + f.Kind + "/" + f.Subject,
            "War" or "Peace" => key + "/conflict",
            _ => null
        };
    }

    /// <summary>受伤记在伤者卷中。只按真实对手身份归入出手者的战事，不以姓名匹配战果。</summary>
    internal static Witness Combatant(Fact f, string view)
    {
        if (f.Kind is "Kill" or "Loot" && f.Lead.Key == view) return f.Lead;
        if (f.Kind == "Wound" && f.Role("opponent").Key == view) return f.Role("opponent");
        return default;
    }

    /// <summary>保留跨期主线的关联，按人生时间切回连续片段。两段短小经历可同章读完。</summary>
    internal static IEnumerable<Episode> Chapters(Fact[] sorted, string view)
    {
        // 一两笔没有可跨越的中间经历，直接保留相邻材料，依旧逐笔检查施受和合句资格。
        if (sorted.Length <= 2)
        {
            var pair = new Episode();
            foreach (var record in sorted) pair.Add(record);
            if (sorted.Length > 0) yield return pair;
            yield break;
        }
        var topics = new Dictionary<Fact, Episode>();
        foreach (var topic in Group(sorted, view))
            foreach (var fact in topic.Events) topics[fact] = topic;
        Episode chapter = null;
        int until = 0;
        for (int i = 0; i < sorted.Length; i++)
        {
            var f = sorted[i];
            if (i < until) continue;
            // 同体系连续进阶以首尾境界为主句，夹在其间的日常活动作为旁证。
            if (f.Kind == "Advance" && f.Lead.Key == view)
            {
                int end = i;
                for (int j = i + 1; j < sorted.Length && j - i < 64; j++)
                {
                    var next = sorted[j];
                    if (next.Lead.Key != view || next.Lead.Name != f.Lead.Name) break;
                    if (next.Kind == "Advance" && next.Subject == f.Subject && next.Value > sorted[end].Value) end = j;
                    else if (next.Major || next.Kind is not ("Kill" or "Gather" or "Collect" or "Train")) break;
                }
                if (end > i)
                {
                    if (chapter != null) yield return chapter;
                    chapter = new Episode();
                    for (int j = i; j <= end; j++) chapter.Add(sorted[j]);
                    yield return chapter;
                    chapter = null;
                    until = end + 1;
                    continue;
                }
            }
            // 在同一空间完成的日常活动随本次行程走。只收已归来的整段，遇到转折或跨层则停。
            if (f.Kind == "Enter" && f.Lead.Key == view)
            {
                until = VisitEnd(sorted, i, view);
                if (until > i)
                {
                    if (chapter != null) yield return chapter;
                    chapter = new Episode();
                    for (int j = i; j < until; j++) chapter.Add(sorted[j]);
                    yield return chapter;
                    chapter = null;
                    continue;
                }
            }
            var fighter = Combatant(f, view);
            if (fighter.Key != null)
            {
                int stop = i + 1;
                while (stop < sorted.Length && stop - i < 128)
                {
                    var next = sorted[stop];
                    if (next.At.Space != f.At.Space || Combatant(next, view).Name != fighter.Name) break;
                    stop++;
                }
                if (stop - i > 1)
                {
                    if (chapter != null) yield return chapter;
                    chapter = new Episode();
                    for (int j = i; j < stop; j++) chapter.Add(sorted[j]);
                    yield return chapter;
                    chapter = null;
                    until = stop;
                    continue;
                }
            }
            if (chapter != null && topics[chapter.Last] != topics[f])
            {
                var last = chapter.Last;
                bool shared = last.Lead.Key == f.Lead.Key && f.Lead.Key == view && last.Lead.Name == f.Lead.Name;
                bool shortLife = shared && chapter.Events.Count <= 2 && topics[f].Events.Count == 1 &&
                    f.At.Year - last.At.Year <= 20 && !last.Major && last.Kind != "Death";
                // 各件战利品可能引用不同的原料或炼制回执。原主视角按在场双方归段。
                bool transfer = last.Kind == "Loot" && last.Role("previous").Key == view &&
                    f.Lead.Key == last.Lead.Key && f.At.Year == last.At.Year && f.At.Space == last.At.Space &&
                    (f.Kind == "Loot" && f.Role("previous").Key == view || f.Kind == "Kill" && f.Role("victim").Key == view);
                if (!shortLife && !transfer)
                {
                    yield return chapter;
                    chapter = null;
                }
            }
            chapter ??= new Episode();
            chapter.Add(f);
        }
        if (chapter != null) yield return chapter;
    }

    /// <summary>完整往返的结束位置。未归、换地、重要相遇单列。</summary>
    internal static int VisitEnd(IReadOnlyList<Fact> rows, int start, string view)
    {
        int end = start;
        bool inside = false;
        for (int i = start; i < rows.Count && i < start + 128; i++)
        {
            var row = rows[i];
            if (row.Lead.Key != view || row.Lead.Name != rows[start].Lead.Name || row.Major) break;
            if (inside && (row.At.Space != rows[end].At.Space || row.Role("place").Key != rows[end].Role("place").Key)) break;
            if (!inside && row.Kind == "Enter") inside = true;
            else if (inside && row.Kind == "Exit") { inside = false; end = i + 1; }
            else if (!inside || row.Kind is not ("Gather" or "Cut" or "Train" or "Work")) break;
        }
        return end;
    }

    /// <summary>先追直接原因，再找同一目标。其余材料依赖仍在回执中可查。</summary>
    public static Episode[] Plan(IEnumerable<Fact> facts, string viewpoint) =>
        Group(facts.OrderBy(x => x.At.Time).ThenBy(x => x.Id), viewpoint)
            .OrderBy(e => e.Last.At.Time).ThenBy(e => e.Last.Id).ToArray();

    /// <summary>已排序的传记材料只扫一遍。</summary>
    private static List<Episode> Group(IEnumerable<Fact> facts, string viewpoint)
    {
        var byId = new Dictionary<long, Episode>();
        var byThread = new Dictionary<string, Episode>(StringComparer.Ordinal);
        var result = new List<Episode>();
        foreach (var f in facts)
        {
            var key = Thread(f, viewpoint);
            Episode episode = null;
            if (f.Cause > 0) byId.TryGetValue(f.Cause, out episode);
            for (int i = 0; i < f.Links.Count && episode == null; i++)
                byId.TryGetValue(f.Links[i].Id, out episode);
            if (episode == null && key != null) byThread.TryGetValue(key, out episode);
            // 长期劳作与战事在时间断档处换段。实名对象和明确关系允许跨年代回顾。
            if (episode != null && (episode.Events.Count >= 64 ||
                f.Kind is "Gather" or "Kill" or "Work" or "Train" or "Cleanse" &&
                f.At.Year - episode.Last.At.Year > 10)) episode = null;
            if (episode == null)
            {
                episode = new Episode();
                result.Add(episode);
            }
            episode.Add(f);
            if (f.Id > 0) byId[f.Id] = episode;
            if (key != null) byThread[key] = episode;
        }
        return result;
    }
}
