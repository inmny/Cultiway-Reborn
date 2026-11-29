using System.Collections.Generic;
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
        Bounds swept = AbilityContactIndex.Swept(before, after);
        float wallAt = FirstWall(before, after, swept, out WorldTile wall, out Vector3 touch);
        float first = 1f;
        Actor victim = null;
        float startFrame = Mathf.InverseLerp(time, elapsed, start), endFrame = Mathf.InverseLerp(time, elapsed, end);

        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
            AbilityCapsule from = prior.At(current, startFrame), to = prior.At(current, endFrame);
            if (!swept.Intersects(AbilityContactIndex.Swept(from, to))) continue;

            Actor actor = Map.units.get(body.Id);
            if (actor == null || !Grounded(Map, actor) || !Allowed(TileAt(Map, actor.current_position), order) ||
                !AbilityPairSweep.FindWithin(before, after, from, to, 0f, first, wallAt,
                    out float fraction, out Vector3 point, out _) ||
                fraction == first && victim != null && body.Id >= victim.id ||
                Mathf.Lerp(from.A.z - from.Radius, to.A.z - to.Radius, fraction) > .0001f) continue;
            first = fraction;
            victim = actor;
            touch = point;
        }

        if (victim == null && wallAt > 1f && end < reachAt)
        {
            head = next;
            return;
        }

        stoppedAt = elapsed;
        returnAt = elapsed;
        if (victim != null)
        {
            ending = Ending.Caught;
            returnAt = -1f;
            head = caughtHead = Vector3.Lerp(head, next, first);
            impact = touch;
            caught = victim;
            shared?.Add(victim.id);
            caughtData = victim.data;
            caughtFoot = victim.current_position;
            Report("铜钩勾扣", impact, Mathf.Lerp(start, end, first), forward, victim.id,
                kind: EffectEventKind.Contact, height: impact.z);
        }
        else if (wallAt <= 1f)
        {
            ending = Ending.Wall;
            head = Vector3.Lerp(head, next, wallAt);
            impact = touch;
            Report(IsWall(wall) ? "铜钩撞墙" : "铜钩到地界", impact, Mathf.Lerp(start, end, wallAt), forward,
                wall?.tile_id ?? 0, kind: EffectEventKind.Clash, height: impact.z);
        }
        else
        {
            ending = Ending.Empty;
            head = next;
            Report("铜钩落空", head, end, forward, kind: EffectEventKind.Recovering, height: head.z);
        }
    }

    /// <summary>扫过钩头覆盖的真实墙格与任务边界。铜钩能掠过水面，水岸只影响脚下的拉动。</summary>
    /// <param name="before">钩头在本段前一拍的形状。</param>
    /// <param name="after">钩头在本段末尾的形状。</param>
    /// <param name="swept">两拍之间覆盖的空间。</param>
    /// <param name="wall">首个挡格。</param>
    /// <param name="point">挡格表面的真实触点。</param>
    private float FirstWall(in AbilityCapsule before, in AbilityCapsule after, Bounds swept,
        out WorldTile wall, out Vector3 point)
    {
        wall = null;
        point = default;
        float first = float.PositiveInfinity;
        Vector3 low = swept.min, high = swept.max;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = Map.GetTile(column, row);
            if (Allowed(tile, order) && !IsWall(tile)) continue;

            Vector3 centre = new(column + .5f, row + .5f, HookHeight);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, HookHeight));
            if (!AbilityPairSweep.Find(before, after, cell, cell, out float at, out _, out _) || at >= first) continue;
            first = at;
            wall = tile;
            AbilityBoxContact.Distance(before, after, cell, cell, at, out _, out point);
        }
        return first;
    }

    /// <summary>借用共用步法逐格检查反向路径，受阻时只提交岸边或墙前的那一小段。</summary>
    /// <param name="actor">被扣中的原人物。</param>
    /// <param name="start">开始拽动时的真实脚点。</param>
    /// <param name="requested">畅通时可走的最大距离。</param>
    private float OpenPullDistance(Actor actor, Vector2 start, float requested)
    {
        bool Open(float distance) =>
            WindStepCast.GroundStepPathIsOpen(actor, Map, start, start - forward * distance, order.WorldScope, AbilityId);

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

    /// <summary>只扣到脚踩原版实地的人物。空中、船中和水中人物直接掠过。</summary>
    /// <param name="map">施放所属的原版地图。</param>
    /// <param name="actor">本拍候选人物。</param>
    private static bool Grounded(MapBox map, Actor actor) =>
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
        tile != null && target.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>把平面位置放到实际离地高度，供碰撞与画法共用。</summary>
    /// <param name="point">平面位置。</param>
    /// <param name="height">离地高度。</param>
    private static Vector3 AtHeight(Vector2 point, float height) => new(point.x, point.y, height);
}
