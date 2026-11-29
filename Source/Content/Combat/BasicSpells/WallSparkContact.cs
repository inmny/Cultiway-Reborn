using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用共用扫掠找到击铜行程上的第一处挡面，保留原版墙格和实际表面。</summary>
internal static class WallSparkContact
{
    /// <summary>沿行程的接触比例、实际表面、向外方向及挡住雷头的原版格。</summary>
    /// <param name="fraction">在本次扫掠内的接触进度。</param>
    /// <param name="point">实际挡面上的位置与离地高度。</param>
    /// <param name="away">朝向来路的表面方向。</param>
    /// <param name="tile">原版挡格，屏障或地图外为空。</param>
    internal readonly struct Stop(float fraction, Vector3 point, Vector2 away, WorldTile tile)
    {
        /// <summary>接触进度。</summary>
        internal readonly float Fraction = fraction;
        /// <summary>实际挡面的位置和高度。</summary>
        internal readonly Vector3 Point = point;
        /// <summary>挡面朝外方向。</summary>
        internal readonly Vector2 Away = away;
        /// <summary>实际挡格。</summary>
        internal readonly WorldTile Tile = tile;
    }

    /// <summary>读取原版地图中覆盖这个坐标的一格。</summary>
    /// <param name="map">本次施放的地图。</param>
    /// <param name="point">地面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>只认原版铁墙的实际类型对象。</summary>
    /// <param name="tile">当前格子。</param>
    internal static bool IsIron(WorldTile tile) =>
        TopTileLibrary.wall_iron != null && tile?.top_type == TopTileLibrary.wall_iron;

    /// <summary>确认人物脚下确实是可站立的地面。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="actor">需要核对脚位的人物。</param>
    internal static bool IsGrounded(MapBox map, Actor actor) =>
        !actor.isInAir() && actor.position_height <= .03f && !actor.asset.is_boat && !actor.isInsideSomething() &&
        TileAt(map, actor.current_position) is { Type: { ground: true, liquid: false, lava: false } } tile &&
        !Blocks(tile);

    /// <summary>先找实际挡格，再和共用的敌方屏障比较。触点相同时优先其他障碍。</summary>
    /// <param name="map">本次施放的地图。</param>
    /// <param name="from">雷头本段的起点。</param>
    /// <param name="to">雷头本段的预计终点。</param>
    /// <param name="radius">雷头半径，检查地面短闪时用零。</param>
    /// <param name="selected">原先点选的铁墙格。</param>
    /// <param name="scope">本次可用的世界范围。</param>
    /// <param name="kingdom">本次攻击阵营。</param>
    /// <param name="source">施术者编号。</param>
    internal static Stop First(MapBox map, Vector3 from, Vector3 to, float radius, WorldTile selected,
        ConstructionWorldScope scope, Kingdom kingdom, long source)
    {
        var first = new AbilityCapsule(0, from, from, radius, null);
        var last = new AbilityCapsule(0, to, to, radius, null);
        Bounds area = AbilityContactIndex.Swept(first, last);
        Vector3 low = area.min, high = area.max;
        Vector2 fallback = ((Vector2)(from - to)).normalized;
        Stop nearest = new(float.PositiveInfinity, default, default, null);
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (!Blocks(tile) && scope?.Allows(WallSparkCast.AbilityId, tile) != false) continue;

            Vector3 centre = new(column + .5f, row + .5f, from.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) ||
                fraction > nearest.Fraction + .00001f ||
                fraction >= nearest.Fraction - .00001f && (tile == selected || nearest.Tile != selected)) continue;

            AbilityBoxContact.Distance(first, last, cell, cell, fraction, out Vector3 head, out Vector3 surface);
            Vector2 away = (Vector2)(head - surface);
            nearest = new Stop(fraction, surface, away.sqrMagnitude > 1e-8f ? away.normalized : fallback, tile);
        }

        if (ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, source,
                out float barrier, out Vector3 point) && barrier <= nearest.Fraction + .00001f)
            return new Stop(barrier, point, fallback, null);
        return nearest;
    }

    /// <summary>读取原版墙和实心地块的挡路属性。</summary>
    /// <param name="tile">实际经过的原版格。</param>
    private static bool Blocks(WorldTile tile) =>
        tile == null || tile.Type is { wall: true } or { block: true } or { mountains: true } ||
        tile.top_type is { wall: true } or { block: true };
}
