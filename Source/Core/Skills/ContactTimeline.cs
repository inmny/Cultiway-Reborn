using System;
using System.Collections.Generic;
using Cultiway.Core.Pathfinding;

namespace Cultiway.Core.Skills;

/// <summary>每个世界独占的预测时段。只有外层完成全部结果后才向材料和画面发布确认时刻。</summary>
internal sealed class ContactTimeline
{
    /// <summary>同一触时先确认遮挡，再确认实体作用，最后结束运动段。</summary>
    internal enum Order : byte { Surface, Contact, Finish }

    /// <summary>触时先换算成世界秒，编号只在触时相同时参加裁决。</summary>
    private readonly struct Entry(double at, Order order, long action, int member, long sequence, Action confirm)
        : IComparable<Entry>
    {
        internal readonly double At = at;
        internal readonly Action Confirm = confirm;
        private readonly Order priority = order;
        private readonly long source = action;
        private readonly int part = member;
        private readonly long serial = sequence;

        public int CompareTo(Entry other)
        {
            int result = At.CompareTo(other.At);
            if (result == 0) result = priority.CompareTo(other.priority);
            if (result == 0) result = source.CompareTo(other.source);
            if (result == 0) result = part.CompareTo(other.part);
            return result == 0 ? serial.CompareTo(other.serial) : result;
        }
    }

    /// <summary>当前场独占。重复预测只换候选，确认中允许按余段追加后续触点。</summary>
    private readonly SortedSet<Entry> events = new();
    private long sequence;
    internal double ContactTime { get; private set; }
    internal double NextTime => events.Count == 0 ? double.PositiveInfinity : events.Min.At;
    internal bool Resolving { get; private set; }

    /// <summary>只由场地提交线程写入。因果上晚出的动作不能回到产生它的触点以前。</summary>
    internal void Schedule(double at, Order order, long action, int member, Action confirm)
    {
        if (Resolving) at = Math.Max(ContactTime, at);
        events.Add(new Entry(at, order, action, member, ++sequence, confirm));
    }

    /// <summary>确认至给定时刻，按时间顺序处理重新求交和由已确认结果产生的作用。</summary>
    internal void ResolveThrough(double until)
    {
        Resolving = true;
        try
        {
            while (events.Count > 0)
            {
                var next = events.Min;
                if (next.At > until) break;
                events.Remove(next);
                ContactTime = next.At;
                next.Confirm();
            }
        }
        finally { Resolving = false; }
    }

    /// <summary>退出当前场或中断本次预测时，不让闭包保留失效的对象。</summary>
    internal void Discard()
    {
        events.Clear();
        sequence = 0;
    }

    private PathWorldKey owner;
    private double start, duration;
    private float[] limits = Array.Empty<float>();
    internal double Confirmed { get; private set; }
    internal int Count { get; private set; }

    /// <summary>一组只写自己的下一个可能作用时点。跨区作用只能缩短安全时段。</summary>
    internal void Begin(PathWorldKey key, double at, double seconds, int count)
    {
        if (owner != key) Reset(key);
        start = at;
        duration = seconds;
        Count = count;
        if (limits.Length < count) Array.Resize(ref limits, Math.Max(count, limits.Length * 2));
        for (int i = 0; i < count; i++) limits[i] = 1f;
    }

    internal void Limit(int group, float fraction) => limits[group] = Math.Min(limits[group], fraction);
    internal float Fraction(int group) => limits[group];
    internal double Until(int group) => start + duration * limits[group];
    internal void Publish(PathWorldKey key, double now)
    {
        if (owner != key) Reset(key);
        Confirmed = now;
    }
    internal void Reset(PathWorldKey key)
    {
        Discard();
        owner = key;
        Confirmed = start = duration = 0;
        Count = 0;
    }
}
