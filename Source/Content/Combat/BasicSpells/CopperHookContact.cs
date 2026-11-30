using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class CopperHookCast
{
    /// <summary>附近敌人的当前身体与上帧位置，用来检查交错移动。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>保留前一拍边界，再采集本拍真实人物的位置和体高。</summary>
    private void CaptureBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
        CombatTargeting.CaptureBodies(foot, anchor.HasValue ? flightDistance + .5f : Range, enemies, shared ?? excluded, bodies);
    }

    /// <summary>同一段里比较墙面和移动人物的首触。墙面同刻优先，钩扣后立即结束去程。</summary>
    /// <param name="elapsed">本帧世界秒数。</param>
    private void Sweep(float elapsed)
    {
        float start = Mathf.Max(time, Windup), end = Mathf.Min(elapsed, reachAt);
        Vector3 next = AtHeight(foot + forward * ((end - Windup) * FlightSpeed), HookHeight);
        var before = new AbilityCapsule(0, head, head, radius, null);
        var after = new AbilityCapsule(0, next, next, radius, null);
        float startFrame = Mathf.InverseLerp(time, elapsed, start), endFrame = Mathf.InverseLerp(time, elapsed, end);
        HookContact hit = FirstContact(Map, order.WorldScope, AbilityId, before, after, bodies, previousBodies,
            startFrame, endFrame);
        if (hit.Kind == Ending.Flying && end < reachAt)
        {
            head = next;
            return;
        }

        stoppedAt = elapsed;
        returnAt = elapsed;
        if (hit.Kind == Ending.Caught)
        {
            ending = Ending.Caught;
            returnAt = -1f;
            head = caughtHead = Vector3.Lerp(head, next, hit.Fraction);
            impact = hit.Point;
            caught = hit.Target;
            shared?.Add(caught.id);
            caughtData = caught.data;
            caughtFoot = caught.current_position;
            Report("铜钩勾扣", impact, Mathf.Lerp(start, end, hit.Fraction), forward, caught.id,
                kind: EffectEventKind.Contact, height: impact.z);
        }
        else if (hit.Kind == Ending.Wall)
        {
            ending = Ending.Wall;
            head = Vector3.Lerp(head, next, hit.Fraction);
            impact = hit.Point;
            Report(IsWall(hit.Tile) ? "铜钩撞墙" : "铜钩到地界", impact,
                Mathf.Lerp(start, end, hit.Fraction), forward, hit.Tile?.tile_id ?? 0,
                kind: EffectEventKind.Clash, height: impact.z);
        }
        else
        {
            ending = Ending.Empty;
            head = next;
            Report("铜钩落空", head, end, forward, kind: EffectEventKind.Recovering, height: head.z);
        }
    }

    /// <summary>实墙、地界或人物首次接触的位置及先后。</summary>
    /// <param name="kind">首触种类，仍在飞行表示没有碰到。</param>
    /// <param name="fraction">触点之前走过的本段比例。</param>
    /// <param name="point">实际表面触点。</param>
    /// <param name="target">被扣中的人物。</param>
    /// <param name="tile">挡住钩头的地块。</param>
    internal readonly struct HookContact(Ending kind, float fraction, Vector3 point, Actor target, WorldTile tile)
    {
        internal readonly Ending Kind = kind;
        internal readonly float Fraction = fraction;
        internal readonly Vector3 Point = point;
        internal readonly Actor Target = target;
        internal readonly WorldTile Tile = tile;
    }

    /// <summary>比较墙面和移动人物的首触。墙面同刻优先，人物同刻按编号取最先。</summary>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="scope">本次施放的地块许可。</param>
    /// <param name="ability">核对许可用的施放编号。</param>
    /// <param name="before">钩头在本段起点的形状。</param>
    /// <param name="after">钩头在本段终点的形状。</param>
    /// <param name="bodies">这一拍采集的人物身体。</param>
    /// <param name="previous">上一拍采集的人物身体。</param>
    /// <param name="startFrame">本段起点在人物两拍之间的比例。</param>
    /// <param name="endFrame">本段终点在人物两拍之间的比例。</param>
    /// <param name="checkWalls">是否检查实墙和地界。</param>
    internal static HookContact FirstContact(MapBox map, ConstructionWorldScope scope, string ability,
        in AbilityCapsule before, in AbilityCapsule after, List<CombatTargeting.TargetBody> bodies,
        Dictionary<long, AbilityCapsule> previous, float startFrame = 0f, float endFrame = 1f, bool checkWalls = true)
    {
        Bounds swept = AbilityContactIndex.Swept(before, after);
        WorldTile wall = null;
        Vector3 touch = default;
        float wallAt = checkWalls
            ? FirstWall(map, scope, ability, before, after, swept, out wall, out touch)
            : float.PositiveInfinity;
        float first = 1f;
        Actor victim = null;
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previous.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
            AbilityCapsule from = prior.At(current, startFrame), to = prior.At(current, endFrame);
            if (!swept.Intersects(AbilityContactIndex.Swept(from, to))) continue;

            Actor actor = map.units.get(body.Id);
            if (actor == null || !Grounded(map, actor) || !Allowed(TileAt(map, actor.current_position), scope, ability) ||
                !AbilityPairSweep.FindWithin(before, after, from, to, 0f, first, wallAt,
                    out float fraction, out Vector3 point, out _) ||
                fraction == first && victim != null && body.Id >= victim.id ||
                Mathf.Lerp(from.A.z - from.Radius, to.A.z - to.Radius, fraction) > .0001f) continue;
            first = fraction;
            victim = actor;
            touch = point;
        }

        if (victim != null) return new HookContact(Ending.Caught, first, touch, victim, null);
        return wallAt <= 1f ? new HookContact(Ending.Wall, wallAt, touch, null, wall) : default;
    }

    /// <summary>扫过钩头覆盖的真实墙格与任务边界。铜钩能掠过水面，水岸只影响脚下的拉动。</summary>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="scope">本次施放的地块许可。</param>
    /// <param name="ability">核对许可用的施放编号。</param>
    /// <param name="before">钩头在本段前一拍的形状。</param>
    /// <param name="after">钩头在本段末尾的形状。</param>
    /// <param name="swept">两拍之间覆盖的空间。</param>
    /// <param name="wall">首个挡格。</param>
    /// <param name="point">挡格表面的真实触点。</param>
    private static float FirstWall(MapBox map, ConstructionWorldScope scope, string ability,
        in AbilityCapsule before, in AbilityCapsule after, Bounds swept,
        out WorldTile wall, out Vector3 point)
    {
        wall = null;
        point = default;
        float first = float.PositiveInfinity;
        Vector3 low = swept.min, high = swept.max;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool allowed = Allowed(tile, scope, ability);
            if (allowed && !IsWall(tile)) continue;

            float height = allowed ? HookHeight : Mathf.Max(HookHeight, high.z * .5f);
            Vector3 centre = new(column + .5f, row + .5f, height);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, height));
            if (!AbilityPairSweep.Find(before, after, cell, cell, out float at, out _, out _) || at >= first) continue;
            first = at;
            wall = tile;
            AbilityBoxContact.Distance(before, after, cell, cell, at, out _, out point);
        }
        return first;
    }

    /// <summary>借用共用步法逐格检查反向路径，受阻时只提交岸边或墙前的那一小段。</summary>
    /// <param name="actor">被扣中的原人物。</param>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="start">开始拽动时的真实脚点。</param>
    /// <param name="forward">发钩方向，人物沿反方向移动。</param>
    /// <param name="requested">畅通时可走的最大距离。</param>
    /// <param name="scope">本次施放的地块许可。</param>
    /// <param name="ability">核对许可用的施放编号。</param>
    internal static float OpenPullDistance(Actor actor, MapBox map, Vector2 start, Vector2 forward, float requested,
        ConstructionWorldScope scope, string ability)
    {
        bool Open(float distance) =>
            WindStepCast.GroundStepPathIsOpen(actor, map, start, start - forward * distance, scope, ability);

        if (Open(requested)) return requested;
        float open = 0f, blocked = requested;
        for (int step = 0; step < 8; step++)
        {
            float middle = (open + blocked) * .5f;
            if (Open(middle)) open = middle;
            else blocked = middle;
        }
        return Mathf.Max(0f, open - StopGap);
    }

    /// <summary>开始拉动前再次确认敌我、站稳状态和脚下许可。</summary>
    /// <param name="actor">被扣中的原人物。</param>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="enemies">本次施放的敌我条件。</param>
    /// <param name="scope">本次施放的地块许可。</param>
    /// <param name="ability">核对许可用的施放编号。</param>
    internal static bool CanPull(Actor actor, MapBox map, CombatTargeting.CastEnemies enemies,
        ConstructionWorldScope scope, string ability) =>
        enemies.Matches(actor) && Grounded(map, actor) && !actor.under_forces && !ConstructedActorImpulse.Owns(actor) &&
        !actor.isImmovable() && actor.asset.can_be_moved_by_powers &&
        !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance) &&
        Allowed(TileAt(map, actor.current_position), scope, ability);

    /// <summary>只扣到脚踩原版实地的人物。空中、船中和水中人物直接掠过。</summary>
    /// <param name="map">施放所属的原版地图。</param>
    /// <param name="actor">本拍候选人物。</param>
    internal static bool Grounded(MapBox map, Actor actor) =>
        actor.position_height <= .0001f && !actor.isInAir() && !actor.isInsideSomething() &&
        !actor.asset.is_boat && !actor.mustAvoidGround() &&
        TileAt(map, actor.current_position) is { Type: { ground: true, liquid: false, lava: false } } tile &&
        !IsWall(tile);

    /// <summary>查询原版实心地块的阻挡属性。</summary>
    /// <param name="tile">实际格子。</param>
    private static bool IsWall(WorldTile tile) =>
        tile?.Type is { block: true } or { wall: true } or { mountains: true } ||
        tile?.top_type is { block: true } or { wall: true };

    /// <summary>查询这个点下的原版格子。</summary>
    /// <param name="map">本次施法所在地图。</param>
    /// <param name="point">原版平面坐标。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>核对格子存在且在本次施放范围许可内。</summary>
    /// <param name="tile">实际格子。</param>
    /// <param name="target">本次请求的许可。</param>
    private static bool Allowed(WorldTile tile, in ActiveAbilityTarget target) =>
        Allowed(tile, target.WorldScope, AbilityId);

    /// <summary>按实际施放编号检查地图上的格子。</summary>
    /// <param name="tile">实际格子。</param>
    /// <param name="scope">本次施放的地块许可。</param>
    /// <param name="ability">核对许可用的施放编号。</param>
    private static bool Allowed(WorldTile tile, ConstructionWorldScope scope, string ability) =>
        tile != null && scope?.Allows(ability, tile) != false;

    /// <summary>把平面位置放到实际离地高度，供碰撞与画法共用。</summary>
    /// <param name="point">平面位置。</param>
    /// <param name="height">离地高度。</param>
    internal static Vector3 AtHeight(Vector2 point, float height) => new(point.x, point.y, height);
}
