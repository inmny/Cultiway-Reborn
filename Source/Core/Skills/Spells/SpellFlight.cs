using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>离手前的绕行幅度和时间。每个阵位从自己的锚点取样。</summary>
internal readonly struct SpellOpening(float seconds, float radius, float degrees, float lead = 0f)
{
    internal float Seconds { get; } = seconds;
    private float Radius { get; } = radius;
    private float Degrees { get; } = degrees;
    private float Lead { get; } = lead;

    internal static readonly SpellOpening Orbit = new(.48f, 1.42f, 246f);
    internal static readonly SpellOpening DeepOrbit = new(.57f, 1.78f, 295f);

    /// <summary>从瞄点反找切点，让直飞形体从弧线上离手后仍指向原瞄点。</summary>
    private Vector2 AimDirection(Vector3 anchor, Vector3 aim, Vector2 fallback, float sign)
    {
        Vector2 offset = aim - anchor;
        float reach = offset.magnitude;
        if (reach <= Radius + .25f) return reach > .01f ? offset / reach : fallback;
        Vector2 forward = offset / reach;
        Vector2 side = new(-forward.y, forward.x);
        float lateral = sign * Radius / reach;
        return forward * Mathf.Sqrt(1f - lateral * lateral) + side * lateral;
    }

    /// <summary>器物可边绕边向前送，离手时沿最终圆弧的切线飞出。</summary>
    internal SpellLaunchPose SampleToward(Vector3 anchor, Vector3 start, Vector3 aim, Vector2 fallback, float age, float sign)
    {
        Vector2 direction = aim - anchor;
        Vector3 leadOffset = (Vector3)(direction.sqrMagnitude > .001f ? direction.normalized : fallback) * Lead;
        Vector2 forward = AimDirection(anchor + leadOffset, aim, fallback, sign);
        return Sample(anchor, start, forward, age, sign, leadOffset);
    }

    internal SpellLaunchPose Sample(Vector3 anchor, Vector3 start, Vector2 forward, float age, float sign, Vector3 leadOffset = default)
    {
        float t = Mathf.Clamp01(age / Seconds);
        Vector3 point = Point(anchor, start, forward, t, sign, leadOffset);
        float before = Mathf.Max(0f, t - .005f), after = Mathf.Min(1f, t + .005f);
        Vector3 velocity = (Point(anchor, start, forward, after, sign, leadOffset) -
                            Point(anchor, start, forward, before, sign, leadOffset)) / ((after - before) * Seconds);
        return new SpellLaunchPose(point, velocity, point.y > anchor.y + .1f);
    }

    private Vector3 Point(Vector3 anchor, Vector3 start, Vector2 forward, float t, float sign, Vector3 leadOffset)
    {
        float swept = t * (.55f + .45f * t);
        float angle = -sign * (90f + Degrees * (1f - swept)) * Mathf.Deg2Rad;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 radial = forward * Mathf.Cos(angle) + side * Mathf.Sin(angle);
        float radius = Radius * Mathf.Lerp(.64f, 1f, Mathf.SmoothStep(0f, 1f, t));
        Vector3 orbit = anchor + (Vector3)(radial * radius) +
            leadOffset * Mathf.SmoothStep(0f, 1f, t) + Vector3.forward * (.46f * Mathf.Sin(t * Mathf.PI));
        return Vector3.Lerp(start, orbit, Mathf.SmoothStep(0f, 1f, t * 4.5f));
    }
}

/// <summary>同一个物件交给飞行和绘制时的实际位置及速度。</summary>
internal readonly struct SpellLaunchPose(Vector3 position, Vector3 velocity, bool behind)
{
    internal Vector3 Position { get; } = position;
    internal Vector3 Velocity { get; } = velocity;
    internal bool Behind { get; } = behind;

    internal Vector2 Facing(Vector2 fallback) => ((Vector2)Velocity).sqrMagnitude > .0001f
        ? ((Vector2)Velocity).normalized : fallback;
}

/// <summary>离手后如何走。无覆盖时沿用基础术的运动。</summary>
internal enum SpellFlightRoute { Native, Flank, Dive, Return }

/// <summary>投射术、实体飞剑和剑阵可以共用的连续曲线。</summary>
internal static class SpellFlight
{
    internal const float SweepStep = .035f;

    internal static Vector3 At(SpellFlightRoute route, Vector3 origin, Vector3 aim, Vector3 velocity,
        Vector2 fallback, float age, float duration, float side)
    {
        float t = Mathf.Clamp01(age / duration);
        Vector2 flat = aim - origin;
        Vector2 forward = flat.sqrMagnitude > .001f ? flat.normalized : fallback;
        Vector3 lateral = new Vector3(-forward.y, forward.x) * side;
        float distance = flat.magnitude;
        if (route == SpellFlightRoute.Dive)
        {
            float lift = Mathf.Clamp(2f + distance * .44f, 2f, 6.5f);
            Vector3 first = InitialHandle(origin, velocity, duration,
                origin + (Vector3)forward * distance * .14f + Vector3.forward * lift * .85f);
            // 末段水平位移收小，真实下落方向近乎朝下。
            return Curve(origin, first, aim - (Vector3)forward * (distance * .10f) + Vector3.forward * lift * 1.6f,
                aim, t);
        }
        if (route == SpellFlightRoute.Return)
        {
            float sweep = Mathf.Clamp(distance * .50f, .9f, 3.7f);
            Vector3 across = lateral * sweep;
            Vector3 turn = (Vector3)forward * Mathf.Min(distance * .24f, 1.4f);
            Vector3 start = InitialHandle(origin, velocity, duration * .5f, origin + across + turn);
            // 前后两段在最外端沿同一方向接合，外段完成才折入回程。
            if (t < .5f) return Curve(origin, start, aim + across + turn, aim, t * 2f);
            return Curve(aim, aim - across - turn, origin - across + turn, origin, t * 2f - 1f);
        }
        float bend = Mathf.Clamp(distance * .61f, .65f, 4.6f);
        Vector3 shoulder = (Vector3)forward * (distance * .28f) + lateral * bend;
        Vector3 point = Curve(origin, InitialHandle(origin, velocity, duration, origin + shoulder),
            aim - (Vector3)forward * (distance * .30f) + lateral * (bend * .92f), aim, t);
        // 先从侧面掠入，再在目标身边降到原瞄点。飞行中仍扫真实高度。
        point.z = Mathf.SmoothStep(origin.z, aim.z, Mathf.InverseLerp(.71f, 1f, t));
        return Carry(point, Vector3.forward * velocity.z, age, Mathf.Min(duration * .24f, .18f));
    }

    /// <summary>原弹道保留终点和主要运动，只在离手的短距离内接住切向速度。</summary>
    internal static Vector3 Carry(Vector3 planned, Vector3 deltaVelocity, float age, float blend)
    {
        if (age >= blend) return planned;
        float rest = 1f - age / blend;
        return planned + deltaVelocity * (age * rest * rest);
    }

    internal static Vector3 Curve(Vector3 start, Vector3 first, Vector3 second, Vector3 end, float t)
    {
        float rest = 1f - t;
        return start * (rest * rest * rest) + first * (3f * rest * rest * t) +
               second * (3f * rest * t * t) + end * (t * t * t);
    }

    private static Vector3 InitialHandle(Vector3 origin, Vector3 velocity, float duration, Vector3 fallback) =>
        velocity.sqrMagnitude > .001f ? origin + velocity * (duration / 3f) : fallback;
}

/// <summary>查询当前空间的地格。越界或权限拒绝在入格处立刻停止。</summary>
internal interface IFlightSurface
{
    bool AllowsFlight(Vector2Int cell, out bool solid);
}

/// <summary>一段投射运动的两端。接触参数沿此段取实际停点。</summary>
internal readonly struct SpellFlightSegment(Vector3 from, Vector3 to)
{
    internal Vector3 From { get; } = from;
    internal Vector3 To { get; } = to;
    internal Vector3 At(float fraction) => Vector3.LerpUnclamped(From, To, fraction);
    internal static bool BeforeBarrier(float contact, float barrier) => contact < barrier - .0001f;

    /// <summary>沿射线列出经过的地格及进出时刻。相邻格只共用边界，斜穿短角也保留。</summary>
    internal struct Cells
    {
        private readonly Vector2Int end, step;
        private readonly Vector2 stride;
        private Vector2 boundary;
        private bool started;
        internal Vector2Int Cell;
        internal float Enter, Exit;

        internal Cells(in SpellFlightSegment flight) : this()
        {
            Cell = Vector2Int.FloorToInt(flight.From);
            end = Vector2Int.FloorToInt(flight.To);
            Vector3 travel = flight.To - flight.From;
            step = new Vector2Int(System.Math.Sign(travel.x), System.Math.Sign(travel.y));
            stride = new Vector2(step.x == 0 ? 0 : Mathf.Abs(1 / travel.x), step.y == 0 ? 0 : Mathf.Abs(1 / travel.y));
            boundary.x = Cell.x == end.x ? float.PositiveInfinity : (Cell.x + (step.x > 0 ? 1 : 0) - flight.From.x) / travel.x;
            boundary.y = Cell.y == end.y ? float.PositiveInfinity : (Cell.y + (step.y > 0 ? 1 : 0) - flight.From.y) / travel.y;
        }

        internal bool Next()
        {
            if (started)
            {
                if (Cell == end) return false;
                float at = Mathf.Min(boundary.x, boundary.y);
                Enter = Exit;
                if (boundary.x == at)
                {
                    Cell.x += step.x;
                    boundary.x = Cell.x == end.x ? float.PositiveInfinity : boundary.x + stride.x;
                }
                if (boundary.y == at)
                {
                    Cell.y += step.y;
                    boundary.y = Cell.y == end.y ? float.PositiveInfinity : boundary.y + stride.y;
                }
            }
            started = true;
            Exit = Mathf.Min(1f, Mathf.Min(boundary.x, boundary.y));
            return true;
        }
    }

    /// <summary>主图、洞天与演武共用经过的地格和真实入墙高度，查询器只给地形与权限。</summary>
    internal float FirstWall<T>(float halfHeight, T surface) where T : IFlightSurface
    {
        var cells = new Cells(this);
        while (cells.Next())
        {
            if (!surface.AllowsFlight(cells.Cell, out bool solid)) return cells.Enter;
            if (!solid) continue;
            float at = WallContact(cells, halfHeight);
            if (at <= 1f) return at;
        }
        return float.PositiveInfinity;
    }

    /// <summary>下落中的法体会从墙顶进入逻辑格。返回首次碰到墙面的时刻。</summary>
    internal float WallContact(in Cells cells, float halfHeight)
    {
        float top = 1.35f + halfHeight;
        if (At(cells.Enter).z <= top) return cells.Enter;
        return At(cells.Exit).z <= top ? Mathf.InverseLerp(From.z, To.z, top) : float.PositiveInfinity;
    }
}
