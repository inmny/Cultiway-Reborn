using System;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;

namespace Cultiway.Content;

/// <summary>分修时错开同一处经脉，强运时抢功。自主者看余寿和旧伤决定是否暂守一门。</summary>
public enum WayPace : byte
{
    /// <summary>随处境选择。</summary>
    Natural,

    /// <summary>主动错开，慢些但能调养。</summary>
    Alternate,

    /// <summary>只以主路精进，顺便还清积伤。</summary>
    Rest,

    /// <summary>争取眼前火候，容许经脉受损。</summary>
    Force
}

/// <summary>两路争用的部位和本人能否承受。仅含数值，批量比较可在线程池计算。</summary>
internal readonly struct WayLoad
{
    /// <summary>五处各自检查，空闲的识海不能替受损的经脉承压。</summary>
    [Flags]
    internal enum Seat : byte
    {
        Veins = 1,
        Core = 2,
        Mind = 4,
        Flesh = 8,
        Soul = 16
    }

    /// <summary>最重的负担和碰撞位置。</summary>
    internal readonly int Peak;

    /// <summary>实际超过容量的部位。</summary>
    internal readonly Seat Full;

    /// <summary>本人此时每一处能承受的份量。</summary>
    internal readonly int Limit;

    /// <summary>五路承压分别装入一个字节，最多四体系加一份功法负荷，不跨位进位。</summary>
    internal static ulong Demand(Seat seats, int amount)
    {
        ulong sum = 0;
        for (int i = 0; i < 5; i++)
            if (((int)seats & 1 << i) != 0)
                sum |= (ulong)amount << (8 * i);
        return sum;
    }

    /// <summary>同样的修为，负伤、带病和经脉有旧裂时余地更小。</summary>
    internal WayLoad(ulong sum, int limit)
    {
        Limit = limit;
        Peak = 0;
        Full = 0;
        for (int i = 0; i < 5; i++)
        {
            int weight = (int)(sum >> (8 * i) & 255);
            Peak = Math.Max(Peak, weight);
            if (weight > limit) Full |= (Seat)(1 << i);
        }
    }

    /// <summary>只读计算日程倾向，主修优先，另一条路久未练习时也有机会入选。</summary>
    internal static int Bias(WayPace pace, bool main, bool last, float stress, bool late)
    {
        if (pace == WayPace.Rest || pace == WayPace.Natural && (stress >= 62 || late))
            return main ? 26 : -100;
        int lead = main ? 10 : 0;
        if (pace == WayPace.Alternate) return lead + (last ? -14 : 12);
        if (pace == WayPace.Force) return lead + (last ? -16 : 18);
        return lead + (last ? -4 : 6);
    }

    /// <summary>超出一处就要承受最重那处的压力。分时不用同时开足两路。</summary>
    internal float Friction(WayPace pace, bool changed)
    {
        int excess = Math.Max(0, Peak - Limit);
        if (pace == WayPace.Rest) return -9;
        if (pace == WayPace.Alternate) return -4;
        if (pace == WayPace.Force) return changed ? 6 + 2 * excess : 2 + excess;
        return changed ? excess * 1.4f : -3;
    }
}