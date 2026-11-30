using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ThunderKnockCast
{
    /// <summary>用共用选敌规则采下当前实际身体范围。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(origin, Range, enemies, excluded, bodies);

    /// <summary>保留这一帧的身体边界，供下一帧与行进中的雷面一起扫掠。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>成形短段内由小点展成雷面，随后保持全宽。</summary>
    /// <param name="at">本次施放中经过的世界秒数。</param>
    private static float FormAt(float at) => Mathf.InverseLerp(ReleaseAt, FullAt, at);

    /// <summary>前缘沿同一条水平直线移动，两翼同时展开，轴线始终同高。</summary>
    /// <param name="at">要取样的施放时点。</param>
    private AbilityCapsule FrontAt(float at)
    {
        float travel = (Mathf.Clamp(at, ReleaseAt, ReachAt) - ReleaseAt) * Speed;
        Vector2 head = origin + forward * travel;
        return FaceAt(head, forward, spread, FormAt(at));
    }

    internal static AbilityCapsule FaceAt(Vector2 head, Vector2 forward, float width, float form)
    {
        Vector3 centre = (Vector3)head + Vector3.forward * EdgeHeight;
        Vector3 wing = new Vector3(-forward.y, forward.x) * (EdgeSpan * width * form);
        return new AbilityCapsule(0, centre - wing, centre + wing, EdgeRadius * form, null);
    }

    /// <summary>在同一段内比较移动人物和阻挡面，同刻碰到时先认阻挡。</summary>
    /// <param name="from">扫掠段起点的世界秒数。</param>
    /// <param name="to">扫掠段末尾的世界秒数。</param>
    /// <param name="elapsed">本帧实际经过的时间，用来对齐人物的移动。</param>
    private void Sweep(float from, float to, float elapsed)
    {
        AbilityCapsule first = FrontAt(from), last = FrontAt(to);
        float block = FirstWall(Map, order.WorldScope, first, last, out Vector3 wall, out string phase);
        if (ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, sourceId,
                out float barrier, out Vector3 barrierPoint) && barrier < block)
        {
            block = barrier;
            wall = barrierPoint;
            phase = "叩雷屏障挡";
        }

        float frameStart = Mathf.InverseLerp(time, elapsed, from), frameEnd = Mathf.InverseLerp(time, elapsed, to);
        float cursor = 0f;
        while (stoppedAt < 0f)
        {
            float earliest = float.PositiveInfinity;
            Vector3 contact = default;
            Actor target = null;
            foreach (var body in bodies)
            {
                if (excluded.Contains(body.Id)) continue;
                AbilityCapsule current = body.Boundary;
                if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
                AbilityCapsule before = previous.At(current, frameStart), after = previous.At(current, frameEnd);
                Actor actor = Map.units.get(body.Id);
                if (!FindBody(Map, order.WorldScope, actor, first, last, before, after, cursor, block,
                        out float fraction, out Vector3 point) ||
                    fraction > earliest || fraction == earliest && body.Id >= target.id) continue;

                earliest = fraction;
                contact = point;
                target = actor;
            }

            if (target == null)
            {
                if (block <= 1f)
                    Stop(wall, Mathf.Lerp(from, to, block), elapsed, ThunderKnockDrawing.Ending.Blocked, phase, EffectEventKind.Clash);
                break;
            }

            Strike(target, contact, Mathf.Lerp(from, to, earliest), elapsed);
            cursor = earliest;
        }
    }

    internal static bool FindBody(MapBox map, ConstructionWorldScope scope, Actor actor, in AbilityCapsule first,
        in AbilityCapsule last, in AbilityCapsule before, in AbilityCapsule after, float cursor, float block,
        out float fraction, out Vector3 point)
    {
        fraction = 0f;
        point = default;
        if (actor == null || !IsGrounded(actor) || !AbilityPairSweep.FindWithin(first, last, before, after, cursor,
                1f, block, out fraction, out point, out _)) return false;
        AbilityCapsule touched = before.At(after, fraction);
        return touched.A.z - touched.Radius <= FootTolerance && OpenAt(map, scope, touched.A) &&
               OpenAt(map, scope, point) &&
               FirstWall(map, scope, GroundPoint(point), GroundPoint(touched.A), out _, out _) > 1f;
    }

    /// <summary>用已有的胶囊和方格求交，在第一个确实挡路的格子面上取触点。</summary>
    /// <param name="first">雷面当前这段的前态。</param>
    /// <param name="last">雷面当前这段的后态。</param>
    /// <param name="point">最早接触的格面或格角坐标。</param>
    /// <param name="phase">原版墙面或地面边界的实录名称。</param>
    internal static float FirstWall(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, out Vector3 point, out string phase)
    {
        Bounds swept = AbilityContactIndex.Swept(first, last);
        Vector3 min = swept.min, max = swept.max;
        float nearest = float.PositiveInfinity;
        point = default;
        phase = null;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (IsOpen(tile, scope)) continue;

            Vector3 centre = new(column + .5f, row + .5f, EdgeHeight);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(cell, cell, first, last, out float fraction, out Vector3 touch, out _) ||
                fraction >= nearest) continue;

            if (fraction == 0f && first.Radius == 0f)
            {
                var inside = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.4999f, .4999f, 1f));
                if (!AbilityPairSweep.Find(first, last, inside, inside, out _, out _, out _)) continue;
            }

            nearest = fraction;
            point = touch;
            phase = IsSolid(tile) ? "叩雷墙挡" : "叩雷地面边界";
        }
        return nearest;
    }

    /// <summary>将触点到目标脚点的短线压到地面，用同一个方格查询挡墙。</summary>
    /// <param name="point">地图上的实际投影位置。</param>
    private static AbilityCapsule GroundPoint(Vector2 point) => new(0, point, point, 0f, null);

    /// <summary>识别原版的飞行、跳起及乘船等离开地皮的状态。</summary>
    /// <param name="actor">要核对脚位的原版人物。</param>
    private static bool IsGrounded(Actor actor) =>
        !actor.isInAir() && actor.position_height <= FootTolerance &&
        !actor.asset.is_boat && !actor.isInsideSomething();

    /// <summary>读取实际地图位置下的格子。</summary>
    /// <param name="map">本次施放所在的地图。</param>
    /// <param name="point">要读取的地图投影。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>由地块、覆盖层和原版建筑判定实心遮挡。</summary>
    /// <param name="tile">被雷面扫到的原版格子。</param>
    private static bool IsSolid(WorldTile tile) =>
        tile?.Type is { wall: true } or { block: true } or { mountains: true } ||
        tile?.top_type is { wall: true } or { block: true } || tile?.building?.isAlive() == true;

    /// <summary>实际能承载低雷面的地面，还须落在本次施放许可内。</summary>
    /// <param name="tile">当前格子，地图外为空。</param>
    /// <param name="scope">这次可选的世界范围许可。</param>
    private static bool IsOpen(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, liquid: false, lava: false } && !IsSolid(tile) &&
        scope?.Allows(AbilityId, tile) != false;

    /// <summary>判定这个地图点的脚下能否承载雷面。</summary>
    /// <param name="point">画布像素或实际脚点的地图坐标。</param>
    private bool OpenAt(Vector2 point) => OpenAt(Map, order.WorldScope, point);

    internal static bool OpenAt(MapBox map, ConstructionWorldScope scope, Vector2 point) =>
        IsOpen(TileAt(map, point), scope);
}
