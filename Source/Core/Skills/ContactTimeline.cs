using System;
using Cultiway.Core.Pathfinding;

namespace Cultiway.Core.Skills;

/// <summary>每个世界独占的预测时段。只有外层完成全部结果后才向材料和画面发布确认时刻。</summary>
internal sealed class ContactTimeline
{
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
        owner = key;
        Confirmed = start = duration = 0;
        Count = 0;
    }
}
