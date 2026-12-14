using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让同一块厚冰和原版人物、墙格在一条时间线上求首个触点。</summary>
internal static partial class IceMalletCast
{
    /// <summary>沿出手和横向两轴排列的不规则凸轮廓，供结算及画面共用。</summary>
    internal static readonly Vector2[] Outline =
    [
        new(-1f, -.51f), new(-.59f, -.90f), new(.43f, -1f), new(.95f, -.58f),
        new(1f, .45f), new(.60f, .85f), new(-.50f, 1f), new(-.94f, .52f)
    ];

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
            if (map != null && (map.units.get(body.Id) is not { } actor || !IsGrounded(actor))) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule before = previous.At(current, frameStart), after = previous.At(current, frameEnd);
            if (!bounds.Intersects(AbilityContactIndex.Swept(before, after)) ||
                !AbilityPairSweep.FindWithin(first, last, before, after, 0f, 1f, limit,
                    out float at, out Vector3 touch, out _) ||
                at > closest || at == closest && body.Id >= target) continue;

            AbilityCapsule touched = before.At(after, at);
            Vector2 feet = touched.A;
            WorldTile tile = map != null ? TileAt(map, feet) : null;
            if (touched.A.z - touched.Radius > GroundTolerance || Vector2.Dot(feet - foot, forward) <= 0f ||
                map != null && (!Allows(tile, scope) || !OpenGround(tile))) continue;
            closest = at;
            target = body.Id;
            point = touch;
        }

        return target;
    }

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
