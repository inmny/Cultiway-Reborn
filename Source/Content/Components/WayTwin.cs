using System;

namespace Cultiway.Content.Components;

/// <summary>妖丹与仙丹都在本人身上时才可能结成。小婴依附原妖丹，没有第二个户籍或背包。</summary>
public sealed class TwinSoul
{
    /// <summary>妖丹纹路与原仙丹印记。换体后不能借别人的丹重开。</summary>
    public string Pattern, Seed;

    /// <summary>自本婴分出的强度，归一时只能收回尚存的一份。</summary>
    public float Share;

    /// <summary>已供养次数、真正出手次数和曾经失谐次数。</summary>
    public int Feed, Replies, Broken;

    /// <summary>养成后一度分离，归一后不再反复分割。</summary>
    public bool United;

    /// <summary>上次安定神念后须等到的本界日期。</summary>
    public double Next;

    /// <summary>最近实际发出的一招。</summary>
    public string Spell;

    /// <summary>旧伤和所分心神必须能还原。</summary>
    internal bool Valid() => !string.IsNullOrEmpty(Pattern) && !string.IsNullOrEmpty(Seed) &&
                             float.IsFinite(Share) && Share >= 0 && (!United || Share == 0) && double.IsFinite(Next) &&
                             Feed is >= 0 and <= 100000 && Replies is >= 0 and <= 100000 &&
                             Broken is >= 0 and <= 100000;
}