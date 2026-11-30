using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用共用扫掠找到击铜行程上的第一处挡面，保留原版墙格和实际表面。</summary>
internal static class WallSparkContact
{
    /// <summary>墙外回闪的基础距离、半张角和离开墙面的偏移。</summary>
    internal const float Reach = 1.35f, Outside = .008f;
    private const float HalfAngle = 46f, WallHeight = 1.35f;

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

    /// <summary>雷头从人物身前的原有高度出手。</summary>
    /// <param name="actor">手发雷头的施术者。</param>
    internal static float HandHeight(Actor actor) => Mathf.Clamp(SpatialActorPose.Height(actor) * .42f, .28f, .57f);

    /// <summary>朝墙格中心瞄准，保持所给的离地高度。</summary>
    /// <param name="point">点选在墙格内的位置。</param>
    /// <param name="height">瞄点的离地高度。</param>
    internal static Vector3 AimAt(Vector2 point, float height) =>
        new(Mathf.Floor(point.x) + .5f, Mathf.Floor(point.y) + .5f, height);

    /// <summary>用首个挡面之前的空余距离确定身前出手点。</summary>
    /// <param name="origin">原先在人物脚点上方的起点。</param>
    /// <param name="aim">这一份雷头的终点。</param>
    /// <param name="first">从原起点扫到的第一个挡面。</param>
    internal static Vector3 Lead(Vector3 origin, Vector3 aim, in Stop first) =>
        Vector3.MoveTowards(origin, aim, Mathf.Min(.32f, Vector3.Distance(origin, aim) * first.Fraction * .45f));

    /// <summary>先找实际挡格，再和共用的敌方屏障比较。触点相同时优先其他障碍。</summary>
    /// <param name="map">本次施放的地图。</param>
    /// <param name="from">雷头本段的起点。</param>
    /// <param name="to">雷头本段的预计终点。</param>
    /// <param name="radius">雷头半径，检查地面短闪时用零。</param>
    /// <param name="selected">原先点选的铁墙格。</param>
    /// <param name="scope">本次可用的世界范围。</param>
    /// <param name="kingdom">本次攻击阵营。</param>
    /// <param name="source">施术者编号。</param>
    /// <param name="ability">当前地块许可对应的能力编号。</param>
    /// <param name="useWallHeight">三维路线按原版墙高扫掠，平面路线沿用原有挡面。</param>
    internal static Stop First(MapBox map, Vector3 from, Vector3 to, float radius, WorldTile selected,
        ConstructionWorldScope scope, Kingdom kingdom, long source, string ability = WallSparkCast.AbilityId,
        bool useWallHeight = false)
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
            bool restricted = tile == null || scope?.Allows(ability, tile) == false;
            if (!Blocks(tile) && !restricted) continue;

            Vector3 centre = new(column + .5f, row + .5f, from.z);
            float halfHeight = 1f;
            if (useWallHeight)
            {
                if (restricted)
                {
                    centre.z = area.center.z;
                    halfHeight = Mathf.Max(.01f, area.extents.z);
                }
                else
                {
                    centre.z = WallHeight * .5f;
                    halfHeight = centre.z;
                }
            }
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, halfHeight));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) ||
                fraction > nearest.Fraction + .00001f ||
                fraction >= nearest.Fraction - .00001f && (tile == selected || nearest.Tile != selected)) continue;

            AbilityBoxContact.Distance(first, last, cell, cell, fraction, out Vector3 head, out Vector3 surface);
            Vector2 away = (Vector2)(head - surface);
            if (away.sqrMagnitude > 1e-8f) away.Normalize();
            else if (!useWallHeight || Mathf.Abs(head.z - surface.z) < .0001f) away = fallback;
            nearest = new Stop(fraction, surface, away, tile);
        }

        if (ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, source,
                out float barrier, out Vector3 point) && barrier <= nearest.Fraction + .00001f)
            return new Stop(barrier, point, fallback, null);
        return nearest;
    }

    /// <summary>回闪实际到达的三支端点和唯一接地敌人。</summary>
    /// <param name="middle">主枝的实际端点。</param>
    /// <param name="left">左枝的实际端点。</param>
    /// <param name="right">右枝的实际端点。</param>
    /// <param name="victim">被主枝碰到的敌人，落空时为空。</param>
    internal readonly struct Flash(Vector3 middle, Vector3 left, Vector3 right, Actor victim)
    {
        internal readonly Vector3 Middle = middle, Left = left, Right = right;
        internal readonly Actor Victim = victim;
    }

    /// <summary>沿真实墙面向外选最近的接地敌人，并裁短被挡住的回闪分支。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="stop">铁墙的实际触点和朝外方向。</param>
    /// <param name="reach">这份回闪实际能到的距离。</param>
    /// <param name="enemies">本次攻击的敌我归属。</param>
    /// <param name="allows">回闪经过的地面许可。</param>
    /// <param name="first">从墙外开始找最近的挡面。</param>
    internal static Flash TraceFlash(MapBox map, Stop stop, float reach, CombatTargeting.CastEnemies enemies,
        Func<Vector2, bool> allows, Func<Vector3, Vector3, Stop> first)
    {
        Vector2 face = stop.Point, away = stop.Away, side = new(-away.y, away.x);
        Vector2 outside = face + away * Outside;
        float minDot = Mathf.Cos(HalfAngle * Mathf.Deg2Rad);
        float nearest = float.PositiveInfinity;
        Actor victim = null;
        foreach (Actor actor in CombatTargeting.EnemiesAround(face, reach, enemies))
        {
            Vector2 offset = actor.current_position - face;
            float distance = offset.sqrMagnitude;
            if (Vector2.Dot(offset, away) <= Outside || Vector2.Dot(offset.normalized, away) < minDot ||
                distance > nearest || distance == nearest && actor.id >= victim.id ||
                !IsGrounded(map, actor) || !allows(actor.current_position) ||
                first(outside, actor.current_position).Fraction <= 1f) continue;

            nearest = distance;
            victim = actor;
        }

        return new Flash(victim == null ? Branch(away, reach * .88f) : (Vector3)victim.current_position,
            Branch(away + side * .83f, reach * .77f), Branch(away - side * .72f, reach * .58f), victim);

        Vector3 Branch(Vector2 axis, float distance)
        {
            Vector2 end = face + axis.normalized * distance;
            Stop block = first(outside, end);
            return block.Fraction <= 1f ? block.Point : (Vector3)end;
        }
    }

    /// <summary>读取原版墙和实心地块的挡路属性。</summary>
    /// <param name="tile">实际经过的原版格。</param>
    private static bool Blocks(WorldTile tile) =>
        tile == null || tile.Type is { wall: true } or { block: true } or { mountains: true } ||
        tile.top_type is { wall: true } or { block: true };
}
