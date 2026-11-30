using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以同一条实际路线比较地面、有限墙面和身体的首次接触。</summary>
internal sealed partial class BouncingSeedCast
{
    /// <summary>碰到的表面决定是否弹起、伤人或直接结束。</summary>
    internal enum Surface { Dry, Water, Wall, Boundary, Other, Enemy }

    /// <summary>共同小段内的首次接触。</summary>
    /// <param name="fraction">实际接触所在的小段比例。</param><param name="point">表面上的实际位置。</param>
    /// <param name="surface">碰到的表面。</param><param name="target">触敌时的人物编号。</param>
    private readonly struct Meeting(float fraction, Vector3 point, Surface surface, long target = 0)
    {
        /// <summary>实际接触所在的小段比例。</summary>
        internal readonly float Fraction = fraction;
        /// <summary>表面上的实际位置。</summary>
        internal readonly Vector3 Point = point;
        /// <summary>碰到的表面及触敌的人物编号。</summary>
        internal readonly Surface Surface = surface;
        internal readonly long Target = target;
    }

    /// <summary>种籽的实心轮廓，用共用扫掠求地面和墙面的实际触点。</summary>
    internal static readonly BodySurfaceMesh Shell = new(
        new[]
        {
            Vector3.back * Radius, Vector3.forward * Radius, Vector3.right * Radius,
            Vector3.up * Radius, Vector3.left * Radius, Vector3.down * Radius
        },
        new[] { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5, 1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 });

    /// <summary>保留本帧及上一帧的身体边界，和种籽沿同一时间扫掠。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>保存已经采集的前态，然后读取本帧敌人的实际身体。</summary>
    private void CaptureBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
        CombatTargeting.CaptureBodies(position, Range, enemies, excluded, bodies);
    }

    /// <summary>用种身半径构成接触查询的球形范围。</summary>
    /// <param name="centre">实际种心。</param>
    private static AbilityCapsule BodyAt(Vector3 centre) => new(0, centre, centre, Radius, null);

    /// <summary>比较本小段的挡面和地面。已经弹起时才检查身体，最终只保留一个触点。</summary>
    /// <param name="start">本小段开始时点。</param><param name="end">本小段结束时点。</param>
    /// <param name="elapsed">当前游戏帧时点。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        Vector3 from = position, to = CentreAt(end);
        var first = BodyAt(from);
        var last = BodyAt(to);
        Meeting nearest = FindEnvironment(first, last, ground: true);
        if (bounceAt >= 0f) FindEnemy(first, last, start, end, elapsed, ref nearest);

        if (nearest.Fraction > 1f)
        {
            position = to;
            return;
        }
        float at = Mathf.Lerp(start, end, nearest.Fraction);
        position = Vector3.Lerp(from, to, nearest.Fraction);
        if (nearest.Surface == Surface.Dry && bounceAt < 0f) Bounce(at, nearest.Point);
        else Stop(at, nearest);
    }

    /// <summary>手到出手点和离手后的种籽共用有限墙面。第一抛和弹跳另算地表。</summary>
    /// <param name="first">种籽小段的前态。</param><param name="last">种籽小段的后态。</param>
    /// <param name="ground">飞行时一并寻找地表接触。</param>
    private Meeting FindEnvironment(in AbilityCapsule first, in AbilityCapsule last, bool ground)
    {
        Bounds bounds = AbilityContactIndex.Swept(first, last);
        bounds.Expand(BodySurfaceSweep.Tolerance * 2f);
        var nearest = new Meeting(float.PositiveInfinity, default, Surface.Boundary);
        var fromPose = new BodySurfaceTransform(Vector3.zero, first.A, Quaternion.identity);
        var toPose = new BodySurfaceTransform(Vector3.zero, last.A, Quaternion.identity);
        if (BodySurfaceSweep.Find(Shell, fromPose, toPose, terrain,
                ConstructedAbilityService.CaptureBodyEnvironment(bounds, terrain), out BodySurfaceHit hit, ground))
        {
            Surface surface = hit.Reason switch
            {
                "GroundContact" => ReadGround(TileAt(hit.Point)),
                "WorldBoundary" => Surface.Boundary,
                _ => Surface.Wall
            };
            nearest = new Meeting(hit.Fraction, hit.Point, surface);
        }
        if (order.WorldScope != null) FindScope(first, last, bounds, ref nearest);
        return nearest;
    }

    /// <summary>移动身体和种籽同步取样。同一时点先处理环境，再按人物编号取首个敌人。</summary>
    /// <param name="first">种籽前态。</param><param name="last">种籽后态。</param>
    /// <param name="start">小段起点时刻。</param><param name="end">小段末尾时刻。</param>
    /// <param name="elapsed">当前原版帧时刻。</param><param name="nearest">目前最早的接触。</param>
    private void FindEnemy(in AbilityCapsule first, in AbilityCapsule last, float start, float end, float elapsed,
        ref Meeting nearest)
    {
        float begin = Mathf.InverseLerp(time, elapsed, start), finish = Mathf.InverseLerp(time, elapsed, end);
        foreach (var body in bodies)
        {
            if (targets?.CanAffect(body.Id) == false) continue;
            var current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out var previous)) previous = current;
            var before = previous.At(current, begin);
            var after = previous.At(current, finish);
            if (before.A.z - before.Radius > .0001f && after.A.z - after.Radius > .0001f) continue;
            if (!AbilityPairSweep.Find(first, last, OnTerrain(before), OnTerrain(after), out float fraction, out Vector3 point, out _) ||
                fraction > nearest.Fraction || fraction == nearest.Fraction &&
                (nearest.Surface != Surface.Enemy || nearest.Target <= body.Id)) continue;
            var touched = before.At(after, fraction);
            Actor actor = Map.units.get(body.Id);
            if (touched.A.z - touched.Radius > .0001f || actor == null || actor.isInAir() ||
                actor.isAffectedByLiquid() || ReadGround(TileAt(touched.A)) != Surface.Dry) continue;
            nearest = new Meeting(fraction, point, Surface.Enemy, body.Id);
        }
    }

    /// <summary>沿实际种籽宽度裁掉进入任务禁止格的路段。</summary>
    /// <param name="first">种籽前态。</param><param name="last">种籽后态。</param>
    /// <param name="bounds">本小段实际扫过的范围。</param><param name="nearest">目前最早的接触。</param>
    private void FindScope(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, ref Meeting nearest)
    {
        for (int row = Mathf.FloorToInt(bounds.min.y); row <= Mathf.FloorToInt(bounds.max.y); row++)
        for (int column = Mathf.FloorToInt(bounds.min.x); column <= Mathf.FloorToInt(bounds.max.x); column++)
        {
            WorldTile tile = Map.GetTile(column, row);
            if (tile == null || order.WorldScope.Allows(AbilityId, tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, bounds.center.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, bounds.extents.z));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) ||
                fraction > nearest.Fraction) continue;
            AbilityBoxContact.Distance(first, last, cell, cell, fraction, out _, out Vector3 point);
            nearest = new Meeting(fraction, point, Surface.Boundary);
        }
    }

    /// <summary>把人物局部脚下高度转到种籽使用的共同地表高度。</summary>
    /// <param name="body">原版人物身体边界。</param>
    private AbilityCapsule OnTerrain(in AbilityCapsule body)
    {
        Vector3 lift = Vector3.forward * GroundAt(body.A);
        return new AbilityCapsule(0, body.A + lift, body.B + lift, body.Radius, null);
    }

    /// <summary>实际触地时才读格子材质和任务许可。</summary>
    /// <param name="tile">触点或人物脚下所在的地格。</param>
    private Surface ReadGround(WorldTile tile)
    {
        if (tile == null || order.WorldScope?.Allows(AbilityId, tile) == false) return Surface.Boundary;
        return SurfaceAt(tile);
    }

    internal static Surface SurfaceAt(WorldTile tile)
    {
        if (tile == null) return Surface.Boundary;
        if (tile.Type.block || tile.Type.wall) return Surface.Wall;
        if (tile.Type.liquid) return Surface.Water;
        return tile.Type.ground ? Surface.Dry : Surface.Other;
    }

    /// <summary>用实际平面点查询原版地格。</summary>
    /// <param name="point">地图平面坐标。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>读取共用地表高度，原版平地以零为地面。</summary>
    /// <param name="point">地图平面坐标。</param>
    private float GroundAt(Vector2 point) => terrain?.Sample(point.x, point.y) ?? 0f;
}
