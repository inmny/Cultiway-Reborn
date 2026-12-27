using System;
using UnityEngine;

namespace Cultiway.Core.Pathfinding;

/// <summary>一次行程携带的风险快照。来源的作用距离和接近速度只参与选路，不构成实际伤害。</summary>
internal sealed class PathExposure
{
    /// <summary>观测点的位置、强度、有效距离与接近速度，均按世界格和模拟秒。</summary>
    internal readonly struct Source(Vector2 position, float strength, float reach, float speed)
    {
        internal readonly Vector2 Position = position;
        internal readonly float Strength = strength, Reach = reach, Speed = speed;
    }

    private readonly Source[] points;
    internal PathExposure(Source[] sources) => points = sources;

    /// <summary>接触预测只外推短距离，超出预警范围不假设敌方会一直追到终点。</summary>
    internal float At(float x, float y, float seconds)
    {
        float total = 0;
        foreach (var point in points)
        {
            float dx = x - point.Position.x, dy = y - point.Position.y;
            float d2 = dx * dx + dy * dy;
            float range = point.Reach + Math.Min(4, point.Speed * seconds);
            if (d2 >= range * range) continue;
            total += point.Strength * (1 - d2 / (range * range));
        }
        return total;
    }

    /// <summary>选目的地时先看沿途而非只看终点。正式搜索会逐格按相同的风险计价。</summary>
    internal float Approach(Vector2Int from, Vector2Int to, double seconds)
    {
        int steps = Math.Clamp(Math.Max(Math.Abs(to.x - from.x), Math.Abs(to.y - from.y)), 1, 12);
        float sum = 0;
        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            sum += At(from.x + (to.x - from.x) * t, from.y + (to.y - from.y) * t, (float)seconds * t);
        }
        return sum / steps;
    }
}
