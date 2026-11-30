using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让同一块厚冰和原版人物、墙格在一条时间线上求首个触点。</summary>
internal sealed partial class IceMalletCast
{
    /// <summary>沿出手和横向两轴排列的不规则凸轮廓，供结算及画面共用。</summary>
    internal static readonly Vector2[] Outline =
    [
        new(-1f, -.51f), new(-.59f, -.90f), new(.43f, -1f), new(.95f, -.58f),
        new(1f, .45f), new(.60f, .85f), new(-.50f, 1f), new(-.94f, .52f)
    ];

    /// <summary>附近敌人的当帧边界与上一帧的同一身体。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>一次真实阻挡的最早进度、位置、格号和实录名；空结果没有有限进度。</summary>
    /// <param name="fraction">该段中发生阻挡的比例。</param>
    /// <param name="point">实际触面。</param>
    /// <param name="tile">真实挡路格的编号。</param>
    /// <param name="phase">报告给实录的事件名。</param>
    /// <param name="hard">坚硬挡面会让冰块破裂。</param>
    internal readonly struct Obstruction(float fraction, Vector3 point, long tile, string phase, bool hard)
    {
        /// <summary>该段中发生阻挡的比例和实际触面。</summary>
        internal readonly float Fraction = fraction;
        internal readonly Vector3 Point = point;

        /// <summary>实录使用的地图格编号和事件名。</summary>
        internal readonly long Tile = tile;
        internal readonly string Phase = phase;

        /// <summary>实际挡面能否让冰块碎裂。</summary>
        internal readonly bool Hard = hard;
    }

    /// <summary>保存前后两帧身体边界，当前原版离地状态独立于身体大小。</summary>
    private void CaptureBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
        CombatTargeting.CaptureBodies(foot, Range, enemies, excluded, bodies);
    }

    /// <summary>身旁的冰面先斜立再压平，推出期间保持同一高度和直线。</summary>
    /// <param name="age">施放时间，蓄势和行进都使用真实世界时钟。</param>
    private AbilityCapsule ShapeAt(float age)
    {
        float form = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, ReleaseAt, age));
        float travel = Mathf.InverseLerp(ReleaseAt, ReleaseAt + FlightTime, age);
        Vector2 basePoint = foot + forward * Mathf.Lerp(Mathf.Lerp(.40f, StartDepth, form), EndDepth, travel) -
            side * (.40f * (1f - form));
        Vector3 centre = new(basePoint.x, basePoint.y, Mathf.Lerp(.77f, .47f, form));
        return ShapeAt(centre, forward, form, headWidthScale);
    }

    internal static AbilityCapsule ShapeAt(Vector3 centre, Vector2 forward, float form, float width)
    {
        Vector2 side = new(-forward.y, forward.x);
        float size = Mathf.Lerp(.20f, 1f, form);
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, ((Vector3)forward * .46f + Vector3.back * Mathf.Lerp(.18f, .08f, form)) * size);
        frame.SetColumn(1, ((Vector3)forward * .035f + Vector3.forward * .31f) * size);
        frame.SetColumn(2, ((Vector3)side * (.50f * width) + Vector3.forward * .04f) * size);
        frame.SetColumn(3, new Vector4(centre.x, centre.y, centre.z, 1f));
        return new AbilityCapsule(0, centre, centre, 0f, null, prism: new AbilityPrism(Outline, frame));
    }

    /// <summary>凝成时尚未出手，只检查冰块是否在形成过程中碰到挡面。</summary>
    /// <param name="start">观察冰块的起始时点。</param>
    /// <param name="end">观察冰块的末尾时点。</param>
    /// <param name="elapsed">实际确认的原版帧时点。</param>
    private void CheckFormingIce(float start, float end, float elapsed)
    {
        AbilityCapsule first = ShapeAt(start), last = ShapeAt(end);
        Obstruction wall = FirstObstruction(first, last, AbilityContactIndex.Swept(first, last));
        if (wall.Fraction <= 1f) StopAtWall(first, last, wall, start, end, elapsed);
    }

    /// <summary>选出同一帧内最早的触面。墙与人同时到达时先由墙截停。</summary>
    /// <param name="start">本段实际开始的时点。</param>
    /// <param name="end">本段实际结束的时点。</param>
    /// <param name="elapsed">实际确认这一段的时点。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        AbilityCapsule first = ShapeAt(start), last = ShapeAt(end);
        Bounds bounds = AbilityContactIndex.Swept(first, last);
        Obstruction wall = FirstObstruction(first, last, bounds);
        float frameStart = Mathf.InverseLerp(time, elapsed, start);
        float frameEnd = Mathf.InverseLerp(time, elapsed, end);
        long target = FirstGroundedBody(Map, order.WorldScope, foot, forward, first, last, bounds, bodies,
            previousBodies, frameStart, frameEnd, wall.Fraction, out float closest, out Vector3 point);
        if (target != 0)
        {
            Stop(first.At(last, closest), point, Mathf.Lerp(start, end, closest), elapsed,
                "冰槌触敌", EffectEventKind.Contact, target);
            Strike(target);
        }
        else if (wall.Fraction <= 1f) StopAtWall(first, last, wall, start, end, elapsed);
    }

    internal static long FirstGroundedBody(MapBox map, ConstructionWorldScope scope, Vector2 foot, Vector2 forward,
        in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, List<CombatTargeting.TargetBody> bodies,
        Dictionary<long, AbilityCapsule> previousBodies, float frameStart, float frameEnd, float limit,
        out float closest, out Vector3 point)
    {
        closest = float.PositiveInfinity;
        long target = 0;
        point = default;
        foreach (var body in bodies)
        {
            Actor actor = map.units.get(body.Id);
            if (actor == null || !IsGrounded(actor)) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule before = previous.At(current, frameStart), after = previous.At(current, frameEnd);
            if (!bounds.Intersects(AbilityContactIndex.Swept(before, after)) ||
                !AbilityPairSweep.FindWithin(first, last, before, after, 0f, 1f, limit,
                    out float at, out Vector3 touch, out _) ||
                at > closest || at == closest && body.Id >= target) continue;

            AbilityCapsule touched = before.At(after, at);
            Vector2 feet = touched.A;
            WorldTile tile = TileAt(map, feet);
            if (touched.A.z - touched.Radius > GroundTolerance || Vector2.Dot(feet - foot, forward) <= 0f ||
                !Allows(tile, scope) || !OpenGround(tile)) continue;
            closest = at;
            target = body.Id;
            point = touch;
        }

        return target;
    }

    /// <summary>原版挡面只截停冰槌并反馈触点。</summary>
    /// <param name="first">该段冰槌起态。</param>
    /// <param name="last">该段冰槌止态。</param>
    /// <param name="wall">已经核对的挡面。</param>
    /// <param name="start">冰槌起态的时点。</param>
    /// <param name="end">冰槌止态的时点。</param>
    /// <param name="elapsed">本帧确认挡面的时点。</param>
    private void StopAtWall(in AbilityCapsule first, in AbilityCapsule last, in Obstruction wall,
        float start, float end, float elapsed) =>
        Stop(first.At(last, wall.Fraction), wall.Point, Mathf.Lerp(start, end, wall.Fraction), elapsed,
            wall.Phase, wall.Hard ? EffectEventKind.Clash : EffectEventKind.Recovering, wall.Tile);

    /// <summary>以厚冰的实际边界求墙面接触，并比较共用战斗屏障的挡点。</summary>
    /// <param name="first">该段冰槌起态。</param>
    /// <param name="last">该段冰槌止态。</param>
    /// <param name="bounds">冰槌在该段扫过的共同空间。</param>
    private Obstruction FirstObstruction(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds)
        => FirstObstruction(Map, order.WorldScope, kingdom, Source.id, first, last, bounds);

    internal static Obstruction FirstObstruction(MapBox map, ConstructionWorldScope scope, Kingdom kingdom, long source,
        in AbilityCapsule first, in AbilityCapsule last, Bounds bounds)
    {
        Obstruction nearest = new(float.PositiveInfinity, default, 0, null, false);
        for (int row = Mathf.CeilToInt(bounds.min.y) - 1; row <= Mathf.FloorToInt(bounds.max.y); row++)
        for (int column = Mathf.CeilToInt(bounds.min.x) - 1; column <= Mathf.FloorToInt(bounds.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool allowed = Allows(tile, scope);
            if (allowed && OpenGround(tile)) continue;

            Vector3 centre = new(column + .5f, row + .5f, bounds.center.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, bounds.extents.z + .02f));
            if (!AbilityPairSweep.Find(cell, cell, first, last, out float at, out Vector3 point, out _) ||
                at >= nearest.Fraction) continue;

            bool hard = allowed && (tile.Type is { wall: true } or { block: true } or { mountains: true } ||
                tile.top_type is { wall: true } or { block: true } || tile.building?.isAlive() == true);
            string phase = hard
                ? tile.top_type == TopTileLibrary.wall_iron ? "冰槌撞铁墙" : "冰槌撞墙"
                : "冰槌止于地界";
            nearest = new Obstruction(at, point, tile?.tile_id ?? 0, phase, hard);
        }

        if (ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, source,
                out float shieldAt, out Vector3 shieldPoint) && shieldAt < nearest.Fraction)
            nearest = new Obstruction(shieldAt, shieldPoint, 0, "冰槌撞屏障", true);
        return nearest;
    }
}
