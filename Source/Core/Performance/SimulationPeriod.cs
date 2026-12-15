using System;

namespace Cultiway.Core.Performance;

/// <summary>用世界秒安排低频工作。保留跨步余量，积压的工作留给下一轮。</summary>
internal struct SimulationPeriod
{
    /// <summary>上次开始计时的地图代次。</summary>
    private int generation;
    /// <summary>首次有时间推进时立即执行一次，随后按间隔唤醒。</summary>
    private double remaining;

    /// <summary>原版倒计时过零才通知行为继续。抵扣最后一步多等的部分，避免反复丢掉同一段时间。</summary>
    internal static float RepeatDelay(Actor actor, float interval)
    {
        float overshoot = Math.Max(0, -actor.timer_action);
        return interval - Math.Min(interval, Math.Min(World.world.delta_time, overshoot));
    }

    internal bool ChangedWorld => generation != SimulationTime.Generation;

    /// <summary>取出本轮允许执行的次数，暂停或初始化时不消费。</summary>
    internal int Take(float delta, float interval, int limit = 4)
    {
        if (delta <= 0 || interval <= 0) return 0;
        if (ChangedWorld)
        {
            generation = SimulationTime.Generation;
            remaining = 0;
        }
        remaining -= delta;
        if (remaining > 0.000001) return 0;
        int count = Math.Min(limit, 1 + (int)Math.Floor((0.000001 - remaining) / interval));
        remaining += interval * count;
        return count;
    }
}
