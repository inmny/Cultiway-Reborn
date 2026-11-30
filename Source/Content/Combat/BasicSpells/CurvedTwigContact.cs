using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿弯路扫描同一片有厚度的木芽。</summary>
internal sealed partial class CurvedTwigCast
{
    /// <summary>木芽中心起点离脚的距离和木芽厚度的一半。</summary>
    internal const float StartAt = .40f, HalfDepth = .09f;

    /// <summary>从跟部沿浅木面绕到芽尖的实体边沿，两个方向均以地块为单位。</summary>
    internal static readonly Vector2[] Outline =
    [
        new(-.48f, -.08f), new(-.31f, -.19f), new(.04f, -.22f), new(.29f, -.12f),
        new(.46f, .04f), new(.27f, .15f), new(-.10f, .21f), new(-.38f, .13f)
    ];

    /// <summary>同一时点的木芽姿态，供实际接触和作画共用。</summary>
    /// <param name="center">中心及离地高度。</param>
    /// <param name="direction">真实飞行来向。</param>
    /// <param name="frame">把芽身轮廓放到世界中的变换。</param>
    internal readonly struct BudPose(Vector3 center, Vector2 direction, Matrix4x4 frame)
    {
        internal readonly Vector3 Center = center;
        internal readonly Vector2 Direction = direction;
        internal readonly Matrix4x4 Frame = frame;
    }

    /// <summary>一小段中最早的实际接触。</summary>
    /// <param name="result">停止原因。</param>
    /// <param name="fraction">在当前小段内走过的比例。</param>
    /// <param name="point">表面触点。</param>
    /// <param name="normal">从芽身指向受力面的方向。</param>
    /// <param name="target">触及的敌人编号。</param>
    internal readonly struct Contact(End result, float fraction, Vector3 point, Vector3 normal, long target)
    {
        internal readonly End Result = result;
        internal readonly float Fraction = fraction;
        internal readonly Vector3 Point = point, Normal = normal;
        internal readonly long Target = target;
    }

    /// <summary>附近当前和上一帧的敌对人物边界。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previous = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>从锁定的弧取实际中心、切线和落地前逐步下降的高度。</summary>
    /// <param name="part">走过路线的比例。</param>
    private BudPose PoseAt(float part)
    {
        Vector2 direction = (forward * (reach - StartAt) + side * (4f * bend * (1f - 2f * part))).normalized;
        Vector2 point = (Vector2)foot + forward * Mathf.Lerp(StartAt, reach, part) +
            side * (4f * bend * part * (1f - part));
        float lift = HalfDepth + (foot.z + .35f) * (1f - part * part * part);
        Vector3 center = new(point.x, point.y, lift);
        return new BudPose(center, direction, FrameAt(center, direction));
    }

    /// <summary>根据左右镜像取得相同一侧的芽身外缘。</summary>
    /// <param name="direction">此处的飞行方向。</param>
    private Vector2 Across(Vector2 direction) => new Vector2(-direction.y, direction.x) * mirror;

    /// <summary>把局部的前后、厚度和横向轴放到真实地图位置。</summary>
    /// <param name="center">芽芯的位置与高度。</param>
    /// <param name="direction">此处的实际飞行来向。</param>
    private Matrix4x4 FrameAt(Vector3 center, Vector2 direction) => FrameAt(center, direction, mirror, Vector3.one);

    internal static Matrix4x4 FrameAt(Vector3 center, Vector2 direction, float mirror, Vector3 size)
    {
        Vector2 across = new Vector2(-direction.y, direction.x) * mirror;
        Matrix4x4 frame = Matrix4x4.identity;
        frame.SetColumn(0, new Vector4(direction.x, direction.y, 0f, 0f) * size.y);
        frame.SetColumn(1, new Vector4(0f, 0f, HalfDepth * size.z, 0f));
        frame.SetColumn(2, new Vector4(across.x, across.y, 0f, 0f) * size.x);
        frame.SetColumn(3, new Vector4(center.x, center.y, center.z, 1f));
        return frame;
    }

    /// <summary>通过共用敌我和人物轮廓查询读取本帧的敌人。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(foot, Range, enemies, excluded, bodies);

    /// <summary>缓存本帧人物位置，下一帧可同时扫描两边的移动。</summary>
    private void RememberBodies()
    {
        previous.Clear();
        foreach (var body in bodies) previous[body.Id] = body.Boundary;
    }

    /// <summary>查询整块芽身的最早阻挡和最早触敌。时间相同时让挡面优先。</summary>
    /// <param name="start">小段起点在整条弧上的位置。</param>
    /// <param name="finish">小段终点在整条弧上的位置。</param>
    /// <param name="elapsed">本帧时点，用于同步人物前后帧。</param>
    private Contact Sweep(float start, float finish, float elapsed)
    {
        BudPose first = PoseAt(start), last = PoseAt(finish);
        float firstSample = Mathf.InverseLerp(time, elapsed, ReleaseAt + TravelTime * start);
        float lastSample = Mathf.InverseLerp(time, elapsed, ReleaseAt + TravelTime * finish);
        return Sweep(Map, first, last, kingdom, casterId, bodies, previous, firstSample, lastSample, Open,
            id => targets?.CanAffect(id) != false);
    }

    internal static Contact Sweep(MapBox map, in BudPose first, in BudPose last, Kingdom kingdom, long casterId,
        List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> previous, float firstSample,
        float lastSample, Func<WorldTile, bool> open, Predicate<long> canAffect = null)
    {
        var from = new AbilityCapsule(0, first.Center, first.Center, 0f, null, prism: new AbilityPrism(Outline, first.Frame));
        var to = new AbilityCapsule(0, last.Center, last.Center, 0f, null, prism: new AbilityPrism(Outline, last.Frame));
        Bounds area = AbilityContactIndex.Swept(from, to);
        Contact nearest = FirstWall(map, from, to, area, open);
        if (ConstructedAbilityService.TryClipCurvedTwig(from, to, kingdom, casterId,
                out float barrierAt, out Vector3 barrierPoint, out Vector3 toward) && barrierAt < nearest.Fraction)
            nearest = new Contact(End.Barrier, barrierAt, barrierPoint, toward, 0);

        foreach (var body in bodies)
        {
            if (canAffect?.Invoke(body.Id) == false) continue;
            if (!previous.TryGetValue(body.Id, out var prior)) prior = body.Boundary;
            AbilityCapsule firstBody = prior.At(body.Boundary, firstSample), lastBody = prior.At(body.Boundary, lastSample);
            if (!area.Intersects(AbilityContactIndex.Swept(firstBody, lastBody)) ||
                !AbilityPairSweep.Find(from, to, firstBody, lastBody, out float fraction, out Vector3 point, out Vector3 normal))
                continue;
            if (nearest.Result is End.Wall or End.Barrier && fraction >= nearest.Fraction - .00001f ||
                fraction > nearest.Fraction || fraction == nearest.Fraction && body.Id >= nearest.Target)
                continue;
            Vector3 bodyAt = Vector3.Lerp(firstBody.A, lastBody.A, fraction);
            if (!open(map.GetTile(Mathf.FloorToInt(bodyAt.x), Mathf.FloorToInt(bodyAt.y)))) continue;
            nearest = new Contact(End.Enemy, fraction, point, normal, body.Id);
        }
        return nearest;
    }

    /// <summary>用地图实格的表面挡住芽身，边角也参与实际扫掠。</summary>
    /// <param name="from">芽身的前一姿态。</param>
    /// <param name="to">芽身的小段末态。</param>
    /// <param name="area">芽身在这段内覆盖的范围。</param>
    private static Contact FirstWall(MapBox map, in AbilityCapsule from, in AbilityCapsule to, Bounds area,
        Func<WorldTile, bool> open)
    {
        var nearest = new Contact(End.Flying, float.PositiveInfinity, default, default, 0);
        Vector3 min = area.min, max = area.max;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            if (open(map.GetTile(column, row))) continue;
            Vector3 center = new(column + .5f, row + .5f, area.center.z);
            var tile = new AbilityCapsule(0, center, center, 0f, null,
                halfExtents: new Vector3(.5f, .5f, area.extents.z + .01f));
            if (!AbilityPairSweep.Find(from, to, tile, tile, out float fraction, out Vector3 point, out Vector3 normal) ||
                fraction >= nearest.Fraction) continue;
            point.x = Mathf.Clamp(point.x, column, column + 1f);
            point.y = Mathf.Clamp(point.y, row, row + 1f);
            nearest = new Contact(End.Wall, fraction, point, normal, 0);
        }
        return nearest;
    }

    /// <summary>硬地形、活建筑、世界边界和无许可的地块都可挡住芽身。</summary>
    /// <param name="tile">实际扫及的地图格。</param>
    private bool Open(WorldTile tile) => OpenTerrain(tile) && order.WorldScope?.Allows(Definition, tile) != false;

    internal static bool OpenTerrain(WorldTile tile) =>
        tile?.Type is { block: false, wall: false, mountains: false } &&
        tile.top_type is not ({ block: true } or { wall: true }) && tile.building?.isAlive() != true;
}
