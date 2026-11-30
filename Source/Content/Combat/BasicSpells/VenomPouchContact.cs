using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>求浓滴和实际地面、墙格的首次接触，并沿同一地表裁掉溅滴。</summary>
internal sealed partial class VenomPouchCast
{
    /// <summary>首次接触的表面种类，只有开放地面结算毒。</summary>
    internal enum Surface { Ground, Wall, Water, Boundary }

    /// <summary>同一步中的触点、外侧法线及表面种类。</summary>
    /// <param name="fraction">触点所在的步内比例。</param>
    /// <param name="point">真实的世界触点。</param>
    /// <param name="normal">由表面朝向浓滴的方向。</param>
    /// <param name="kind">滴心遇到的表面种类。</param>
    internal readonly struct Impact(float fraction, Vector3 point, Vector3 normal, Surface kind)
    {
        /// <summary>触点所在的步内比例。</summary>
        internal readonly float Fraction = fraction;
        /// <summary>实际触点及离开表面的方向。</summary>
        internal readonly Vector3 Point = point, Normal = normal;
        /// <summary>首次接触的表面种类。</summary>
        internal readonly Surface Kind = kind;
    }

    /// <summary>非平地上供共用地面扫掠使用的滴心轮廓。</summary>
    private static readonly BodySurfaceMesh DropShape = CreateDropShape(DropRadius);

    internal static BodySurfaceMesh CreateDropShape(float radius) => new(
        new[]
        {
            Vector3.back * radius, Vector3.forward * radius,
            Vector3.right * radius, Vector3.up * radius, Vector3.left * radius, Vector3.down * radius
        },
        new[] { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5, 1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 });

    /// <summary>当前帧确认的共用地表，原版平地为零。</summary>
    private AbilityHeightField terrain;
    /// <summary>实际触面时的外层大小，收势时按此值展开。</summary>
    private float impactLook;

    /// <summary>比较墙与地面首次接触，按实际发生的一处开始对应结算与画面。</summary>
    /// <param name="start">本小步的开始时间。</param>
    /// <param name="end">本小步的结束时间。</param>
    /// <param name="elapsed">本帧采集人物的时间。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        Vector3 from = CentreAt(start), to = CentreAt(end);
        Impact hit = FirstImpact(Map, terrain, Allows, from, to, DropRadius, DropShape);
        if (hit.Fraction > 1f) return;

        impact = hit;
        impactAt = Mathf.Lerp(start, end, hit.Fraction);
        float height = hit.Point.z - GroundAt(hit.Point);
        string phase = hit.Kind switch
        {
            Surface.Ground => "毒囊触地",
            Surface.Wall => "毒囊撞墙",
            Surface.Water => "毒囊入水",
            _ => "毒囊遇边"
        };
        bool blocked = hit.Kind is Surface.Wall or Surface.Boundary;
        Report(phase, hit.Point, impactAt, direction, kind: blocked ? EffectEventKind.Clash : EffectEventKind.Contact,
            strength: hit.Kind == Surface.Ground ? Radius : 0f, height: height);
        if (hit.Kind == Surface.Ground)
        {
            int poisoned = Splash(elapsed);
            ReportResult(SpellResultKind.GroundContact, hit.Point, direction, amount: poisoned, height: height);
        }
        if (grand != null) impactLook = appearance.At(impactAt, appearance.Seconds);
        drawing.BeginSpread(hit.Point, hit.Normal, direction, blocked, hit.Kind == Surface.Water, GroundAt, OnSplashSurface);
    }

    /// <summary>按原版格面和实际墙高查挡点。贴地溅射用同一格面检查横向遮挡。</summary>
    /// <param name="from">本段的初始滴心或溅射起点。</param>
    /// <param name="to">本段的末尾滴心或溅射目标。</param>
    /// <param name="radius">浓滴半宽，地面通路只用一条线。</param>
    /// <param name="planar">只检查贴地通路时忽略墙高。</param>
    internal static Impact FirstImpact(MapBox map, AbilityHeightField terrain, Func<WorldTile, bool> allows,
        Vector3 from, Vector3 to, float radius, BodySurfaceMesh mesh)
    {
        Impact hit = FirstBlock(map, terrain, allows, from, to, radius, planar: false);
        if (!FindGround(terrain, mesh, radius, from, to, out float fraction, out Vector3 point, out Vector3 normal) ||
            fraction >= hit.Fraction) return hit;
        WorldTile tile = TileAt(map, point);
        Surface kind = !allows(tile) ? Surface.Boundary : IsWall(tile) ? Surface.Wall :
            tile.Type.liquid ? Surface.Water : Surface.Ground;
        return new Impact(fraction, point, normal, kind);
    }

    private static Impact FirstBlock(MapBox map, AbilityHeightField terrain, Func<WorldTile, bool> allows,
        Vector3 from, Vector3 to, float radius, bool planar)
    {
        var first = new AbilityCapsule(0, from, from, radius, null);
        var last = new AbilityCapsule(0, to, to, radius, null);
        Bounds bounds = AbilityContactIndex.Swept(first, last);
        Vector3 min = bounds.min, max = bounds.max;
        var nearest = new Impact(float.PositiveInfinity, default, default, Surface.Boundary);
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool allowed = allows(tile);
            if (allowed && !IsWall(tile)) continue;

            float low = min.z - 1f, high = max.z + 1f;
            if (allowed && !planar)
            {
                Vector2? nativeHeights = tile.top_type?.wall == true
                    ? ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                low = nativeHeights?.x ?? GroundAt(terrain, new Vector2(column + .5f, row + .5f));
                high = nativeHeights?.y ?? low + Mathf.Max(tile.Type.block_height, tile.top_type?.block_height ?? 0f);
                if (low > max.z || high < min.z) continue;
            }

            Vector3 centre = new(column + .5f, row + .5f, (low + high) * .5f);
            var box = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (high - low) * .5f));
            if (!AbilityPairSweep.Find(first, last, box, box, out float at, out _, out Vector3 toward) ||
                at >= nearest.Fraction) continue;

            float separation = AbilityBoxContact.Distance(first, last, box, box, at, out _, out Vector3 surface);
            if (at == 0f && separation >= -BodySurfaceSweep.Tolerance && Vector3.Dot(to - from, toward) < 0f) continue;
            nearest = new Impact(at, surface, toward == Vector3.zero ? -(to - from).normalized : -toward,
                allowed ? Surface.Wall : Surface.Boundary);
        }
        return nearest;
    }

    /// <summary>平面精确取滴底触点，变化的地表交由共用轮廓扫掠。</summary>
    /// <param name="from">本段开始的滴心。</param>
    /// <param name="to">本段结束的滴心。</param>
    /// <param name="fraction">触地所在的段内比例。</param>
    /// <param name="point">实际地面接触点。</param>
    /// <param name="normal">地面向外的法线。</param>
    private static bool FindGround(AbilityHeightField terrain, BodySurfaceMesh mesh, float radius,
        Vector3 from, Vector3 to, out float fraction, out Vector3 point, out Vector3 normal)
    {
        fraction = 0f;
        point = default;
        normal = Vector3.forward;
        float offset = 0f;
        Vector2 min = Vector2.Min(from, to) - Vector2.one * radius;
        Vector2 max = Vector2.Max(from, to) + Vector2.one * radius;
        if (terrain == null || terrain.Plane(Rect.MinMaxRect(min.x, min.y, max.x, max.y),
                out normal, out offset, out _, out _))
        {
            float support = offset + radius * normal.magnitude;
            float before = Vector3.Dot(normal, from) - support, after = Vector3.Dot(normal, to) - support;
            if (after > BodySurfaceSweep.Tolerance || after >= before) return false;
            fraction = Mathf.Clamp01(before / (before - after));
            normal.Normalize();
            point = Vector3.Lerp(from, to, fraction) - normal * radius;
            point.z = GroundAt(terrain, point);
            return true;
        }

        var start = new BodySurfaceTransform(Vector3.zero, from, Quaternion.identity);
        var end = new BodySurfaceTransform(Vector3.zero, to, Quaternion.identity);
        if (!BodySurfaceSweep.Find(mesh, start, end, terrain, Array.Empty<BodySurfaceObstacle>(), out BodySurfaceHit hit))
            return false;
        fraction = hit.Fraction;
        point = hit.Point;
        normal = hit.Normal;
        return true;
    }

    /// <summary>实际落点到这一脚点或像素之间，须有可作用的开放地面通路。</summary>
    /// <param name="point">地图上的位置。</param>
    private bool OnSplashSurface(Vector2 point) => OnSplashSurface(Map, terrain, Allows, impact.Point, point, Radius);

    internal static bool OnSplashSurface(MapBox map, AbilityHeightField terrain, Func<WorldTile, bool> allows,
        Vector2 centre, Vector2 point, float radius)
    {
        WorldTile tile = TileAt(map, point);
        return (point - centre).sqrMagnitude <= radius * radius && allows(tile) && !tile.Type.liquid &&
            !IsWall(tile) && FirstBlock(map, terrain, allows, centre, point, 0f, planar: true).Fraction > 1f;
    }

    /// <summary>取实际位置所在的地图格。</summary>
    /// <param name="point">原版地图的平面位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>取共同地表的高度，原版俯视平面为零。</summary>
    /// <param name="point">地表采样位置。</param>
    private float GroundAt(Vector2 point) => GroundAt(terrain, point);

    internal static float GroundAt(AbilityHeightField terrain, Vector2 point) => terrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>地图外和任务许可外都不能接受本次作用。</summary>
    /// <param name="tile">要检查的地图格。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(Definition, tile) != false;

    /// <summary>按地图格的实际阻挡属性识别墙或岩面。</summary>
    /// <param name="tile">已取得的地图格。</param>
    private static bool IsWall(WorldTile tile) => tile.Type.block || tile.Type.wall || tile.top_type?.wall == true;
}
