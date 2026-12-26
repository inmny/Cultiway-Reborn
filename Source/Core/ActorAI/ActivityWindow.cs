using System;

namespace Cultiway.Core.ActorAI;

/// <summary>某一活动的尚欠工日。按日历推算，不存人物和地块，可随工作快照并行求值。</summary>
internal readonly struct ActivityWindow
{
    /// <summary>已积累的需要，负数表示提前完成。</summary>
    internal readonly float Balance;
    /// <summary>普通时机可以介入的日期。</summary>
    internal readonly double Opens;
    /// <summary>届时应优先于普通事务，仍不抢占承诺。</summary>
    internal readonly double Due;

    /// <summary>从上次确认的账面延伸到当前日期。紧急事件不能制造虚假的在岗时间。</summary>
    internal ActivityWindow(double now, double previous, float balance, float perDay, float minimum, float maximum)
    {
        double elapsed = Math.Max(0, now - previous);
        Balance = (float)Math.Clamp(balance + elapsed * perDay, -maximum, maximum);
        Opens = perDay > 0 ? now + Math.Max(0, minimum - Balance) / perDay : double.PositiveInfinity;
        Due = perDay > 0 ? now + Math.Max(0, minimum * 2 - Balance) / perDay : double.PositiveInfinity;
    }

    /// <summary>只按收到的实际工日清偿。提前量封顶，避免冻结下一年的需要。</summary>
    internal float After(float days, float advance) => Math.Max(-advance, Balance - Math.Max(0, days));
}
