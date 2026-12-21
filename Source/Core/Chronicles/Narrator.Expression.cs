using System.Collections.Generic;
using System.Text;

namespace Cultiway.Core.Chronicles;

public sealed partial class Narrator
{
    /// <summary>四位以内分节读数，较大年份沿用数字，避免误读或溢出。</summary>
    internal static string Number(int n)
    {
        const string digits = "零一二三四五六七八九";
        const string units = "十百千";
        if (n < 0 || n >= 10000) return n.ToString();
        if (n < 10) return digits[n].ToString();
        var text = new StringBuilder(8);
        bool zero = false;
        for (int power = 3, div = 1000; power >= 0; power--, div /= 10)
        {
            int digit = n / div % 10;
            if (digit == 0) { zero = text.Length > 0; continue; }
            if (zero) text.Append('零');
            if (digit != 1 || power != 1 || text.Length > 0) text.Append(digits[digit]);
            if (power > 0) text.Append(units[power - 1]);
            zero = false;
        }
        return text.ToString();
    }

    /// <summary>年份和数量分开处理，两个、两次与二年用法不同。</summary>
    private static string Amount(int count) => count == 2 ? "两" : Number(count);

    private static string Year(int n) => n == 1 ? "元年" : Number(n) + "年";

    /// <summary>同一个中心动作可以采用的语序。</summary>
    private enum Order { Subject, Date, Place, Relative, Continue, Object }

    /// <summary>只在同一篇文章里保留上文。不同读者和工作线程互不共享指代。</summary>
    private sealed class Discourse(string view, Prose style)
    {
        internal readonly string View = view;
        internal readonly Prose Style = style;
        internal bool Concise => Style != Prose.Life;
        internal Dictionary<string, Witness> Studied;
        internal Statement Previous;
        internal Order LastOrder, PriorOrder;
        internal int Sentences;
        internal int PreviousWord;
        internal int SinceName;
        internal bool NamedPlace;
        internal bool ChangedFocus;
        internal bool RelativeTime;
        internal bool HasPrior => Sentences > 0;
        internal bool SameTopic(in Material next) => HasPrior && next.SameSubject(Previous.First) &&
            next.Role != Voice.Observer && Previous.First.Role != Voice.Observer;

        /// <summary>所有回顾和措辞只在句子确实放进段落后推进。</summary>
        internal void Accept(Statement sentence, Order order, bool named, string line)
        {
            var f = sentence.First.Source;
            if (f.Kind == "Study" && f.Lead.Key == View && f.Role("work").Key is { } key &&
                !string.IsNullOrEmpty(f.Role("teacher").Name)) (Studied ??= new Dictionary<string, Witness>())[key] = f.Role("teacher");
            NamedPlace = sentence.First.Role == Voice.Direct && sentence.Form is Shape.Single or Shape.Collection or Shape.Repetition &&
                !string.IsNullOrEmpty(sentence.First.Place.Name) && (line.Contains(sentence.First.Place.Name) ||
                    NamedPlace && Previous.First.Place.Key == sentence.First.Place.Key && Previous.Last.At.Space == f.At.Space &&
                    (line.Contains("当地") || order == Order.Continue));
            ChangedFocus = order == Order.Object || sentence.First.Role is not (Voice.Direct or Voice.Parent) ||
                f.Kind is "Give" or "Study" or "JoinMaster" or "Loot" or "War" or "Peace" ||
                f.Role("victim").Name is { Length: > 0 } || f.Role("opponent").Name is { Length: > 0 };
            RelativeTime = order is Order.Relative or Order.Continue || line.StartsWith("此后", System.StringComparison.Ordinal);
            Previous = sentence;
            PriorOrder = LastOrder;
            LastOrder = order;
            Sentences++;
            SinceName = named ? 0 : SinceName + 1;
        }
    }

    /// <summary>语序选择与动词无关。先排除主语不明和时间无法还原的表达，再看近期重复。</summary>
    private static Order Choose(Statement sentence, Discourse context, bool joined, bool place, bool frontable)
    {
        var f = sentence.First.Source;
        int seed = unchecked((int)(f.Id ^ f.Lead.Key.Length * 31L ^ f.At.Year * 17L)) & int.MaxValue;
        var best = Order.Subject;
        int score = int.MinValue;
        void Offer(Order candidate, int value)
        {
            int weight = value + ((seed >> (int)candidate) & 3);
            if (context.HasPrior && context.LastOrder == candidate) weight -= 5;
            if (context.Sentences > 1 && context.PriorOrder == candidate) weight -= 2;
            if (weight > score) { score = weight; best = candidate; }
        }
        bool same = context.SameTopic(sentence.First) && !context.ChangedFocus;
        int delta = context.SameTopic(sentence.First) ? f.At.Year - context.Previous.Last.At.Year : -1;
        if (joined && same && delta == 0 && sentence.Span == 0 && sentence.First.Role is Voice.Direct or Voice.Parent &&
            f.Kind is not ("Course" or "Damage")) return Order.Continue;
        Offer(Order.Date, context.Concise ? 8 : 4);
        if (sentence.First.Role is Voice.Direct or Voice.Parent && f.Kind is not ("Born" or "Damage" or "Course"))
            Offer(Order.Subject, context.Concise ? 3 : 6);
        if (place && !joined && sentence.Span == 0 && !context.Concise && f.Kind is not ("Course" or "Damage")) Offer(Order.Place, 5);
        if (frontable && !context.Concise && !joined) Offer(Order.Object, 5);
        if ((same || delta == 0) && sentence.Span == 0 && delta >= 0 && delta <= 25 && !context.RelativeTime && context.Style != Prose.Brief)
            Offer(Order.Relative, delta <= 1 ? 16 : 10);
        return best;
    }

    /// <summary>只有同一空间、明确出现过的同一地点才可简称。</summary>
    private static string Place(in Material entry, Discourse context, bool joined)
    {
        if (string.IsNullOrWhiteSpace(entry.Place.Name)) return "";
        if (joined && context.NamedPlace && context.Previous.Last.At.Space == entry.Source.At.Space &&
            context.Previous.First.Place.Key == entry.Place.Key && context.Previous.First.Place.Name == entry.Place.Name)
            return entry.Source.At.Year == context.Previous.Last.At.Year ? "" : "当地";
        return entry.Place.Name;
    }

    /// <summary>按词义选择连接方式。时间先后只能说明顺序，不能据此写成因果。</summary>
    private static string Compose(Statement sentence, Discourse context, Order order, string subject,
        string predicate, string place)
    {
        var f = sentence.First.Source;
        int year = f.At.Year;
        string when = Year(year);
        if (sentence.Span > 0) when += "至" + Year(sentence.Last.At.Year) + "间";
        string location = place.Length > 0 ? "在" + place : "";
        string full = subject + location + predicate;
        switch (order)
        {
            case Order.Object:
                return ObjectOf(f) + "是" + subject + "于" + when + location + predicate + "的";
            case Order.Place:
                return location + "，" + subject + (subject.Length > 0 ? "于" : "") + when + predicate;
            case Order.Continue:
                if (subject.Length > 0) return "。同年，" + full;
                if (f.Kind == "Death") return (context.Concise ? "，是年" : "，同年") + full;
                if (f.Kind == "Process" || f.Cause > 0 && context.Previous.Last.Id == f.Cause) return "，" + full;
                return (context.Concise ? "，又" : "，随后") + full;
            case Order.Relative:
                int gap = year - context.Previous.Last.At.Year;
                string relative = gap switch
                {
                    0 => context.Concise ? "是年" : "同年",
                    1 => context.Concise ? "翌年" : "次年",
                    _ => Amount(gap) + "年后"
                };
                return relative + "，" + full;
            case Order.Subject:
                if (subject.Length == 0) return when + "，" + location + predicate;
                if (sentence.Span > 0) return subject + "从" + Year(year) + "到" + Year(sentence.Last.At.Year) + "，" + location + predicate;
                return subject + "于" + when + location + predicate;
            default:
                return when + "，" + full;
        }
    }
}
