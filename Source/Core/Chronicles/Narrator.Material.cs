using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Core.Chronicles;

public sealed partial class Narrator
{
    /// <summary>本卷中的叙述身份。人物参与别人的经历时，选择实际拥有这个身份的人。</summary>
    internal enum Voice { Direct, Parent, Victim, Opponent, Previous, Recipient, Teacher, Observer }

    /// <summary>只保存语义，时间、动词和称谓等到全篇规划完成后再决定。</summary>
    internal readonly struct Material
    {
        /// <summary>真实的动作、时钟和所有参与者。</summary>
        internal readonly Fact Source;
        /// <summary>本句要讲的对象。</summary>
        internal readonly Witness Topic;
        /// <summary>主语与动作之间的关系。</summary>
        internal readonly Voice Role;
        /// <summary>地点保留稳定键，避免同名城市被当作同地。</summary>
        internal readonly Witness Place;
        /// <summary>只在叙述主体、名字和视角一致时合叙。</summary>
        internal bool SameSubject(in Material other) => new Language.Referent(Topic.Key, Topic.Name).Same(new(other.Topic.Key, other.Topic.Name));

        /// <summary>从参与者中寻找本卷的视角。旁观者卷仍由当事人作主语。</summary>
        internal Material(Fact source, string view)
        {
            Source = source;
            Topic = source.Lead;
            Place = source.Role("place");
            Role = source.Lead.Key == view ? Voice.Direct : Voice.Observer;
            if (Role == Voice.Direct) return;
            for (int i = 1; i < source.Parties.Count; i++)
            {
                var part = source.Parties[i];
                if (part.Key != view) continue;
                Role = part.Role switch
                {
                    "parent" when source.Kind == "Born" => Voice.Parent,
                    "victim" when source.Kind is "Kill" or "Cut" => Voice.Victim,
                    "opponent" when source.Kind == "Wound" => Voice.Opponent,
                    "previous" when source.Kind == "Loot" => Voice.Previous,
                    "recipient" => Voice.Recipient,
                    "teacher" when source.Kind is "Study" or "JoinMaster" or "Graduate" => Voice.Teacher,
                    _ => Voice.Observer
                };
                if (Role != Voice.Observer) Topic = part;
                return;
            }
        }
    }
    /// <summary>简述挑选转折和收束。重复劳动只占一席，保留史料次序。</summary>
    internal static Fact[] Highlights(Fact[] source, string view)
    {
        if (source.Length <= 2) return source;
        var winners = new Dictionary<string, (int Score, int Index)>(StringComparer.Ordinal);
        for (int i = 0; i < source.Length; i++)
        {
            var f = source[i];
            var point = new Material(f, view);
            int score = HistoryOutline.Episode.Weight(f) + (f.Cause > 0 ? 2 : 0);
            if (point.Role == Voice.Victim || f.Kind == "Death" && point.Role == Voice.Direct) score += 12;
            if (point.Role is Voice.Parent or Voice.Teacher or Voice.Recipient) score += 2;
            if (f.Kind == "Kill" && !string.IsNullOrEmpty(f.Role("victim").Name)) score += 2;
            if (f.Kind == "Loot" && !string.IsNullOrEmpty(f.Role("previous").Name)) score += 2;
            if (i == source.Length - 1) score++;
            string key = (f.Kind is "Enter" or "Exit" ? "Journey" : f.Kind) + "/" + point.Role;
            if (!winners.TryGetValue(key, out var winner) || score >= winner.Score) winners[key] = (score, i);
        }
        return winners.Values.OrderByDescending(x => x.Score).ThenBy(x => x.Index).Take(3)
            .OrderBy(x => x.Index).Select(x => source[x.Index]).ToArray();
    }

    /// <summary>一个主句的材料。以时间区间、视角和变化结构决定如何压缩，保留完整证据。</summary>
    internal readonly struct Statement(List<Fact> rows, int begin, int end, string view, Shape shape)
    {
        internal readonly List<Fact> Rows = rows;
        internal readonly int Begin = begin;
        internal readonly int End = end;
        internal readonly Material First = new(rows[begin], view);
        internal readonly Shape Form = shape;
        internal Fact Last => Rows[End - 1];
        internal int Count => End - Begin;
        internal int Span => Last.At.Year - First.Source.At.Year;
        internal IEnumerable<Fact> Included => Rows.Skip(Begin).Take(Count);
    }

    /// <summary>按证据形态选择句法，具体名称与结果仍由回执提供。</summary>
    internal enum Shape { Single, Repetition, Collection, Journey, Conflict, Growth, Loss }

    /// <summary>同地点、同动作、同一主体才可合叙。跨空间行程和成长段由主线规划器先配对。</summary>
    internal static Statement Prepare(List<Fact> rows, int start, string view)
    {
        var first = new Material(rows[start], view);
        var f = first.Source;
        var last = rows[rows.Count - 1];
        if (start == 0 && rows.Count > 1 && first.Role is Voice.Direct or Voice.Opponent)
        {
            if (f.Kind == "Enter" && last.Kind == "Exit" && HistoryOutline.VisitEnd(rows, 0, view) == rows.Count)
                return new Statement(rows, start, rows.Count, view, Shape.Journey);
            if (f.Kind == "Advance" && last.Kind == "Advance" && f.Subject == last.Subject && f.Value < last.Value &&
                rows.All(x => x.Lead.Key == view && x.Lead.Name == f.Lead.Name && x.Kind is "Advance" or "Gather" or "Kill" or "Collect" or "Train"))
                return new Statement(rows, start, rows.Count, view, Shape.Growth);
            if (rows.Any(x => x.Kind == "Kill") && rows.All(x => x.At.Space == f.At.Space &&
                HistoryOutline.Combatant(x, view).Name == first.Topic.Name))
                return new Statement(rows, start, rows.Count, view, Shape.Conflict);
        }
        int end = start + 1;
        bool goods = f.Kind is "Cut" or "Gather" or "Loot" && first.Role is Voice.Direct or Voice.Previous;
        bool repeat = first.Role == Voice.Parent || first.Role == Voice.Direct &&
            f.Kind is "Wound" or "Failed" or "Work" or "Train" or "Cleanse" or "Fight";
        while ((repeat || goods) && end < rows.Count && rows[end].Kind == f.Kind)
        {
            var next = new Material(rows[end], view);
            if (first.Role != next.Role || !first.SameSubject(next) || f.At.Space != next.Source.At.Space) break;
            if (goods && (f.Lead.Key != next.Source.Lead.Key || f.Lead.Name != next.Source.Lead.Name ||
                f.Role("previous").Key != next.Source.Role("previous").Key || first.Place.Key != next.Place.Key)) break;
            if (repeat && first.Role != Voice.Parent && (!Same(f, rows[end]) || f.Reason != rows[end].Reason ||
                f.Role("opponent").Key != rows[end].Role("opponent").Key &&
                (!string.IsNullOrEmpty(f.Role("opponent").Name) || !string.IsNullOrEmpty(rows[end].Role("opponent").Name)))) break;
            end++;
        }
        if (first.Role == Voice.Previous && end < rows.Count && rows[end].Kind == "Kill" &&
            rows[end].Role("victim").Key == view && rows[end].Lead.Key == f.Lead.Key && rows[end].Lead.Name == f.Lead.Name &&
            rows[end].At.Space == f.At.Space && rows[end].At.Year == f.At.Year && rows[end - 1].At.Year == f.At.Year)
            return new Statement(rows, start, end + 1, view, Shape.Loss);
        var shape = end == start + 1 ? Shape.Single : goods ? Shape.Collection : Shape.Repetition;
        return new Statement(rows, start, end, view, shape);
    }
}
