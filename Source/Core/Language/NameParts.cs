using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Cultiway.Core.Language;

/// <summary>只组合提供者认可的词素。保留领域的词库、权重与种子，不读取世界随机数。</summary>
internal static class NameParts
{
    /// <summary>给定命名依据时，偏好词的顺序在每次读档和预览中一致。</summary>
    internal static int Seed(string key)
    {
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char c in key ?? "") hash = (hash ^ c) * 16777619u;
            return (int)(hash & 0x7fffffff);
        }
    }

    /// <summary>按名去重，只保留最高分。轮换靠前的近选，剩余候选供重名时顺延。</summary>
    internal static T[] Rank<T>(IEnumerable<T> source, Func<T, string> name, Func<T, float> score, string key)
    {
        var ranked = source.GroupBy(name, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(score).First())
            .OrderByDescending(score).ThenBy(name, StringComparer.Ordinal).ToArray();
        if (ranked.Length < 2) return ranked;
        int count = ranked.Take(5).TakeWhile(row => score(row) >= score(ranked[0]) - 8f).Count();
        int shift = Seed(key) % count;
        return ranked.Skip(shift).Take(count - shift).Concat(ranked.Take(shift)).Concat(ranked.Skip(count)).ToArray();
    }

    /// <summary>有固定偏好次序的词库保留原序。按调用方提供的随机数或稳定种子选词。</summary>
    internal static string Pick(IReadOnlyList<string> words, int seed, string fallback = "") =>
        words is { Count: > 0 } ? words[(int)(Math.Abs((long)seed) % words.Count)] : fallback;

    /// <summary>按文化规则拼接必需的名字片段。缺词时交回原来的备用命名。</summary>
    internal static string Join(params string[] parts) => parts.Any(p => p == null) ? null : string.Concat(parts);

    /// <summary>去掉词尾时保留非空词干。</summary>
    internal static string Stem(string value, params string[] endings)
    {
        if (string.IsNullOrEmpty(value)) return "";
        foreach (string ending in endings)
            if (value.Length > ending.Length && value.EndsWith(ending, StringComparison.Ordinal))
                return value.Substring(0, value.Length - ending.Length);
        return value;
    }

    /// <summary>只折叠该类名称允许去重的字。人名和地名允许叠字。</summary>
    internal static string Collapse(string value, string allowed = null)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var result = new StringBuilder(value.Length);
        foreach (char letter in value.Trim())
            if (result.Length == 0 || result[result.Length - 1] != letter || allowed != null && allowed.IndexOf(letter) < 0)
                result.Append(letter);
        return result.ToString();
    }

    /// <summary>截取词干时保留完整字符。</summary>
    internal static string Limit(string name, int max) => string.IsNullOrEmpty(name) || name.Length <= max ? name :
        name.Substring(0, max > 0 && char.IsHighSurrogate(name[max - 1]) ? max - 1 : max);
}
