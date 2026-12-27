using System;

namespace Cultiway.Core.ActorAI;

/// <summary>一班内相同的机会和离岗成本。输入是世界线程在本城清点的数值。</summary>
internal readonly struct WorkPeriod(double today, double provisionDays, int staff, int essential, bool urgent)
{
    /// <summary>班次仅取决于日历，不随评估次数改变。</summary>
    internal int Slot => unchecked((int)(long)Math.Floor(today / WorldCalendar.ShiftDays));

    /// <summary>替班人越少，长期离岗的代价越高。没有实际工作缺口时不扣分。</summary>
    private double Pressure => !urgent || essential <= 0 ? 0 :
        Math.Clamp(1 - provisionDays / 90, 0, 1) * Math.Min(1d, essential / (double)Math.Max(1, staff));

    /// <summary>普通岗位按活跃名额轮值，只有粮源确实紧缺时才要求替班。</summary>
    internal bool NeedsRelief(long person) => Pressure > 0 &&
        (Slot + person) % 8 < Math.Ceiling(2 * Pressure);

    /// <summary>按身份和本地时间取样，重复询价不能刷新本班意愿。</summary>
    internal bool Wants(long world, long person, float chance) =>
        new FortuneSample(world, 0, person, Slot, 0x574F524B, 0).Unit() < chance;

    /// <summary>最多抵扣一个月普通活动的收益。已签订的承诺不调用此项。</summary>
    internal int Cost(float days) => (int)Math.Round(24 * Pressure * Math.Clamp(days / 30, 0, 1));

    /// <summary>工作不足时允许短修，至少留出两个班次，期限更短按实际剩余量。</summary>
    internal float Limit(float days) => Math.Min(days, (float)Math.Max(2 * WorldCalendar.ShiftDays, days * (1 - Pressure)));
}
