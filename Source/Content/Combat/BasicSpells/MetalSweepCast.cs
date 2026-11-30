using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>金棱横斩以固定脚下为轴，只有转过近身扇面时才会伤敌。</summary>
internal static class MetalSweepCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.metal_sweep", "Cultiway.BasicSpell.MetalSweep", "element_root/iron",
        6f, Range, 0f)
;

    /// <summary>正式选点和原式完整棱刃的最大距离。</summary>
    internal const float Range = 2.6f;

    /// <summary>基础金伤，以及出刃、发力、停止伤敌、碎开和退场的世界秒数。</summary>
    internal const float BaseDamage = 26f;
    internal const float ReleaseAt = .17f, DriveAt = .225f, FollowAt = .28f, RecoverAt = .35f,
        BreakAt = .415f, FinishAt = .55f;

    /// <summary>扇面各段的首尾角度。中段转得最快，末段压住余势。</summary>
    internal static readonly (float Time, float Angle)[] SweepMotion =
        [(ReleaseAt, 60f), (DriveAt, 35f), (FollowAt, -33f), (RecoverAt, -60f)];

    /// <summary>同一组棱角供实体接触与俯视绘制。横向是向外的距离，纵向是前后刃面。</summary>
    internal static readonly Vector2[] Outline =
        [new(.24f, -.075f), new(.68f, -.16f), new(.88f, -.14f), new(1f, 0f),
         new(.89f, .145f), new(.39f, .17f), new(.24f, .075f)];

    /// <summary>巨相收刃后多留半拍给落屑和地面扫痕。</summary>
    internal const float GrandEnd = .83f;

    internal static void SweepEdge(in AbilityCapsule before, in AbilityCapsule after, float time,
        float start, float end, float elapsed, Vector3 pivot, float turn, List<CombatTargeting.TargetBody> bodies,
        Dictionary<long, AbilityCapsule> previousBodies, HashSet<long> touched, Func<Vector2, bool> allows,
        List<Contact> contacts)
    {
        Bounds swept = AbilityContactIndex.MeasureSweep(before, after, out float speed);
        float from = Mathf.InverseLerp(time, elapsed, start), until = Mathf.InverseLerp(time, elapsed, end);
        contacts.Clear();
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id)) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule first = previous.At(current, from), last = previous.At(current, until);
            if (!swept.Intersects(AbilityContactIndex.Swept(first, last)) ||
                !AbilityPairSweep.FindMeasured(before, after, first, last, 0f, 1f, float.PositiveInfinity,
                    speed, float.NaN, out float fraction, out Vector3 point, out _)) continue;
            if (!allows(point) || !allows(Vector3.Lerp(first.A, last.A, fraction))) continue;
            float at = Mathf.Lerp(start, end, fraction);
            Vector2 arm = (Vector2)(point - pivot);
            contacts.Add(new Contact(body.Id, at, point, Tangent(arm.normalized, turn)));
        }

        contacts.Sort(static (left, right) => left.Time == right.Time
            ? left.Target.CompareTo(right.Target) : left.Time.CompareTo(right.Time));
    }

    internal static AbilityCapsule BladeAt(float at, Vector3 pivot, Vector2 forward, float turnSide, float bladeRange,
        float bladeScale)
    {
        float angle;
        if (at < ReleaseAt)
            angle = Mathf.Lerp(82f, SweepMotion[0].Angle, Mathf.SmoothStep(0f, 1f, at / ReleaseAt));
        else if (at > RecoverAt)
            angle = Mathf.Lerp(SweepMotion[SweepMotion.Length - 1].Angle, -68f, Mathf.InverseLerp(RecoverAt, BreakAt, at));
        else
        {
            int index = 1;
            while (index < SweepMotion.Length - 1 && at > SweepMotion[index].Time) index++;
            var start = SweepMotion[index - 1];
            var end = SweepMotion[index];
            angle = Mathf.Lerp(start.Angle, end.Angle, Mathf.InverseLerp(start.Time, end.Time, at));
        }

        float size = Mathf.SmoothStep(.21f, 1f, Mathf.InverseLerp(.015f, ReleaseAt, at)) *
            Mathf.SmoothStep(1f, .38f, Mathf.InverseLerp(RecoverAt, BreakAt, at));
        Quaternion rotation = Quaternion.AngleAxis(angle * turnSide, Vector3.forward);
        Vector3 axis = rotation * (Vector3)forward, side = Tangent(axis, turnSide);
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, axis * (bladeRange * size));
        frame.SetColumn(1, Vector3.forward * (Mathf.Lerp(.045f, .155f, size) * bladeScale));
        frame.SetColumn(2, side * (bladeRange * size));
        Vector3 basePoint = pivot + axis * (.63f * (1f - size));
        frame.SetColumn(3, new Vector4(basePoint.x, basePoint.y, basePoint.z, 1f));
        Vector3 centre = basePoint + axis * (bladeRange * size * .64f);
        return new AbilityCapsule(0, centre, centre, 0f, null, prism: new AbilityPrism(Outline, frame),
            sweepPose: new AbilitySweepPose(pivot, rotation));
    }

    /// <summary>由径向取出手和火星沿扫动的方向。</summary>
    /// <param name="axis">从脚下指向刃面的位置。</param>
    internal static Vector2 Tangent(Vector2 axis, float turnSide) => new Vector2(axis.y, -axis.x) * turnSide;

    /// <summary>一次真实接触的数据。人物、方向和高度都由共同求交给出。</summary>
    /// <param name="target">受击人物编号。</param>
    /// <param name="time">首次触及的世界秒数。</param>
    /// <param name="point">刃面接触位置和高度。</param>
    /// <param name="direction">当下刃面扫动方向。</param>
    internal readonly struct Contact(long target, float time, Vector3 point, Vector2 direction)
    {
        /// <summary>受击人物和刃面实际接触的时点。</summary>
        internal readonly long Target = target;
        internal readonly float Time = time;

        /// <summary>接触位置与实际扫动方向。</summary>
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Direction = direction;
    }
}
