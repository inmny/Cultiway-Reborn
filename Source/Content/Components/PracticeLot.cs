using System;
using Cultiway.Content.Libraries;

namespace Cultiway.Content.Components;

/// <summary>同源同批的未完成养成。只保存资料，不把原身、运行对象或能力整份复制。</summary>
public struct PracticeLot
{
    /// <summary>唯一交付遗留的原主及立项书版。</summary>
    public long Source;
    /// <summary>已付篇章版本。</summary>
    public string Edition;
    /// <summary>消化或养成。</summary>
    public PracticeUse Use;
    /// <summary>剩余数目及待炼的根性序号。</summary>
    public byte Count, Element;
    /// <summary>每份所含的实收强度。</summary>
    public float Strength;
    /// <summary>下一份成熟前的本地日数。</summary>
    public double Days;

    /// <summary>回写前复核原料和所有权。</summary>
    internal readonly bool Matches(in PracticeLot other) => Source == other.Source && Edition == other.Edition &&
        Use == other.Use && Count == other.Count && Element == other.Element && Strength == other.Strength && Days == other.Days;

    /// <summary>旧档无工序，已有工序只接纳有界且来源明确的投入。</summary>
    internal readonly bool Valid() => Count == 0 ? Matches(default) :
        Count <= 8 && Source > 0 && !string.IsNullOrEmpty(Edition) && Strength > 0 && float.IsFinite(Strength) &&
        Days is >= 0 and <= 30 && (Use == PracticeUse.Incubate || Use == PracticeUse.Digest && Count == 1 && Element < 8);
}
