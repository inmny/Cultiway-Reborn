using System.Collections.Generic;
using Cultiway.Core.Performance;
using UnityEngine;

namespace Cultiway.Core.Pathfinding;

/// <summary>在两个已确认脚点之间只保存真实到达的中间节点。不可把传送当成行走。</summary>
internal sealed class MovementTurns
{
    /// <summary>当前主世界的一轮路径，下一轮由战斗采集者清空。</summary>
    internal static readonly MovementTurns Main = new();
    private readonly Dictionary<long, Trail> routes = new();
    private readonly Stack<Trail> free = new();
    private PathWorldKey world;
    private double since;
    private bool enabled;

    /// <summary>只有需要连续运动的世界开启记录。</summary>
    internal void Begin(PathWorldKey key, double at)
    {
        Clear();
        world = key;
        enabled = true;
        since = at;
    }

    /// <summary>释放上个时间段对人物身份的引用。</summary>
    internal void Clear()
    {
        enabled = false;
        foreach (var path in routes.Values)
        {
            path.Reset();
            free.Push(path);
        }
        routes.Clear();
    }

    /// <summary>路径出发点与时间必须属于当前采集区间。</summary>
    internal void Corner(Actor actor, Vector2 origin, float elapsed, float fraction)
    {
        if (!enabled || world != SimulationTime.WorldKey || fraction <= 0 || fraction >= 1) return;
        double time = World.world.getCurWorldTime() - elapsed * (1d - fraction);
        if (time <= since) return;
        if (!routes.TryGetValue(actor.id, out Trail trail))
        {
            trail = free.Count == 0 ? new Trail() : free.Pop();
            trail.Start(actor, origin);
            routes.Add(actor.id, trail);
        }
        trail.Add(time, actor.current_position);
    }

    /// <summary>瞬移、位置重置和换身后不再连接两端。</summary>
    internal void Forget(long id)
    {
        if (!routes.TryGetValue(id, out var path)) return;
        routes.Remove(id);
        path.Reset();
        free.Push(path);
    }

    /// <summary>取得确实属于本轮连贯运动的拐点。</summary>
    internal Trail Read(Actor actor, Vector2 start, double end) => routes.Count > 0 &&
        routes.TryGetValue(actor.id, out var path) && path.Matches(actor, start, end) ? path : null;

    /// <summary>有序路点和该路段覆盖的地图范围。</summary>
    internal sealed class Trail
    {
        private readonly List<(double time, Vector2 point)> points = new();
        private SimulationActor identity;
        private Vector2 start;
        private Vector2 minimum, maximum;
        internal void Reset() { points.Clear(); identity = default; }
        internal void Start(Actor actor, Vector2 origin)
        {
            identity = new SimulationActor(actor);
            start = minimum = maximum = origin;
        }
        internal void Add(double time, Vector2 point)
        {
            if (points.Count != 0 && time <= points[points.Count - 1].time) return;
            minimum = Vector2.Min(minimum, point);
            maximum = Vector2.Max(maximum, point);
            points.Add((time, point));
        }
        internal bool Matches(Actor actor, Vector2 from, double end) => identity.Matches(actor) &&
            start.Equals(from) && points.Count != 0 && points[points.Count - 1].time < end;
        internal void Include(ref Bounds bounds, Vector3 padding)
        {
            bounds.Encapsulate(new Vector3(minimum.x - padding.x, minimum.y - padding.y, bounds.min.z));
            bounds.Encapsulate(new Vector3(maximum.x + padding.x, maximum.y + padding.y, bounds.max.z));
        }
        internal double Next(double time, double end)
        {
            foreach (var point in points)
                if (point.time > time) return System.Math.Min(point.time, end);
            return end;
        }
        internal Vector2 At(double from, double to, Vector2 end, double at)
        {
            Vector2 previous = start;
            foreach (var point in points)
            {
                if (at <= point.time) return Vector2.Lerp(previous, point.point, (float)((at - from) / (point.time - from)));
                previous = point.point;
                from = point.time;
            }
            return Vector2.Lerp(previous, end, (float)((at - from) / (to - from)));
        }
    }
}
