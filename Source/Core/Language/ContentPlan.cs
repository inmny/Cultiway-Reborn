using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Core.Language;

/// <summary>已经发生、能够发生和仅具备性质的内容不能相互替代。</summary>
internal enum Meaning { Property, State, Ability, Event, Relation, Change, Intent, Condition, Obligation, Permission, Claim, Judgment }

/// <summary>篇幅与文体独立。详读保留全部依据，简述优先选结果、限制和差异。</summary>
internal enum WritingStyle { Plain, Manual, Brief }

/// <summary>一条依据与参与表达的对象。来源键由实际玩法提供，不用显示名连接事实。</summary>
internal readonly struct Evidence(Referent subject, Meaning kind, string source)
{
    internal readonly Referent Subject = subject;
    internal readonly Meaning Kind = kind;
    internal readonly string Source = source;
}

/// <summary>从本地化表取得句式，不在写作阶段查询世界。缺少对应文风时退回普通说法。</summary>
internal readonly struct Phrase
{
    private readonly string plain, concise, manual, continued;
    private readonly object[] arguments;

    private Phrase(string text, string key, object[] args)
    {
        plain = text;
        arguments = args;
        concise = key == null ? null : Words.Term(key + ".Brief");
        manual = key == null ? null : Words.Term(key + ".Manual");
        continued = key == null ? null : Words.Term(key + ".Continue");
    }

    /// <summary>保留外来原话和已冻结的旧稿，不将花括号等内容重新解释。</summary>
    internal static Phrase Literal(string text) => new(text, null, null);

    /// <summary>保存句式和参数，省称只允许使用词表明确提供的形式。</summary>
    internal static Phrase Term(string key, params object[] args) => new(Words.Term(key), key, args);

    internal string Write(WritingStyle style, bool same)
    {
        string form = style == WritingStyle.Brief && !string.IsNullOrEmpty(concise) ? concise :
            same && !string.IsNullOrEmpty(continued) ? continued :
            style == WritingStyle.Manual && !string.IsNullOrEmpty(manual) ? manual : plain;
        return string.IsNullOrEmpty(form) || arguments == null ? form : string.Format(form, arguments);
    }
}

/// <summary>选中的事实可随正文回查。检索词涵盖被简述省略的内容。</summary>
internal sealed class LanguageResult(string text, Evidence[] evidence, string[] terms)
{
    internal readonly string Text = text;
    internal readonly Evidence[] Evidence = evidence;
    internal readonly string[] Keywords = terms;
}

/// <summary>按重要性选完整分句，再按原顺序成文。条件与结果放在同一条，不能只留下结论。</summary>
internal sealed class ContentPlan
{
    private readonly List<(Evidence Proof, Phrase Phrase, int Weight, int Section)> entries = new();
    internal int Count => entries.Count;
    private readonly Words words = Words.Current;
    private readonly HashSet<string> terms = new(StringComparer.Ordinal);

    /// <summary>给同一段加入一条可追溯的事实，段号改变时重新明确主语。</summary>
    internal void Add(Evidence proof, Phrase phrase, int priority, int section = 0)
    {
        entries.Add((proof, phrase, priority, section));
        if (!string.IsNullOrWhiteSpace(proof.Subject.Name)) terms.Add(proof.Subject.Name);
    }

    /// <summary>用定稿身份补齐未署名的事实。引入的其他内容保留自己的署名和先后次序。</summary>
    internal void Bind(Referent subject)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            var row = entries[i];
            if (row.Proof.Subject.Key != null) continue;
            row.Proof = new Evidence(subject, row.Proof.Kind, row.Proof.Source);
            entries[i] = row;
        }
        if (!string.IsNullOrWhiteSpace(subject.Name)) terms.Add(subject.Name);
    }

    /// <summary>把已经独立解读的对象写进另一篇文章，不合并其独立身份。</summary>
    internal void Include(ContentPlan source, int section = 0)
    {
        foreach (var entry in source.entries) Add(entry.Proof, entry.Phrase, entry.Weight, entry.Section + section);
    }

    /// <summary>选取有依据的第一类材料，不拆开条件和结果。若某种资料不存在，按调用方给出的顺序后移。</summary>
    internal ContentPlan Focus(params Meaning[] order)
    {
        var result = new ContentPlan();
        foreach (var kind in order)
        {
            foreach (var row in entries)
                if (row.Proof.Kind == kind && !string.IsNullOrEmpty(row.Phrase.Write(WritingStyle.Plain, false)))
                    result.Add(row.Proof, row.Phrase, row.Weight, row.Section);
            if (result.Count > 0) return result;
        }
        return this;
    }

    /// <summary>先选材，后处理指代。短版放不下时只保留最高优先级事实的紧凑写法。</summary>
    internal LanguageResult Write(WritingStyle style, int budget = int.MaxValue)
    {
        var selected = new Dictionary<int, WritingStyle>();
        int remaining = budget;
        var unique = new HashSet<(string, string, string)>();
        foreach (int i in Enumerable.Range(0, entries.Count).OrderByDescending(i => entries[i].Weight))
        {
            var row = entries[i];
            var variant = style;
            string text = row.Phrase.Write(style, false);
            if (string.IsNullOrWhiteSpace(text)) continue;
            int room = remaining - (selected.Count == 0 ? 0 : 1);
            if (text.Length > room)
            {
                string shorter = row.Phrase.Write(WritingStyle.Brief, false);
                if (shorter.Length < text.Length) { text = shorter; variant = WritingStyle.Brief; }
                if (text.Length > room && selected.Count != 0) continue;
            }
            if (!unique.Add((row.Proof.Subject.Key, row.Proof.Source, text))) continue;
            selected.Add(i, variant);
            remaining = room - text.Length;
        }

        // 省称只看实际写入的前句，跨段、同名异物和未入选的前句都不能作依据。
        var result = new PassageBuilder<Evidence>();
        int section = -1;
        int free = Math.Max(0, remaining);
        foreach (var i in selected.Keys.OrderBy(i => i))
        {
            var row = entries[i];
            bool same = result.Count != 0 && row.Section == section && row.Proof.Subject.Same(result.Last.Subject);
            string text = row.Phrase.Write(selected[i], same);
            if (same)
            {
                string complete = row.Phrase.Write(selected[i], false);
                if (text.Length > complete.Length + free) text = complete;
                free += complete.Length - text.Length;
            }
            result.Append(text, section != row.Section ? "\n" : words.Chinese ? "" : " ", row.Proof);
            section = row.Section;
        }
        return new LanguageResult(result.Finish(out var used), used, terms.ToArray());
    }
}
