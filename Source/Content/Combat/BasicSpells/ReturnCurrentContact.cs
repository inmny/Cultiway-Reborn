using System.Collections.Generic;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ReturnCurrentCast
{
    /// <summary>附近敌人的相邻帧真实身体，用于与回锋同时扫掠。</summary>
    private Dictionary<long, AbilityCapsule> previous = new(), current = new();

    /// <summary>复用共用的人体采样范围，保留探进路线的大体型人物。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly HashSet<long> noExclusions = new();

    /// <summary>只有亮锋先碰到的接地敌人算命中。碰墙同拍时由墙先截住。</summary>
    /// <param name="first">本段起点的亮锋。</param>
    /// <param name="last">本段预计终点的亮锋。</param>
    /// <param name="from">本段起始时点。</param>
    /// <param name="until">本段预计到达末点的时点。</param>
    /// <param name="elapsed">当前原版帧采样时点。</param>
    /// <param name="wall">挡面的实际扫掠进度。</param>
    /// <param name="target">最先碰到的人物编号。</param>
    /// <param name="touch">触人的实际扫掠进度。</param>
    /// <param name="point">碰触的人体位置与离地高度。</param>
    private bool FirstEnemy(in AbilityCapsule first, in AbilityCapsule last,
        float from, float until, float elapsed, float wall, out long target, out float touch, out Vector3 point)
        => FirstEnemy(Map, order.WorldScope, first, last, previous, current, Mathf.InverseLerp(time, elapsed, from),
            Mathf.InverseLerp(time, elapsed, until), until >= elapsed, wall, out target, out touch, out point);

    internal static bool FirstEnemy(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, Dictionary<long, AbilityCapsule> previous, Dictionary<long, AbilityCapsule> current,
        float begin, float end, bool latest, float wall, out long target, out float touch, out Vector3 point)
    {
        target = 0;
        touch = float.PositiveInfinity;
        point = default;
        Bounds reach = AbilityContactIndex.Swept(first, last);
        foreach (var pair in current)
        {
            AbilityCapsule body = pair.Value;
            bool known = previous.TryGetValue(pair.Key, out AbilityCapsule old);
            if (!known && !latest) continue;
            AbilityCapsule before = known ? old.At(body, begin) : body;
            AbilityCapsule after = known ? old.At(body, end) : body;
            AbilityCapsule sweepStart = known ? first : last;
            if (!reach.Intersects(AbilityContactIndex.Swept(before, after)) ||
                !AbilityPairSweep.Find(sweepStart, last, before, after, out float fraction, out Vector3 spot, out _)) continue;

            if (!known) fraction = 1f;
            if (fraction >= wall || fraction > touch || fraction == touch && pair.Key >= target) continue;
            Vector3 head = Vector3.Lerp(first.A, last.A, fraction);
            Vector3 foot = Vector3.Lerp(before.A, after.A, fraction);
            foot.z = head.z;
            if (!IsOpen(TileAt(map, foot), scope) || !IsOpen(TileAt(map, spot), scope) ||
                FirstWall(map, scope, new AbilityCapsule(0, head, head, 0f, null),
                    new AbilityCapsule(0, foot, foot, 0f, null), out _, out _) <= 1f) continue;

            target = pair.Key;
            touch = fraction;
            point = spot;
        }
        return target != 0;
    }

    /// <summary>采样实际站在可站地面上的敌人，排除飞行中、悬空或在载具内的对象。</summary>
    private void CaptureGrounded()
    {
        (previous, current) = (current, previous);
        CaptureGrounded(Map, order.WorldScope, origin, length, enemies, noExclusions, bodies, current);
    }

    internal static void CaptureGrounded(MapBox map, ConstructionWorldScope scope, Vector2 origin,
        float length, CombatTargeting.CastEnemies enemies, HashSet<long> noExclusions,
        List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> output)
    {
        output.Clear();
        CombatTargeting.CaptureBodies(origin, length, enemies, noExclusions, bodies);
        foreach (CombatTargeting.TargetBody body in bodies)
        {
            Actor actor = map.units.get(body.Id);
            WorldTile tile = TileAt(map, actor.current_position);
            if (actor.isInAir() || actor.position_height > .03f || actor.asset.is_boat || actor.isInsideSomething() ||
                tile?.Type is not { ground: true, liquid: false, lava: false } || !IsOpen(tile, scope)) continue;

            output[body.Id] = body.Boundary;
        }
    }

    /// <summary>用原版格的实体边界求本段第一个挡面，支持同一条线路上的两个方向。</summary>
    /// <param name="first">起点处的前沿。</param>
    /// <param name="last">预计末点处的前沿。</param>
    /// <param name="point">实际挡面的位置和高度。</param>
    /// <param name="id">原版挡格编号，地图外为零。</param>
    private float FirstWall(in AbilityCapsule first, in AbilityCapsule last, out Vector3 point, out long id)
        => FirstWall(Map, order.WorldScope, first, last, out point, out id);

    internal static float FirstWall(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, out Vector3 point, out long id)
    {
        Bounds area = AbilityContactIndex.Swept(first, last);
        Vector3 low = area.min, high = area.max;
        float earliest = float.PositiveInfinity;
        point = default;
        id = 0;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (IsOpen(tile, scope)) continue;

            Vector3 centre = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float at, out _, out _) || at >= earliest) continue;

            Vector3 head = Vector3.Lerp(first.A, last.A, at);
            Vector3 surface = new(Mathf.Clamp(head.x, column, column + 1f), Mathf.Clamp(head.y, row, row + 1f), head.z);
            if (at == 0f && Vector3.Dot(first.A - surface, last.A - first.A) > 0f) continue;

            earliest = at;
            point = surface;
            id = tile?.tile_id ?? 0;
        }
        return earliest;
    }

    /// <summary>暗线和亮锋都用同一中心，只有回锋拿它碰人。</summary>
    /// <param name="along">沿固定路线到起点的距离。</param>
    private AbilityCapsule Front(float along)
    {
        Vector3 point = Point(along);
        return new AbilityCapsule(0, point, point, Radius, null);
    }

    /// <summary>取地图位置下实际覆盖的一格。</summary>
    /// <param name="map">本次施放的原版地图。</param>
    /// <param name="point">地图上的平面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>看这一格是否是原版实心地块、墙体或超出本次世界许可。</summary>
    /// <param name="tile">实际格子，越界时为空。</param>
    internal static bool IsOpen(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { wall: false, block: false, mountains: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) &&
        scope?.Allows(AbilityId, tile) != false;

    /// <summary>墙体和地图边界同时裁去实际接触与对应像素。</summary>
    /// <param name="point">待检查的实际地图位置。</param>
    private bool OpenAt(Vector2 point) => IsOpen(TileAt(Map, point), order.WorldScope);
}
