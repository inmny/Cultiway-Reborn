using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Cultiway.Utils.Extension;

namespace Cultiway.Core.Language;

/// <summary>称谓以对象身份和当时的名字为准。同名异物、同物改名都重新点名。</summary>
internal readonly struct Referent(string key, string name)
{
    internal readonly string Key = key, Name = name;
    internal bool Same(Referent other) => !string.IsNullOrEmpty(Key) && other.Key == Key && other.Name == Name;
    internal string Called(string fallback) => string.IsNullOrWhiteSpace(Name) ? fallback : Name;
}

/// <summary>中文量词与纪年规则。无世界引用，史册可在后台沿用。</summary>
internal static class Han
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
    internal static string Amount(int count) => count == 2 ? "两" : Number(count);

    internal static string Year(int n) => n == 1 ? "元年" : Number(n) + "年";

    /// <summary>只用明确时间差表达相对年份。</summary>
    internal static string Relative(int gap, bool concise) => gap switch
    {
        0 => concise ? "是年" : "同年",
        1 => concise ? "翌年" : "次年",
        _ => Amount(gap) + "年后"
    };
}

/// <summary>在调用线程选取语言。数量与序数分别读，避免把「第二篇」写成「第两篇」。</summary>
internal readonly struct Words(bool chinese)
{
    internal readonly bool Chinese = chinese;
    internal static Words Current => new(LocalizedTextManager.instance.language == "cz");
    internal string Count(int n) => Chinese ? Han.Amount(n) : n.ToString();
    internal string Ordinal(int n) => Chinese ? Han.Number(n) : n.ToString();
    internal string Names(IEnumerable<string> names) => Join(Chinese ? "、" : ", ", names);
    /// <summary>同类名词用顿号，两个并列项可用连词。完整分句另用逗号或分句标点。</summary>
    internal string Series(string[] items, bool clauses = false)
    {
        if (items.Length < 2) return items.FirstOrDefault() ?? "";
        if (clauses) return Join(Chinese ? "，" : ". ", items);
        return items.Length == 2 ? string.Join(Chinese ? "与" : " and ", items) : Names(items);
    }

    internal string Sentences(IEnumerable<string> lines) => Join(Chinese ? "" : " ", lines);
    internal static string Join(string separator, IEnumerable<string> lines) =>
        string.Join(separator, lines.Where(s => !string.IsNullOrWhiteSpace(s)));

    /// <summary>只在取词时访问游戏词库。人名、原稿和手写批注作为参数传入，不能当格式串。</summary>
    internal static string Term(string key, string fallback = "") => LMTools.GetOrFallback(key, fallback);

    /// <summary>同一含义的可互换表达。分隔符只在词表中解析。</summary>
    internal static string[] Forms(string key) => Term(key).Split('|');
}
