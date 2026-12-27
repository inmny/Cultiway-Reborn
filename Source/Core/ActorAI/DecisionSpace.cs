using System;
using System.Collections.Generic;

namespace Cultiway.Core.ActorAI;

/// <summary>一个世界的到期队列。时间由所属世界推进，人物编号只在本实例内解释。</summary>
internal sealed class DecisionSpace
{
    /// <summary>每个人物最多一项待办，外部事件提前唤醒。</summary>
    private readonly SortedSet<(double Time, long Actor)> due = new();
    /// <summary>用于改期和离场撤销。</summary>
    private readonly Dictionary<long, double> appointments = new();
    /// <summary>未到期时无需反复沿红黑树查找首项。</summary>
    private double nextReview = double.PositiveInfinity;
    /// <summary>清场后旧的计算结果失效。</summary>
    internal int Generation { get; private set; }
    /// <summary>最后一项离场时允许回收空间队列。</summary>
    internal bool Empty => due.Count == 0;
    /// <summary>按本地时钟安排重查。保留较早的一次。</summary>
    internal void Schedule(long actor, double when)
    {
        if (appointments.TryGetValue(actor, out double old))
        {
            if (old <= when) return;
            due.Remove((old, actor));
        }
        appointments[actor] = when;
        due.Add((when, actor));
        nextReview = Math.Min(nextReview, when);
    }

    /// <summary>只查询本界已经登记的到期点，未登记的人物无需分配数据。</summary>
    internal bool Pending(long actor, double now) =>
        appointments.TryGetValue(actor, out double until) && now < until;

    /// <summary>首次进入时登记，已有安排保持原到期时间。</summary>
    internal void Enroll(long actor, double now)
    {
        if (!appointments.ContainsKey(actor)) Schedule(actor, now);
    }

    /// <summary>取出最早到期的人物，时间相同按稳定编号排序。</summary>
    internal bool Take(double now, out long actor)
    {
        actor = 0;
        if (now < nextReview) return false;
        if (due.Count == 0) { nextReview = double.PositiveInfinity; return false; }
        var first = due.Min;
        nextReview = first.Time;
        if (nextReview > now) return false;
        actor = first.Actor;
        Remove(actor);
        return true;
    }

    /// <summary>离开空间后立即撤销旧的唤醒。</summary>
    internal void Remove(long actor)
    {
        if (!appointments.TryGetValue(actor, out double when)) return;
        appointments.Remove(actor);
        due.Remove((when, actor));
    }

    /// <summary>换图时释放所有本地计划。</summary>
    internal void Clear()
    {
        Generation++;
        nextReview = double.PositiveInfinity;
        due.Clear();
        appointments.Clear();
    }
}
