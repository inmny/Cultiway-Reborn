using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class RockPalmCast
{
    /// <summary>掌根向后收，前面较宽，近侧沿拇指根外凸。碰撞和绘制共用这一圈棱角。</summary>
    internal static readonly Vector2[] Outline =
    [
        new(-1f, -.50f), new(-.32f, -1f), new(.36f, -.96f), new(.89f, -.64f),
        new(1f, .05f), new(.89f, .70f), new(.39f, .94f), new(-.68f, .72f)
    ];

    internal static AbilityCapsule ShapeAt(Vector3 foot, Vector2 forward, float halfLength, float width, float form)
    {
        Vector2 side = new(-forward.y, forward.x);
        float thickness = Mathf.Lerp(.035f, .26f, form);
        Vector3 centre = foot + Vector3.forward * thickness;
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, (Vector3)forward * (halfLength * Mathf.Lerp(.32f, 1f, form)));
        frame.SetColumn(1, Vector3.forward * thickness);
        frame.SetColumn(2, (Vector3)side * Mathf.Lerp(.14f, .76f * width, form));
        frame.SetColumn(3, new Vector4(centre.x, centre.y, centre.z, 1f));
        return new AbilityCapsule(0, centre, centre, 0f, null, prism: new AbilityPrism(Outline, frame));
    }

    internal static bool FindBody(MapBox map, ConstructionWorldScope scope, in AbilityCapsule from,
        in AbilityCapsule to, Bounds bounds, in AbilityCapsule before, in AbilityCapsule after, out float at,
        out Vector3 touch)
    {
        at = 0f;
        touch = default;
        if (!bounds.Intersects(AbilityContactIndex.Swept(before, after)) ||
            !AbilityPairSweep.Find(from, to, before, after, out at, out touch, out _)) return false;
        WorldTile ground = TileAt(map, Vector3.Lerp(before.A, after.A, at));
        return Allowed(scope, ground) && OpenGround(ground);
    }

    /// <summary>扫过真正的原版实格和共用屏障，保留第一处挡住石掌的表面。</summary>
    /// <param name="from">石掌起态。</param>
    /// <param name="to">石掌末态。</param>
    /// <param name="bounds">整段扫过的空间。</param>
    /// <param name="point">实际挡面的接触位置。</param>
    /// <param name="tile">挡路的地图格。独立屏障无地图格。</param>
    /// <param name="hard">墙或屏障会崩掉几片石角。</param>
    internal static float FirstWall(MapBox map, ConstructionWorldScope scope, Kingdom kingdom, long sourceId,
        in AbilityCapsule from, in AbilityCapsule to, Bounds bounds, bool airborne,
        out Vector3 point, out WorldTile tile, out bool hard)
    {
        float closest = float.PositiveInfinity;
        point = default;
        tile = null;
        hard = false;
        Vector3 low = bounds.min, high = bounds.max;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile candidate = map.GetTile(column, row);
            bool allowed = Allowed(scope, candidate);
            if (allowed && OpenGround(candidate)) continue;

            Vector3 centre = new(column + .5f, row + .5f, bounds.center.z);
            float depth = bounds.extents.z + .01f;
            if (airborne && allowed)
            {
                centre.z = depth = IsSolid(candidate) ? .675f : .015f;
                if (low.z > centre.z + depth) continue;
            }
            var wall = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, depth));
            if (!AbilityPairSweep.Find(from, to, wall, wall, out float at, out Vector3 touch, out _) ||
                at >= closest) continue;
            closest = at;
            point = touch;
            point.x = Mathf.Clamp(point.x, column, column + 1f);
            point.y = Mathf.Clamp(point.y, row, row + 1f);
            tile = candidate;
            hard = IsSolid(tile);
        }

        if (ConstructedAbilityService.TryClipCrossBlades(from, to, kingdom, sourceId,
                out float barrierAt, out Vector3 barrierPoint) && barrierAt < closest)
        {
            closest = barrierAt;
            point = barrierPoint;
            tile = null;
            hard = true;
        }
        return closest;
    }

    /// <summary>从原版坐标取得真实地图格。</summary>
    /// <param name="map">本次的地图。</param>
    /// <param name="point">要检查的脚点或指定点。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>检查该地图格是否存在且属于本次任务许可。</summary>
    /// <param name="order">施放请求。</param>
    /// <param name="tile">要经过的地图格。</param>
    private static bool Allows(in ActiveAbilityTarget order, WorldTile tile) => Allowed(order.WorldScope, tile);

    private static bool Allowed(ConstructionWorldScope scope, WorldTile tile) =>
        tile != null && scope?.Allows(AbilityId, tile) != false;

    /// <summary>检查是否为能截住石体的实地形、墙或建筑。</summary>
    /// <param name="tile">要检查的地图格。</param>
    private static bool IsSolid(WorldTile tile) =>
        tile?.Type is { block: true } or { wall: true } or { mountains: true } ||
        tile?.top_type is { block: true } or { wall: true } || tile?.building?.isAlive() == true;

    /// <summary>石体只沿有支撑的实地滑行。</summary>
    /// <param name="tile">要经过的地图格。</param>
    private static bool OpenGround(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, lava: false } && !IsSolid(tile);
}
