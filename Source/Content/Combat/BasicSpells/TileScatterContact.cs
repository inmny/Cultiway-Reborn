using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿短弧查真实地面和挡格，地溅和画面共用触点。</summary>
internal sealed partial class TileScatterCast
{
    /// <summary>分开记录仍在飞行、实地、挡面、水和地图边界。</summary>
    internal enum Surface { None, Ground, Wall, Water, Boundary }

    /// <summary>同一次触点提供结算、碎片起点及反弹方向。</summary>
    /// <param name="at">触点的世界时点。</param>
    /// <param name="point">实际表面点。</param>
    /// <param name="normal">离开触面的方向。</param>
    /// <param name="kind">实际接触表面。</param>
    internal readonly struct Impact(float at, Vector3 point, Vector3 normal, Surface kind)
    {
        /// <summary>触点的世界时点。</summary>
        internal readonly float At = at;

        /// <summary>实际表面点及其朝外方向。</summary>
        internal readonly Vector3 Point = point, Normal = normal;

        /// <summary>实际接触表面。</summary>
        internal readonly Surface Kind = kind;
    }

    /// <summary>查短弧上最早的挡面或地面；经过计划落点的那一拍也单独取样。</summary>
    /// <param name="flight">正在飞的瓦片。</param>
    /// <param name="index">瓦片序号，供同帧实际时点排序。</param>
    /// <param name="elapsed">推进到的世界秒数。</param>
    private void Sweep(Flight flight, int index, float elapsed)
    {
        float planned = flight.ReleaseAt + flight.Duration;
        for (float start = Mathf.Max(time, flight.ReleaseAt); start < elapsed;)
        {
            float end = Mathf.Min(start + SweepStep, elapsed);
            if (start < planned) end = Mathf.Min(end, planned);
            Vector3 from = flight.At(start), to = flight.At(end);
            float fraction = FindImpact(from, to, flight.Direction, Map, terrain, Allows, out Vector3 point,
                out Vector3 normal, out Surface kind);

            if (kind != Surface.None)
            {
                float at = Mathf.Lerp(start, end, fraction);
                flight.Hit = new Impact(at, point, normal, kind);
                beats.Add((at, index, false));
                return;
            }
            start = end;
        }
    }

    internal static float FindImpact(Vector3 from, Vector3 to, Vector2 direction, MapBox map, AbilityHeightField terrain,
        Func<WorldTile, bool> allows, out Vector3 point, out Vector3 normal, out Surface kind)
    {
        float fraction = FirstBlock(from, to, direction * .14f, TileRadius, false, map, terrain, allows,
            out point, out normal, out kind);
        float before = from.z - TileRadius - HeightAt(terrain, from), after = to.z - TileRadius - HeightAt(terrain, to);
        if (after > BodySurfaceSweep.Tolerance || after >= before) return fraction;
        float ground = Mathf.Clamp01(before / (before - after));
        if (ground >= fraction) return fraction;
        point = Vector3.Lerp(from, to, ground);
        point.z = HeightAt(terrain, point);
        normal = Vector3.forward;
        WorldTile tile = TileAt(map, point);
        kind = !allows(tile) ? Surface.Boundary : IsWall(tile) ? Surface.Wall :
            IsGround(tile) ? Surface.Ground : Surface.Water;
        return ground;
    }

    /// <summary>用共用短段扫掠取首个挡格。飞行考虑实际墙高，地溅检查平面的通路。</summary>
    /// <param name="from">短段前态的中心。</param>
    /// <param name="to">短段后态的中心。</param>
    /// <param name="along">由中心到瓦片两端的轴向距离。</param>
    /// <param name="radius">瓦片的短边半径，检查地溅通路时为零。</param>
    /// <param name="planar">是否检查贴地通路。</param>
    /// <param name="point">实际挡面接触点。</param>
    /// <param name="normal">从挡面朝向来路的方向。</param>
    /// <param name="kind">找到的首个挡面种类。</param>
    private float FirstBlock(Vector3 from, Vector3 to, Vector3 along, float radius, bool planar,
        out Vector3 point, out Vector3 normal, out Surface kind) =>
        FirstBlock(from, to, along, radius, planar, Map, terrain, Allows, out point, out normal, out kind);

    internal static float FirstBlock(Vector3 from, Vector3 to, Vector3 along, float radius, bool planar,
        MapBox map, AbilityHeightField terrain, Func<WorldTile, bool> allows,
        out Vector3 point, out Vector3 normal, out Surface kind)
    {
        var first = new AbilityCapsule(0, from - along, from + along, radius, null);
        var last = new AbilityCapsule(0, to - along, to + along, radius, null);
        Bounds bounds = AbilityContactIndex.Swept(first, last);
        Vector3 min = bounds.min, max = bounds.max;
        point = normal = default;
        kind = Surface.None;
        float nearest = float.PositiveInfinity;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool allowed = allows(tile);
            bool wall = allowed && IsWall(tile);
            if (allowed && !wall && (!planar || IsGround(tile))) continue;

            Vector2 cell = new(column + .5f, row + .5f);
            float low = min.z - 1f, high = max.z + 1f;
            if (wall && !planar)
            {
                Vector2? native = tile.top_type?.wall == true
                    ? ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                low = native?.x ?? HeightAt(terrain, cell);
                high = native?.y ?? low + Mathf.Max(tile.Type.block_height, tile.top_type?.block_height ?? 0f);
                if (low > max.z || high < min.z) continue;
            }

            Vector3 centre = new(cell.x, cell.y, (low + high) * .5f);
            var box = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (high - low) * .5f));
            if (!AbilityPairSweep.Find(first, last, box, box, out float at, out _, out Vector3 toward) ||
                at >= nearest) continue;
            AbilityBoxContact.Distance(first, last, box, box, at, out _, out point);
            nearest = at;
            normal = -toward;
            kind = wall ? Surface.Wall : Surface.Boundary;
        }
        return nearest;
    }

    /// <summary>从真实触点到人物脚下或碎片落点，要求全程为允许作用的开放地面。</summary>
    /// <param name="contact">实际触地位置。</param>
    /// <param name="point">将要被地溅触及的世界位置。</param>
    private bool OnSplash(Vector3 contact, Vector2 point) => OnSplash(contact, point, Map, terrain, Allows, Radius);

    internal static bool OnSplash(Vector3 contact, Vector2 point, MapBox map, AbilityHeightField terrain,
        Func<WorldTile, bool> allows, float radius)
    {
        WorldTile tile = TileAt(map, point);
        if ((point - (Vector2)contact).sqrMagnitude > radius * radius || !allows(tile) || !IsGround(tile))
            return false;
        return FirstBlock(contact, new Vector3(point.x, point.y, contact.z), Vector3.zero, 0f, true,
            map, terrain, allows, out _, out _, out _) > 1f;
    }

    /// <summary>取世界位置所在的原版格子。</summary>
    /// <param name="point">地图平面位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) => map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>取共同地表，原版平地使用零高度。</summary>
    /// <param name="point">当前采样的地图位置。</param>
    private float GroundAt(Vector2 point) => HeightAt(terrain, point);

    private static float HeightAt(AbilityHeightField terrain, Vector2 point) => terrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>要求格子存在并处在本次任务许可内。</summary>
    /// <param name="tile">正在检查的格子。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(Definition, tile) != false;

    /// <summary>按原版格子实际属性识别铁墙等挡面。</summary>
    /// <param name="tile">已在地图上取得的格子。</param>
    private static bool IsWall(WorldTile tile) => tile.Type.block || tile.Type.wall || tile.top_type?.wall == true;

    /// <summary>只有开放的非液态地面能承接陶瓦碎片。</summary>
    /// <param name="tile">已在地图上取得的格子。</param>
    private static bool IsGround(WorldTile tile) => tile.Type.ground && !tile.Type.liquid && !IsWall(tile);
}
