using System.Collections.Generic;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class BranchSnapCast
{
    /// <summary>按根到梢的顺序存放三个硬节的真实地图位置和高度。</summary>
    /// <param name="root">与原版树根相连的起点。</param>
    /// <param name="heel">第一处木节。</param>
    /// <param name="knuckle">外侧折点。</param>
    /// <param name="tip">末节尖端。</param>
    internal readonly struct BranchPose(Vector3 root, Vector3 heel, Vector3 knuckle, Vector3 tip)
    {
        /// <summary>从树根到枝梢的四个位置。</summary>
        internal readonly Vector3 Root = root, Heel = heel, Knuckle = knuckle, Tip = tip;

        /// <summary>取由根向外的这个折点。</summary>
        /// <param name="index">根为零，梢为三。</param>
        internal Vector3 Point(int index) => index switch { 0 => Root, 1 => Heel, 2 => Knuckle, _ => Tip };

        /// <summary>短枝从厚根逐节收尖。挡路检测使用同一厚度的地面投影。</summary>
        /// <param name="index">从一开始的短节号。</param>
        /// <param name="flat">是否只检查地面上的投影。</param>
        internal AbilityCapsule Section(int index, bool flat = false)
        {
            Vector3 from = Point(index - 1), to = Point(index);
            float width = HalfWidth(index, (to - from).magnitude);
            if (flat) from.z = to.z = 0f;
            return new AbilityCapsule(0, from, to, width, null);
        }

        /// <summary>短节本色与扫掠共用的半宽；收起的短节也一起变细。</summary>
        /// <param name="index">从一开始的短节号。</param>
        /// <param name="length">这一拍的节长。</param>
        internal static float HalfWidth(int index, float length) =>
            Mathf.Min(length * .64f, index switch { 1 => .205f, 2 => .16f, _ => .115f });

        /// <summary>取得首次接触那一拍的枝形。</summary>
        /// <param name="next">本小步原计划的下一枝形。</param>
        /// <param name="fraction">首次接触的时间比例。</param>
        internal BranchPose At(in BranchPose next, float fraction) =>
            new(Vector3.Lerp(Root, next.Root, fraction), Vector3.Lerp(Heel, next.Heel, fraction), Vector3.Lerp(Knuckle, next.Knuckle, fraction),
                Vector3.Lerp(Tip, next.Tip, fraction));

        /// <summary>将受挡节截到挡面，收掉它外侧的折节。</summary>
        /// <param name="segment">受挡节号。</param>
        /// <param name="point">实际挡面的坐标。</param>
        internal BranchPose Clip(int segment, Vector3 point)
        {
            Vector3 from = Point(segment - 1), to = Point(segment);
            Vector2 axis = to - from;
            float part = Vector2.Dot((Vector2)(point - from), axis.normalized) - HalfWidth(segment, (to - from).magnitude);
            Vector3 cut = Vector3.Lerp(from, to, Mathf.InverseLerp(0f, axis.magnitude, part));
            return new BranchPose(Root, segment == 1 ? cut : Heel, segment <= 2 ? cut : Knuckle, cut);
        }
    }

    /// <summary>本小步内的首次碰触。编号为零时表示挡面。</summary>
    /// <param name="fraction">首次接触在小步中的时间比例。</param>
    /// <param name="segment">实际碰到的折节。</param>
    /// <param name="point">实际接触的表面位置。</param>
    /// <param name="target">触敌时为人物编号。</param>
    internal readonly struct Touch(float fraction, int segment, Vector3 point, long target)
    {
        /// <summary>小步进度、折节号、实际表面和接触对象。</summary>
        internal readonly float Fraction = fraction;
        internal readonly int Segment = segment;
        internal readonly Vector3 Point = point;
        internal readonly long Target = target;
    }

    /// <summary>先从树根露出肩节，随后中段和梢节按时间差翻过折点。</summary>
    /// <param name="at">本次施放已过的世界秒数。</param>
    private BranchPose Sample(float at) => Sample(rootPoint, forward, side, lengthScale, at);

    internal static BranchPose Sample(Vector3 root, Vector2 forward, Vector2 side, float lengthScale, float at)
    {
        float shoulder = Ease(at, 0f, Windup + .07f);
        float hinge = Ease(at, .065f, Windup + .16f);
        float tip = Ease(at, .125f, Windup + Swing);
        float turn = Ease(at, Windup, Windup + .12f);
        float kick = Ease(at, Windup + .045f, Windup + .19f);
        float whip = Ease(at, Windup + .082f, Windup + Swing);

        Vector3 heel = root + SectionOffset(.11f + .61f * shoulder, Mathf.Lerp(54f, 10f, turn),
            .06f + .39f * shoulder - .16f * turn);
        Vector3 knuckle = heel + SectionOffset(.81f * hinge, Mathf.Lerp(-109f, 3f, kick),
            (.23f - .31f * kick) * hinge);
        Vector3 end = knuckle + SectionOffset(.85f * tip, Mathf.Lerp(132f, -10f, whip),
            (-.15f + .08f * whip) * tip);
        return new BranchPose(root, heel, knuckle, end);

        Vector3 SectionOffset(float length, float degrees, float height)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return (Vector3)((forward * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * (length * lengthScale)) +
                Vector3.forward * height;
        }
    }

    internal static Vector2 BranchSide(Vector2 forward)
    {
        Vector2 side = new(-forward.y, forward.x);
        return side.y > 0f ? -side : side;
    }

    /// <summary>在各自的起止拍之间开始和结束转折。</summary>
    /// <param name="at">施放年龄。</param><param name="from">起点。</param><param name="to">终点。</param>
    internal static float Ease(float at, float from, float to) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, at));

    /// <summary>从本小步的三节枝形和真实脚点取唯一首次接触。</summary>
    /// <param name="next">小步结束时的枝形。</param>
    /// <param name="striking">是否已经弹节。</param>
    /// <param name="from">小步起点在两次人物采样之间的比例。</param>
    /// <param name="to">小步终点在两次人物采样之间的比例。</param>
    private Touch FirstTouch(in BranchPose next, bool striking, float from, float to) =>
        FirstTouch(Map, order.WorldScope, pose, next, striking, from, to, previousBodies, currentBodies);

    internal static Touch FirstTouch(MapBox map, ConstructionWorldScope scope, in BranchPose pose, in BranchPose next,
        bool striking, float from, float to, IReadOnlyDictionary<long, AbilityCapsule> previousBodies,
        IReadOnlyDictionary<long, AbilityCapsule> currentBodies)
    {
        Touch first = new(float.PositiveInfinity, 0, default, 0);
        bool flat = pose.Root.z <= .035f && next.Root.z <= .035f;
        for (int segment = 1; segment <= 3; segment++)
        {
            AbilityCapsule before = pose.Section(segment), after = next.Section(segment);
            if (after.Radius < .01f) continue;
            if (TryTerrain(map, scope, pose.Section(segment, flat), next.Section(segment, flat),
                    out float blocked, out Vector3 wall) &&
                (blocked < first.Fraction || blocked == first.Fraction && first.Target != 0))
            {
                Vector3 axis = before.At(after, blocked).ClosestAxisPoint(wall);
                wall.z = axis.z;
                first = new Touch(blocked, segment, wall, 0);
            }

            if (!striking) continue;
            foreach (var candidate in currentBodies)
            {
                bool tracked = previousBodies.TryGetValue(candidate.Key, out AbilityCapsule old);
                if (!tracked && to < 1f) continue;
                AbilityCapsule start = tracked ? old.At(candidate.Value, from) : candidate.Value;
                AbilityCapsule end = tracked ? old.At(candidate.Value, to) : candidate.Value;
                if (!AbilityPairSweep.Find(tracked ? before : after, after, start, end, out float at, out Vector3 point, out _))
                    continue;
                if (!tracked) at = 1f;
                if (at > first.Fraction || at == first.Fraction && (first.Target == 0 || candidate.Key >= first.Target))
                    continue;
                first = new Touch(at, segment, point, candidate.Key);
            }
        }
        return first;
    }

    /// <summary>用原版墙和实心地格的真实边界挡住借树连线或扫过的枝身。</summary>
    /// <param name="before">本小步的起始地面范围。</param>
    /// <param name="after">本小步的结束地面范围。</param>
    /// <param name="first">首次受挡的小步进度。</param>
    /// <param name="surface">碰到的真实挡面坐标。</param>
    private bool TryTerrain(in AbilityCapsule before, in AbilityCapsule after, out float first, out Vector3 surface) =>
        TryTerrain(Map, order.WorldScope, before, after, out first, out surface);

    internal static bool TryTerrain(MapBox map, ConstructionWorldScope scope, in AbilityCapsule before,
        in AbilityCapsule after, out float first, out Vector3 surface)
    {
        Bounds bounds = AbilityContactIndex.Swept(before, after);
        first = float.PositiveInfinity;
        surface = default;
        for (int row = Mathf.CeilToInt(bounds.min.y) - 1; row <= Mathf.FloorToInt(bounds.max.y); row++)
        for (int column = Mathf.CeilToInt(bounds.min.x) - 1; column <= Mathf.FloorToInt(bounds.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false, mountains: false } &&
                tile.top_type is not ({ wall: true } or { block: true }) &&
                scope?.Allows(AbilityId, tile) != false) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(before, after, wall, wall, out float at, out Vector3 point, out _) || at >= first)
                continue;
            first = at;
            surface = point;
        }
        return first <= 1f;
    }
}
