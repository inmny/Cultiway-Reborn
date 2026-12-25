using System;

namespace Cultiway.Core;

/// <summary>单个空间的一段连续日历时间。只含数值，能在不同工作线程切分或复算。</summary>
internal readonly struct CalendarInterval(double start, double end)
{
    /// <summary>左开右闭。倒退与暂停均不产生到期量，切分边界只算一次。</summary>
    /// <param name="period">相邻两次到期之间的日数。</param>
    public int Due(double period)
    {
        if (!(period > 0)) throw new ArgumentOutOfRangeException(nameof(period));
        if (!(end > start)) return 0;
        return checked((int)(Math.Floor(end / period) - Math.Floor(start / period)));
    }

    /// <summary>经过的实际日历天数。</summary>
    /// <summary>仅取有效在岗区间与剩余工量的交集。暂停和倒时没有收益。</summary>
    internal double Worked(double remaining) => Math.Min(Days, Math.Max(0, remaining));

    internal double Days => Math.Max(0, end - start);
}
