using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class BackBladeCast
{
    /// <summary>从刃根绕过肥厚的钝背、短斜尖和内侧开锋面。判定和画布都用这片轮廓。</summary>
    internal static readonly Vector2[] Outline =
        [new(0f, -.09f), new(.21f, -.90f), new(.59f, -1f), new(1f, .04f), new(.78f, .40f), new(.35f, .68f)];

    /// <summary>本段第一次接触的比例、刃面实点和受力方向。</summary>
    /// <param name="fraction">占当前扫过时间段的比例。</param>
    /// <param name="point">刃面实际触碰位置和高度。</param>
    /// <param name="normal">从刃面指向被碰表面的方向。</param>
    /// <param name="phase">挡刃事件，触人或挥空时为空。</param>
    /// <param name="target">碰到的人物编号，挡刃或挥空时为零。</param>
    internal readonly struct Contact(float fraction, Vector3 point, Vector3 normal, string phase = null, long target = 0)
    {
        /// <summary>刃面达到触点的相对时间。</summary>
        internal readonly float Fraction = fraction;

        /// <summary>碰触的位置和受力方向。</summary>
        internal readonly Vector3 Point = point, Normal = normal;

        /// <summary>记录挡面的阶段或实际受击人物。</summary>
        internal readonly string Phase = phase;
        internal readonly long Target = target;
    }

    internal static Contact FirstContact(in AbilityCapsule from, in AbilityCapsule to, Vector3 foot, Vector2 reverse,
        float bodyFrom, float bodyTo, MapBox map, Kingdom kingdom, long owner, Func<WorldTile, bool> allows,
        List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> previousBodies)
    {
        Bounds bounds = AbilityContactIndex.Swept(from, to);
        Contact first = map == null ? new Contact(float.PositiveInfinity, default, default) :
            FirstObstruction(from, to, bounds, map, kingdom, owner, reverse, allows);
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule before = previous.At(current, bodyFrom), after = previous.At(current, bodyTo);
            float nearDepth = Vector2.Dot(before.A - foot, reverse), farDepth = Vector2.Dot(after.A - foot, reverse);
            const float RearEdge = .00001f;
            if (Mathf.Max(nearDepth, farDepth) < RearEdge ||
                !bounds.Intersects(AbilityContactIndex.Swept(before, after))) continue;

            float enters = nearDepth < RearEdge ? Mathf.InverseLerp(nearDepth, farDepth, RearEdge) : 0f;
            float leaves = farDepth < RearEdge ? Mathf.InverseLerp(nearDepth, farDepth, RearEdge) : 1f;
            if (!AbilityPairSweep.Find(from.At(to, enters), from.At(to, leaves),
                    before.At(after, enters), before.At(after, leaves),
                    out float rearFraction, out Vector3 point, out Vector3 normal)) continue;

            float at = Mathf.Lerp(enters, leaves, rearFraction);
            if (at > first.Fraction || at == first.Fraction && (first.Target == 0 || body.Id >= first.Target)) continue;
            Vector3 centre = Vector3.Lerp(before.A, after.A, at);
            if (map != null && (!allows(TileAt(map, centre)) || !allows(TileAt(map, point)))) continue;
            first = new Contact(at, point, normal, target: body.Id);
        }

        return first;
    }

    internal static Vector3 Tip(in AbilityCapsule shape) =>
        (shape.Prism.Pose.Vertex(3) + shape.Prism.Pose.Vertex(3 + Outline.Length)) * .5f;

    /// <summary>把刀锋和格面做空间相交，直接取实际墙面点。</summary>
    /// <param name="from">本段刃面起态。</param>
    /// <param name="to">本段刃面止态。</param>
    /// <param name="bounds">整段扫过的实际范围。</param>
    private static Contact FirstObstruction(in AbilityCapsule from, in AbilityCapsule to, Bounds bounds,
        MapBox map, Kingdom kingdom, long owner, Vector2 reverse, Func<WorldTile, bool> allows)
    {
        Contact first = new(float.PositiveInfinity, default, default);
        for (int row = Mathf.CeilToInt(bounds.min.y) - 1; row <= Mathf.FloorToInt(bounds.max.y); row++)
        for (int column = Mathf.CeilToInt(bounds.min.x) - 1; column <= Mathf.FloorToInt(bounds.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool allowed = allows(tile);
            if (allowed && tile.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                tile.building?.isAlive() != true) continue;

            Vector3 centre = new(column + .5f, row + .5f, bounds.center.z);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, bounds.extents.z + .01f));
            if (!AbilityPairSweep.Find(from, to, wall, wall, out float at, out Vector3 point, out Vector3 normal) ||
                at >= first.Fraction) continue;

            point.x = Mathf.Clamp(point.x, column, column + 1f);
            point.y = Mathf.Clamp(point.y, row, row + 1f);
            first = new Contact(at, point, normal, allowed ? "反锋墙挡" : "反锋边界挡");
        }

        if (ConstructedAbilityService.TryClipCrossBlades(from, to, kingdom, owner,
                out float shieldAt, out Vector3 shieldPoint) && shieldAt < first.Fraction)
            first = new Contact(shieldAt, shieldPoint, reverse, "反锋屏障挡");
        return first;
    }

    internal static AbilityCapsule ShapeAt(Vector3 root, Vector2 reverse, float breadth, float open)
    {
        float reach = Range * (1f - .35f * Mathf.Max(0f, breadth - 1f));
        Vector2 side = new(-reverse.y, reverse.x);
        Vector3 heel = root + (Vector3)reverse * .025f;
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, (Vector3)reverse * Mathf.Lerp(.055f, reach - .025f, open) +
                           Vector3.forward * Mathf.Lerp(.12f, -.075f, open));
        frame.SetColumn(1, Vector3.forward * Mathf.Lerp(.055f, .079f, open));
        frame.SetColumn(2, (Vector3)side * Mathf.Lerp(.055f, .31f * breadth, open) +
                           Vector3.forward * Mathf.Lerp(.04f, .115f, open));
        frame.SetColumn(3, new Vector4(heel.x, heel.y, heel.z, 1f));
        return new AbilityCapsule(0, heel, heel, 0f, null, prism: new AbilityPrism(Outline, frame));
    }

    /// <summary>从实际位置取对应的原版地块。</summary>
    /// <param name="point">地块上的实际位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) => map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
