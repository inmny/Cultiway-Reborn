using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class BackBladeCast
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

    /// <summary>从周围采集当前敌人的实际体型。选中的人物也要经过同一方向与碰撞检查。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(foot, Range, enemies, excluded, bodies);

    /// <summary>保留相邻帧的实际身体，供移动中的接触判断。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>先取墙与屏障的最早碰触，再比较敌人同时移动的身体。挡面同拍时优先。</summary>
    /// <param name="start">本帧有效刃路起秒。</param>
    /// <param name="finish">本帧有效刃路止秒。</param>
    /// <param name="elapsed">此帧的实际世界秒数。</param>
    private void Sweep(float start, float finish, float elapsed)
    {
        AbilityCapsule from = ShapeAt(start), to = ShapeAt(finish);
        float bodyFrom = Mathf.InverseLerp(time, elapsed, start), bodyTo = Mathf.InverseLerp(time, elapsed, finish);
        Contact first = FirstContact(from, to, foot, reverse, bodyFrom, bodyTo, Map, kingdom, Source.id,
            Allows, bodies, previousBodies);
        if (!float.IsPositiveInfinity(first.Fraction))
        {
            blade = from.At(to, first.Fraction);
            StopAt(first, Mathf.Lerp(start, finish, first.Fraction));
            return;
        }

        blade = to;
        if (finish >= ReleaseAt + Travel) StopAt(new Contact(1f, Tip(blade), reverse), finish);
    }

    internal static Contact FirstContact(in AbilityCapsule from, in AbilityCapsule to, Vector3 foot, Vector2 reverse,
        float bodyFrom, float bodyTo, MapBox map, Kingdom kingdom, long owner, Func<WorldTile, bool> allows,
        List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> previousBodies)
    {
        Bounds bounds = AbilityContactIndex.Swept(from, to);
        Contact first = FirstObstruction(from, to, bounds, map, kingdom, owner, reverse, allows);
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
            if (!allows(TileAt(map, centre)) || !allows(TileAt(map, point))) continue;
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

    /// <summary>保持刃根很短，刃背先露厚，随后随出手向后方打开并压低亮边。</summary>
    /// <param name="at">刃面所在的实际世界秒数。</param>
    private AbilityCapsule ShapeAt(float at) =>
        ShapeAt(root, reverse, breadth, Mathf.InverseLerp(ReleaseAt, ReleaseAt + Travel, at));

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

    /// <summary>地块须存在且在本次施放的世界许可内。</summary>
    /// <param name="tile">实际碰到或途经的地块。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
}
