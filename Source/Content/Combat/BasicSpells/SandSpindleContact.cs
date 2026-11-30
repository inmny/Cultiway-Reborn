using System.Collections.Generic;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SandSpindleCast
{
    /// <summary>砂锥俯视的凸形边界，以锥尖为起点，向后逐渐变宽。</summary>
    private static readonly Vector2[] Footprint =
    [
        new(0f, 0f), new(-.89f, .94f), new(-.96f, 1f), new(-1f, .69f),
        new(-1f, -.69f), new(-.96f, -1f), new(-.89f, -.94f)
    ];

    /// <summary>共用选敌的采集结果及前后两帧接地敌人的身体位置。</summary>
    private readonly HashSet<long> excluded = new();
    private readonly List<CombatTargeting.TargetBody> nearby = new();
    private Dictionary<long, AbilityCapsule> previous = new(), current = new();

    /// <summary>当前扫掠中碰到的第一格、格面触点及朝外的方向。</summary>
    /// <param name="fraction">这一段的位置比例。</param>
    /// <param name="point">实际挡面坐标。</param>
    /// <param name="away">从挡面向来的方向。</param>
    /// <param name="tile">原版挡格，地图外为空。</param>
    internal readonly struct WallStop(float fraction, Vector3 point, Vector2 away, WorldTile tile)
    {
        /// <summary>可与人物接触直接比较的进度和实际挡面资料。</summary>
        internal readonly float Fraction = fraction;
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Away = away;
        internal readonly WorldTile Tile = tile;
    }

    /// <summary>沿用共用敌我与身体边界，只保留真正站在地上的敌人。</summary>
    private void CaptureBodies() => CaptureBodies(Map, hand, Range, enemies, excluded, nearby, current);

    internal static void CaptureBodies(MapBox map, Vector2 centre, float reach, CombatTargeting.CastEnemies enemies,
        HashSet<long> excluded, List<CombatTargeting.TargetBody> nearby, Dictionary<long, AbilityCapsule> output)
    {
        output.Clear();
        CombatTargeting.CaptureBodies(centre, reach, enemies, excluded, nearby);
        foreach (var body in nearby)
        {
            Actor actor = map.units.get(body.Id);
            if (actor == null || !WallSparkContact.IsGrounded(map, actor) || actor.move_jump_offset.y > .10f) continue;
            output[body.Id] = body.Boundary;
        }
    }

    /// <summary>保留这一帧的脚位，下一帧能跟上横穿路线的敌人。</summary>
    private void RememberBodies() => (previous, current) = (current, previous);

    /// <summary>将砂锥低矮的实体边界摆到实际飞行位置。</summary>
    /// <param name="pose">锥尖、离地高度及成形量。</param>
    private AbilityCapsule Solid(in SandSpindlePose pose) => Solid(pose, forward);

    internal static AbilityCapsule Solid(in SandSpindlePose pose, Vector2 forward)
    {
        Vector2 side = new(-forward.y, forward.x);
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, (Vector3)(forward * (SandSpindlePose.Length * pose.Size)));
        frame.SetColumn(1, new Vector4(0f, 0f, SandSpindlePose.Depth * pose.Size, 0f));
        frame.SetColumn(2, (Vector3)(side * (SandSpindlePose.Width * pose.Size)));
        frame.SetColumn(3, new Vector4(pose.Tip.x, pose.Tip.y, pose.Tip.z, 1f));
        return new AbilityCapsule(0, pose.Tip, pose.Tip, 0f, null, prism: new AbilityPrism(Footprint, frame));
    }

    /// <summary>比较同一时间窗的移动敌体和墙面。相同时先算墙，再按敌人编号排定先后。</summary>
    /// <param name="from">当前连续飞行段的起始世界秒数。</param>
    /// <param name="to">当前连续飞行段的结束世界秒数。</param>
    /// <param name="elapsed">当前原版帧的时点，用来对齐敌人的移动。</param>
    private void Sweep(float from, float to, float elapsed)
    {
        AbilityCapsule first = Solid(PoseAt(from)), last = Solid(PoseAt(to));
        Bounds bounds = AbilityContactIndex.Swept(first, last);
        WallStop wall = FirstBlock(first, last, bounds);
        float start = Mathf.InverseLerp(time, elapsed, from), end = Mathf.InverseLerp(time, elapsed, to);
        if (FirstBody(Map, order.WorldScope, forward, first, last, bounds, previous, current, start, end,
                wall.Fraction, out float earliest, out long target, out Vector3 touch))
            Strike(target, Mathf.Lerp(from, to, earliest), touch);
        else if (wall.Fraction <= 1f) Block(Mathf.Lerp(from, to, wall.Fraction), wall);
    }

    internal static bool FirstBody(MapBox map, ConstructionWorldScope scope, Vector2 forward,
        in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, Dictionary<long, AbilityCapsule> previous,
        Dictionary<long, AbilityCapsule> current, float start, float end, float limit, out float earliest,
        out long target, out Vector3 touch)
    {
        float speed = first.TravelTo(last);
        earliest = float.PositiveInfinity;
        target = 0;
        touch = default;
        foreach (var body in current)
        {
            if (!previous.TryGetValue(body.Key, out AbilityCapsule prior)) prior = body.Value;
            AbilityCapsule before = prior.At(body.Value, start), after = prior.At(body.Value, end);
            if (!bounds.Intersects(AbilityContactIndex.Swept(before, after)) ||
                !AbilityPairSweep.FindMeasured(first, last, before, after, 0f, 1f, limit - .00001f,
                    speed, float.NaN, out float fraction, out Vector3 point, out _) ||
                fraction > earliest || fraction == earliest && body.Key >= target ||
                !CanReachFoot(map, scope, forward, point, Vector3.Lerp(before.A, after.A, fraction))) continue;

            earliest = fraction;
            target = body.Key;
            touch = point;
        }

        return target != 0;
    }

    /// <summary>体型宽的敌人若从墙后伸出碰撞边缘，脚点仍须能从实际触点到达。</summary>
    /// <param name="touch">砂锥先碰到的身体表面。</param>
    /// <param name="foot">该时点人物的位置。</param>
    private static bool CanReachFoot(MapBox map, ConstructionWorldScope scope, Vector2 forward,
        Vector3 touch, Vector3 foot)
    {
        foot.z = touch.z;
        if (WallSparkContact.TileAt(map, touch) == WallSparkContact.TileAt(map, foot)) return true;
        var start = new AbilityCapsule(0, touch, touch, 0f, null);
        var end = new AbilityCapsule(0, foot, foot, 0f, null);
        return FirstBlock(map, scope, forward, start, end, AbilityContactIndex.Swept(start, end)).Fraction > 1f;
    }

    /// <summary>用共用连续扫掠找原版格面的首次触点，同时挡住地图外和本次许可外的空间。</summary>
    /// <param name="first">扫掠开始的实体。</param>
    /// <param name="last">扫掠结束的实体。</param>
    /// <param name="bounds">沿途实际覆盖的三维外框。</param>
    private WallStop FirstBlock(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds)
        => FirstBlock(Map, order.WorldScope, forward, first, last, bounds);

    internal static WallStop FirstBlock(MapBox map, ConstructionWorldScope scope, Vector2 forward,
        in AbilityCapsule first, in AbilityCapsule last, Bounds bounds)
    {
        WallStop nearest = new(float.PositiveInfinity, default, default, null);
        float speed = first.TravelTo(last);
        Vector3 low = bounds.min, high = bounds.max;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { wall: false, block: false, mountains: false } &&
                tile.top_type is not { wall: true } and not { block: true } &&
                scope?.Allows(AbilityId, tile) != false) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.FindMeasured(cell, cell, first, last, 0f, 1f, nearest.Fraction,
                    0f, speed, out float fraction, out Vector3 point, out Vector3 normal)) continue;

            Vector2 away = new(normal.x, normal.y);
            nearest = new WallStop(fraction, point, away.sqrMagnitude > .000001f ? away.normalized : -forward, tile);
        }
        return nearest;
    }
}
