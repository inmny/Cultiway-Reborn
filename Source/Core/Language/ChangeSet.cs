using System;
using System.Collections.Generic;

namespace Cultiway.Core.Language;

/// <summary>只报告增减方向。消耗和威力不能一概判作优劣。</summary>
internal enum ChangeKind { Added, Removed, Higher, Lower, Changed }

/// <summary>一项变化的旧值和新值。只在比较期间保留，不把整份旧稿写入存档。</summary>
internal readonly struct Difference(string aspect, ChangeKind kind, object before, object after)
{
    internal readonly string Aspect = aspect;
    internal readonly ChangeKind Kind = kind;
    internal readonly object Before = before, After = after;

    /// <summary>存档和现场对比共享措辞，未知项目不显示内部编号。</summary>
    internal string Describe(bool exact)
    {
        string label = Words.Term("Cultiway.Language.Aspect." + Aspect);
        if (label.Length == 0) return null;
        if (exact && Before is float a && After is float b)
            return string.Format(Words.Term("Cultiway.Language.Amount"), label, a, b);
        return string.Format(Words.Term("Cultiway.Language." + Kind), label);
    }
}

/// <summary>只比较双方均有记录的项目。缺项代表未知，显式空值才表示没有。</summary>
internal sealed class ChangeSet : Dictionary<string, object>
{
    internal IEnumerable<Difference> ComparedWith(ChangeSet prior)
    {
        foreach (var pair in this)
        {
            if (!prior.TryGetValue(pair.Key, out var old) || Equals(old, pair.Value)) continue;
            ChangeKind kind = pair.Value switch
            {
                null or false => ChangeKind.Removed,
                true => ChangeKind.Added,
                _ when old == null => ChangeKind.Added,
                float n when old is float previous => n > previous ? ChangeKind.Higher : ChangeKind.Lower,
                _ => ChangeKind.Changed
            };
            yield return new Difference(pair.Key, kind, old, pair.Value);
        }
    }
}
