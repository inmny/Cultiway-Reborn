using System.Collections.Generic;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class SandSpindleCast
{
    /// <summary>砂锥俯视的凸形边界，以锥尖为起点，向后逐渐变宽。</summary>
    private static readonly Vector2[] Footprint =
    [
        new(0f, 0f), new(-.89f, .94f), new(-.96f, 1f), new(-1f, .69f),
        new(-1f, -.69f), new(-.96f, -1f), new(-.89f, -.94f)
    ];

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
