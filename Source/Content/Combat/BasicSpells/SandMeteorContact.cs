using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从同一段斜线取首次真实挡面或地面接触。</summary>
internal sealed partial class SandMeteorCast
{
    /// <summary>区分开放地面、墙、非实地和世界边界。</summary>
    internal enum Surface { Ground, Wall, Loose, Boundary }

    /// <summary>斜落本步内最早碰到的位置及朝向。</summary>
    /// <param name="fraction">触点所在的段内比例。</param><param name="point">实际表面点。</param>
    /// <param name="normal">从挡面指向砂团的方向。</param><param name="kind">触面种类。</param>
    internal readonly struct Contact(float fraction, Vector3 point, Vector3 normal, Surface kind)
    {
        /// <summary>触点在段内所处的比例。</summary>
        internal readonly float Fraction = fraction;

        /// <summary>触面的真实位置及朝向砂团的法线。</summary>
        internal readonly Vector3 Point = point, Normal = normal;

        /// <summary>触面的种类。</summary>
        internal readonly Surface Kind = kind;
    }

    /// <summary>起伏地表使用两端相连的紧实轮廓。</summary>
    private BodySurfaceMesh groundShape;

    /// <summary>比较地表和墙面并锁定第一次触点。只有开阔实地会形成冲砂。</summary>
    /// <param name="start">本步开始时点。</param>
    /// <param name="end">本步结束时点。</param>
    private void Sweep(float start, float end)
    {
        Vector3 from = FrontAt(start), to = FrontAt(end);
        var first = new AbilityCapsule(0, from, from + rear, BodyRadius, null);
        var last = new AbilityCapsule(0, to, to + rear, BodyRadius, null);
        Contact hit = FirstContact(Map, order.WorldScope, AbilityId, terrain, rear, first, last, groundShape);
        if (hit.Fraction > 1f) return;

        impact = hit;
        impactAt = TimeAt(Mathf.Lerp(TravelAt(start), TravelAt(end), hit.Fraction));
        if (hit.Kind == Surface.Ground)
        {
            Note("陨砂触地", hit.Point, impactAt, EffectEventKind.Active, Radius);
            Land();
            return;
        }
        Note(hit.Kind switch
        {
            Surface.Wall => "陨砂撞墙",
            Surface.Loose => "陨砂落散",
            _ => "陨砂遇边"
        }, hit.Point, impactAt, hit.Kind == Surface.Loose ? EffectEventKind.Contact : EffectEventKind.Clash);
    }

    internal static Contact FirstContact(MapBox map, ConstructionWorldScope scope, string ability, AbilityHeightField terrain,
        Vector3 rear, in AbilityCapsule first, in AbilityCapsule last, BodySurfaceMesh shape = null)
    {
        Contact hit = FindBlock(map, scope, ability, terrain, rear, first, last, false);
        if (!FindGround(terrain, rear, first, last, shape, out BodySurfaceHit floor) || floor.Fraction >= hit.Fraction)
            return hit;
        WorldTile tile = TileAt(map, floor.Point);
        Surface kind = !Allows(scope, ability, tile) ? Surface.Boundary : IsWall(tile) ? Surface.Wall :
            IsOpenGround(tile) ? Surface.Ground : Surface.Loose;
        return new Contact(floor.Fraction, floor.Point, floor.Normal, kind);
    }

    /// <summary>空中按实墙宽高取首个挡面，贴地只检查有没有拦路的格子。</summary>
    /// <param name="first">本步开始的砂团或地面点。</param><param name="last">本步结束的砂团或地面点。</param>
    /// <param name="alongGround">是否只查平面通路。</param>
    private static Contact FindBlock(MapBox map, ConstructionWorldScope scope, string ability, AbilityHeightField terrain,
        Vector3 rear, in AbilityCapsule first, in AbilityCapsule last, bool alongGround)
    {
        Bounds bounds = AbilityContactIndex.Swept(first, last);
        Vector3 min = bounds.min, max = bounds.max;
        var nearest = new Contact(float.PositiveInfinity, default, default, Surface.Boundary);
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool allowed = Allows(scope, ability, tile);
            bool wall = allowed && IsWall(tile);
            if (allowed && !wall && (!alongGround || IsOpenGround(tile))) continue;

            Vector2 cell = new(column + .5f, row + .5f);
            float low = min.z - 1f, high = max.z + 1f;
            if (wall && !alongGround)
            {
                Vector2? heights = tile.top_type?.wall == true ? ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                low = heights?.x ?? GroundAt(terrain, cell);
                high = heights?.y ?? low + Mathf.Max(tile.Type.block_height, tile.top_type?.block_height ?? 0f);
                if (high < min.z || low > max.z) continue;
            }

            Vector3 centre = new(cell.x, cell.y, (low + high) * .5f);
            Vector3 half = new(.5f, .5f, (high - low) * .5f);
            var box = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: half);
            if (!AbilityPairSweep.Find(first, last, box, box, out float fraction, out _, out Vector3 toward) ||
                fraction >= nearest.Fraction) continue;

            if (alongGround) return new Contact(fraction, default, default, Surface.Boundary);
            float gap = AbilityBoxContact.Distance(first, last, box, box, fraction, out Vector3 axis, out Vector3 point);
            if (fraction == 0f && gap >= -BodySurfaceSweep.Tolerance && Vector3.Dot(last.A - first.A, toward) < 0f) continue;
            Vector3 normal = (axis - point).normalized;
            if (normal == Vector3.zero) point = EntryFace(axis, centre, half, rear, out normal);
            nearest = new Contact(fraction, point, normal, wall ? Surface.Wall : Surface.Boundary);
        }
        return nearest;
    }

    /// <summary>砂团起坠时已压进墙体，沿来路取它进入的真实墙面。</summary>
    /// <param name="point">墙内的砂轴点。</param><param name="centre">墙格的空间中心。</param>
    /// <param name="half">墙格的半宽和半高。</param><param name="normal">实际墙面法线。</param>
    private static Vector3 EntryFace(Vector3 point, Vector3 centre, Vector3 half, Vector3 rear, out Vector3 normal)
    {
        float distance = float.PositiveInfinity;
        normal = Vector3.zero;
        for (int axis = 0; axis < 3; axis++)
        {
            if (Mathf.Abs(rear[axis]) < .0001f) continue;
            float side = Mathf.Sign(rear[axis]);
            float step = Mathf.Max(0f, (centre[axis] + side * half[axis] - point[axis]) / rear[axis]);
            if (step >= distance) continue;
            distance = step;
            normal = Vector3.zero;
            normal[axis] = side;
        }
        return point + rear * distance;
    }

    /// <summary>平地用砂团的实际下缘精确定位，起伏地形用共用地表扫掠。</summary>
    /// <param name="first">砂团前态。</param><param name="last">砂团后态。</param>
    /// <param name="hit">实际地面触点。</param>
    private static bool FindGround(AbilityHeightField terrain, Vector3 rear, in AbilityCapsule first,
        in AbilityCapsule last, BodySurfaceMesh shape, out BodySurfaceHit hit)
    {
        Bounds bounds = AbilityContactIndex.Swept(first, last);
        Vector3 normal = Vector3.forward;
        float offset = 0f;
        Vector3 min = bounds.min, max = bounds.max;
        if (terrain == null || terrain.Plane(Rect.MinMaxRect(min.x, min.y, max.x, max.y),
                out normal, out offset, out _, out _))
        {
            hit = default;
            Vector3 firstSupport = Vector3.Dot(first.B - first.A, normal) < 0f ? first.B : first.A;
            Vector3 lastSupport = Vector3.Dot(last.B - last.A, normal) < 0f ? last.B : last.A;
            float before = Vector3.Dot(normal, firstSupport) - offset - first.Radius * normal.magnitude;
            float after = Vector3.Dot(normal, lastSupport) - offset - last.Radius * normal.magnitude;
            if (after > BodySurfaceSweep.Tolerance || after >= before) return false;
            float fraction = Mathf.Clamp01(before / (before - after));
            normal.Normalize();
            Vector3 point = Vector3.Lerp(firstSupport, lastSupport, fraction) -
                normal * Mathf.Lerp(first.Radius, last.Radius, fraction);
            point.z = GroundAt(terrain, point);
            hit = new BodySurfaceHit(fraction, point, normal, "GroundContact");
            return true;
        }
        var from = new BodySurfaceTransform(Vector3.zero, first.A, Quaternion.identity);
        var to = new BodySurfaceTransform(Vector3.zero, last.A, Quaternion.identity);
        return BodySurfaceSweep.Find(shape ?? BuildGroundShape(rear, last.Radius), from, to, terrain,
            Array.Empty<BodySurfaceObstacle>(), out hit);
    }

    /// <summary>用两端贴合砂团短边的小面组成起伏地表用的轮廓。</summary>
    private static BodySurfaceMesh BuildGroundShape(Vector3 rear, float radius)
    {
        Vector3 east = Vector3.right * radius, north = Vector3.up * radius;
        return new BodySurfaceMesh(
            new[]
            {
                Vector3.back * radius, east, north, -east, -north,
                rear + east, rear + north, rear - east, rear - north, rear + Vector3.forward * radius
            },
            new[]
            {
                0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4,
                1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 4, 8, 3, 8, 7, 4, 1, 5, 4, 5, 8,
                9, 5, 6, 9, 6, 7, 9, 7, 8, 9, 8, 5
            });
    }

    /// <summary>从实际落点到人物或砂屑，检查全程有没有遇到墙、边界或非实地。</summary>
    /// <param name="point">要检查的地图位置。</param>
    private bool OpenPath(Vector2 point) => OpenPath(Map, order.WorldScope, AbilityId, terrain, impact.Point, point);

    internal static bool OpenPath(MapBox map, ConstructionWorldScope scope, string ability, AbilityHeightField terrain,
        Vector3 origin, Vector2 point)
    {
        WorldTile tile = TileAt(map, point);
        if (!Allows(scope, ability, tile) || !IsOpenGround(tile)) return false;
        if (tile == TileAt(map, origin)) return true;
        Vector3 end = new(point.x, point.y, origin.z);
        var first = new AbilityCapsule(0, origin, origin, 0f, null);
        var last = new AbilityCapsule(0, end, end, 0f, null);
        return FindBlock(map, scope, ability, terrain, default, first, last, true).Fraction > 1f;
    }

    /// <summary>读取当前点的原版格子。</summary>
    /// <param name="point">地图平面坐标。</param>
    private WorldTile TileAt(Vector2 point) => TileAt(Map, point);

    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>读取共用地表高度，原版平地为零。</summary>
    /// <param name="point">地图平面坐标。</param>
    private float GroundAt(Vector2 point) => GroundAt(terrain, point);

    internal static float GroundAt(AbilityHeightField terrain, Vector2 point) => terrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>格子须存在，并满足本次任务的地块许可。</summary>
    /// <param name="tile">正在检查的原版格子。</param>
    private bool Allows(WorldTile tile) => Allows(order.WorldScope, AbilityId, tile);

    private static bool Allows(ConstructionWorldScope scope, string ability, WorldTile tile) =>
        tile != null && scope?.Allows(ability, tile) != false;

    /// <summary>从实际格子资料识别铁墙等障碍。</summary>
    /// <param name="tile">原版格子。</param>
    private static bool IsWall(WorldTile tile) =>
        tile.Type.block || tile.Type.wall || tile.top_type?.wall == true || tile.top_type?.block == true;

    /// <summary>只有开放的非液态地面能承接冲砂。</summary>
    /// <param name="tile">原版格子。</param>
    internal static bool IsOpenGround(WorldTile tile) => tile?.Type.ground == true && !tile.Type.liquid && !IsWall(tile);
}
