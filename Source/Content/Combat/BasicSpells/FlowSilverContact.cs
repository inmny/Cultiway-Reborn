using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class FlowSilverCast
{
    /// <summary>银带凸形底面，以带头为原点，依次绕过背折、腹部和前折。</summary>
    internal static readonly Vector2[] Outline =
    [
        new(-1.68f, -.05f), new(-1.30f, -.31f), new(-.72f, -.44f), new(-.12f, -.34f),
        new(0f, -.08f), new(-.21f, .25f), new(-.75f, .36f), new(-1.32f, .24f)
    ];

    /// <summary>有限厚度只覆盖人的脚边。起势时底面更短，向前折开才拉长。</summary>
    internal const float HalfThickness = .12f;

    /// <summary>同一时点的带头位置和三轴大小。</summary>
    /// <param name="tip">实际带头位置。</param>
    /// <param name="length">相对完全展开时的长度。</param>
    /// <param name="width">相对完全展开时的宽度。</param>
    /// <param name="height">相对完全展开时的厚度。</param>
    internal readonly struct RibbonPose(Vector2 tip, float length, float width, float height, float lift = 0f)
    {
        /// <summary>碰撞和作画共用的实际位置和大小。</summary>
        internal readonly Vector2 Tip = tip;
        internal readonly float Length = length, Width = width, Height = height;
        internal readonly float Lift = lift;
    }

    /// <summary>共用选敌的结果与前后两帧的真实身体位置。</summary>
    private static readonly HashSet<long> NoExcludedBodies = new();
    private readonly List<CombatTargeting.TargetBody> nearby = new();
    private Dictionary<long, AbilityCapsule> previousBodies = new(), currentBodies = new();

    /// <summary>本次发生触碰的地块类型和该表面的实际位置。</summary>
    /// <param name="at">接触在当前扫掠段中的时间比例。</param>
    /// <param name="point">格面或格角上的实际位置。</param>
    /// <param name="away">从挡面朝外的反弹方向。</param>
    /// <param name="phase">这类地块对应的实录事件名。</param>
    internal readonly struct Obstruction(float at, Vector2 point, Vector2 away, string phase)
    {
        /// <summary>实际触点、时点、反弹方向及事件名。</summary>
        internal readonly float At = at;
        internal readonly Vector2 Point = point, Away = away;
        internal readonly string Phase = phase;
    }

    /// <summary>取得实际底面的摆放和大小，两个运动段内都可按时间直线插值。</summary>
    /// <param name="at">本次经过的世界秒数。</param>
    private RibbonPose PoseAt(float at)
    {
        float open = Mathf.InverseLerp(0f, OpenAt, at);
        float lead = Mathf.Lerp(LaunchLead, OpenLead, open) + Speed * Mathf.Max(0f, at - OpenAt);
        return new RibbonPose(origin + forward * lead, Mathf.Lerp(.035f, 1f, open),
            Mathf.Lerp(.38f, ribbonSpread, open), Mathf.Lerp(.50f, 1f, open));
    }

    /// <summary>以同一副实色底面构造有低矮厚度的碰撞形状。</summary>
    /// <param name="pose">取样时的摆放和尺寸。</param>
    private AbilityCapsule Solid(in RibbonPose pose) => Solid(pose, forward);

    internal static AbilityCapsule Solid(in RibbonPose pose, Vector2 forward)
    {
        var frame = Matrix4x4.identity;
        float half = HalfThickness * pose.Height;
        Vector3 centre = new(pose.Tip.x, pose.Tip.y, half + pose.Lift);
        frame.SetColumn(0, (Vector3)(forward * pose.Length));
        frame.SetColumn(1, new Vector4(0f, 0f, half, 0f));
        frame.SetColumn(2, (Vector3)(new Vector2(-forward.y, forward.x) * pose.Width));
        frame.SetColumn(3, new Vector4(centre.x, centre.y, centre.z, 1f));
        return new AbilityCapsule(0, centre, centre, 0f, null, prism: new AbilityPrism(Outline, frame));
    }

    /// <summary>用原版人物的前后位置和实物轮廓求最早接触。同一时点先算地块。</summary>
    /// <param name="from">当前这一段的起始世界秒数。</param>
    /// <param name="to">当前这一段的结束世界秒数。</param>
    /// <param name="elapsed">当前原版帧的时点，用于对齐人物移动。</param>
    private void Sweep(float from, float to, float elapsed)
    {
        AbilityCapsule first = Solid(PoseAt(from)), last = Solid(PoseAt(to));
        Bounds swept = AbilityContactIndex.Swept(first, last);
        float speed = first.TravelTo(last);
        Obstruction block = FirstObstruction(first, last, swept, speed);
        float start = Mathf.InverseLerp(advanced, elapsed, from), end = Mathf.InverseLerp(advanced, elapsed, to);
        float earliest = float.PositiveInfinity;
        Vector3 point = default;
        long target = 0;

        foreach (var body in currentBodies)
        {
            if (ribbonTargets?.CanAffect(body.Key) == false) continue;
            AbilityCapsule current = body.Value;
            if (!previousBodies.TryGetValue(body.Key, out AbilityCapsule previous)) previous = current;
            AbilityCapsule before = previous.At(current, start), after = previous.At(current, end);
            if (!swept.Intersects(AbilityContactIndex.Swept(before, after)) ||
                !AbilityPairSweep.FindMeasured(first, last, before, after, 0f, 1f, block.At,
                    speed, float.NaN, out float fraction, out Vector3 touch, out _) ||
                fraction > earliest || fraction == earliest && body.Key >= target) continue;

            Vector2 foot = Vector3.Lerp(before.A, after.A, fraction);
            if (!CanTouchFoot(touch, foot)) continue;
            earliest = fraction;
            point = touch;
            target = body.Key;
        }

        if (target != 0) Strike(target, Mathf.Lerp(from, to, earliest), point);
        else if (block.At <= 1f)
        {
            rebound = block.Away;
            float at = Mathf.Lerp(from, to, block.At);
            Stop(at, block.Point, block.Phase, EffectEventKind.Clash);
            if (ObservesResults && block.Phase == "流银撞墙") ReportDryWallFoot(block.Point, at);
        }
    }

    /// <summary>铁墙或其他墙面撞停后，确认挡面外半格是可接续的干地。</summary>
    /// <param name="point">真实挡面触点。</param>
    /// <param name="at">真实撞停时点。</param>
    private void ReportDryWallFoot(Vector2 point, float at)
    {
        Vector2 foot = point + rebound * .5f;
        if (!IsDry(TileAt(Map, foot), order.WorldScope)) return;
        Report("流银墙前落点", foot, at, forward, kind: EffectEventKind.WorldResult);
        ReportResult(SpellResultKind.GroundContact, foot, forward);
    }

    /// <summary>比较扫掠途中实际覆盖的方格，取第一个水边、墙或其他封闭格的表面。</summary>
    /// <param name="first">碰撞形状的前态。</param>
    /// <param name="last">碰撞形状的后态。</param>
    /// <param name="swept">这一段实际扫过的外接范围。</param>
    /// <param name="speed">轮廓点在这一段的最大位移。</param>
    private Obstruction FirstObstruction(in AbilityCapsule first, in AbilityCapsule last, Bounds swept, float speed) =>
        FirstObstruction(Map, first, last, swept, speed, forward, tile => IsDry(tile, order.WorldScope));

    internal static Obstruction FirstObstruction(MapBox map, in AbilityCapsule first, in AbilityCapsule last,
        Bounds swept, float speed, Vector2 forward, Func<WorldTile, bool> dry)
    {
        Obstruction nearest = new(float.PositiveInfinity, default, default, null);
        Vector3 min = swept.min, max = swept.max;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (dry(tile)) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.FindMeasured(cell, cell, first, last, 0f, 1f, nearest.At, 0f, speed,
                    out float fraction, out Vector3 point, out Vector3 normal)) continue;

            Vector2 away = ((Vector2)normal).normalized;
            string phase = tile?.Type.wall == true || tile?.top_type?.wall == true ? "流银撞墙" :
                tile?.Type.liquid == true || tile?.main_type.liquid == true ? "流银遇水" : "流银地面受阻";
            nearest = new Obstruction(fraction, point, away == Vector2.zero ? -forward : away, phase);
        }
        return nearest;
    }

    /// <summary>真实脚点和接触面都要在干地，宽体型也不能隔着一格墙被打中。</summary>
    /// <param name="touch">碰到银带的低处身体表面。</param>
    /// <param name="foot">同一时点人物的平面脚点。</param>
    private bool CanTouchFoot(Vector2 touch, Vector2 foot) =>
        CanTouchFoot(Map, touch, foot, forward, tile => IsDry(tile, order.WorldScope));

    internal static bool CanTouchFoot(MapBox map, Vector2 touch, Vector2 foot, Vector2 forward, Func<WorldTile, bool> dry)
    {
        WorldTile surface = TileAt(map, touch), step = TileAt(map, foot);
        if (!dry(surface) || !dry(step)) return false;
        if (surface == step) return true;
        var start = new AbilityCapsule(0, touch, touch, 0f, null);
        var end = new AbilityCapsule(0, foot, foot, 0f, null);
        return FirstObstruction(map, start, end, AbilityContactIndex.Swept(start, end), Vector2.Distance(touch, foot),
            forward, dry).At > 1f;
    }

    /// <summary>读取共用身体边界，把原版跳跃高度也计入实际碰撞。</summary>
    private void CaptureBodies()
    {
        currentBodies.Clear();
        CombatTargeting.CaptureBodies(origin, Range, enemies, NoExcludedBodies, nearby);
        foreach (var body in nearby)
        {
            Actor actor = Map.units.get(body.Id);
            if (actor == null || !HasFeet(actor)) continue;
            Vector3 foot = actor.current_position;
            foot.z = FootHeight(actor);
            currentBodies[body.Id] = ActorHitBoundary.Create(foot, body.Height, Vector3.zero);
        }
    }

    /// <summary>保留这一帧的身体位置，以便下一帧连续检测。</summary>
    private void RememberBodies() => (previousBodies, currentBodies) = (currentBodies, previousBodies);

    /// <summary>只让有可接触脚点的人物参加擦地接触。</summary>
    /// <param name="actor">要判断的原版人物。</param>
    internal static bool HasFeet(Actor actor) => !actor.asset.is_boat && !actor.isInsideSomething() && !actor.isInAir();

    /// <summary>读取原版离地量及跳跃画面高度。</summary>
    /// <param name="actor">要取脚点的原版人物。</param>
    internal static float FootHeight(Actor actor) =>
        Mathf.Max(0f, SpatialActorPose.Foot(actor).z) + Mathf.Max(0f, actor.move_jump_offset.y);

    /// <summary>从原版地图坐标取地块。</summary>
    /// <param name="map">本次所属的地图。</param>
    /// <param name="point">平面上的实际位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>原版有效地表要可走、无墙、无液体，并且在本次任务许可内。</summary>
    /// <param name="tile">实际碰到的地块。</param>
    /// <param name="scope">可选的任务许可。</param>
    internal static bool IsDry(WorldTile tile, ConstructionWorldScope scope, string ability = AbilityId) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false, lava: false } &&
        tile.top_type?.wall != true && scope?.Allows(ability, tile) != false;
}
