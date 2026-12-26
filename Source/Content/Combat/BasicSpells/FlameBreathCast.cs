using System.Collections.Generic;
using System;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在锁定方向上吐出三条共根的火舌，每名敌人只受一次火伤。</summary>
internal static class FlameBreathCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.flame_breath", "Cultiway.BasicSpell.FlameBreath", "element_root/fire",
        5f, Range, 0f)
;

    /// <summary>正式瞄准距离，同时也是从脚下量出的中央舌尖最大距离。</summary>
    internal const float Range = 4.2f;

    /// <summary>完整伸展时从施术者脚下量出的左右舌尖角度，各占一半。</summary>
    private const float HalfAngle = 32f;

    /// <summary>火舌根部距脚下中心的前伸量，以及交给标准结算的基础火伤。</summary>
    internal const float MouthOffset = .24f, BaseDamage = 21f;

    /// <summary>出焰、完全张开、停止接触、人物回正和余烬散尽的世界秒数。</summary>
    internal const float ReleaseAt = .17f, OpenAt = .39f, CoolAt = .43f, BodyUntil = .56f, FinishAt = .68f;

    /// <summary>按前伸、张开、翘尖和厚度给出各拍。两拍之间按直线变化，与逐帧求交一致。</summary>
    internal static readonly (float Time, float Reach, float Spread, float Curl, float Depth)[] Motion =
    [
        (ReleaseAt, .14f, .06f, -.025f, .066f),
        (.235f, .53f, .30f, .075f, .087f),
        (.315f, .84f, .70f, .195f, .115f),
        (OpenAt, 1f, 1f, .31f, .14f),
        (CoolAt, 1f, 1f, .35f, .105f)
    ];

    /// <summary>中央火舌的两道边从窄根鼓开，最后汇到同一个尖端。</summary>
    internal static readonly Vector2[] Middle =
    [
        new(0f, -.052f), new(.36f, -.40f), new(.68f, -.50f), new(1f, 0f),
        new(.68f, .44f), new(.36f, .35f), new(0f, .061f)
    ];

    /// <summary>侧火舌从中央剥开，沿弯曲的斜边翻向外侧。另一侧沿用同一条轮廓的镜像。</summary>
    private static readonly Vector2[] Wing =
    [
        new(0f, -.034f), new(.36f, .035f), new(.68f, .335f), new(1f, 1f),
        new(.68f, .702f), new(.36f, .40f), new(0f, .036f)
    ];

    /// <summary>外侧舌尖一长一短，中央轴长为全距。每条的长宽和翻卷高度共用于绘制和判断。</summary>
    internal static readonly (Vector2[] Outline, float Reach, float Spread, float Lift)[] Tongues =
    [
        (Wing, .80f * Range * Mathf.Cos(HalfAngle * Mathf.Deg2Rad) - MouthOffset,
            -.80f * Range * Mathf.Sin(HalfAngle * Mathf.Deg2Rad), .66f),
        (Wing, .91f * Range * Mathf.Cos(HalfAngle * Mathf.Deg2Rad) - MouthOffset,
            .91f * Range * Mathf.Sin(HalfAngle * Mathf.Deg2Rad), 1.40f),
        (Middle, Range - MouthOffset, 1.55f, 1f)
    ];

    internal static void SweepTongues(Func<int, float, AbilityCapsule> tongue, float time, float start, float end,
        float elapsed, List<CombatTargeting.TargetBody> bodies, HashSet<long> touched,
        Dictionary<long, AbilityCapsule> previousBodies, Func<Vector2, bool> allows,
        (AbilityCapsule Before, AbilityCapsule After, Bounds Bounds)[] sweeps,
        List<(long Target, float Time, Vector3 Point)> contacts)
    {
        for (int index = 0; index < Tongues.Length; index++)
        {
            AbilityCapsule before = tongue(index, start), after = tongue(index, end);
            sweeps[index] = (before, after, AbilityContactIndex.Swept(before, after));
        }

        float from = Mathf.InverseLerp(time, elapsed, start), until = Mathf.InverseLerp(time, elapsed, end);
        contacts.Clear();
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id)) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule first = previous.At(current, from), last = previous.At(current, until);
            Bounds path = AbilityContactIndex.Swept(first, last);
            float earliest = float.PositiveInfinity;
            Vector3 point = default;
            foreach (var sweep in sweeps)
            {
                if (!path.Intersects(sweep.Bounds) ||
                    !AbilityPairSweep.Find(sweep.Before, sweep.After, first, last,
                        out float fraction, out Vector3 contact, out _) || fraction >= earliest) continue;
                if (!allows(contact) || !allows(Vector3.Lerp(first.A, last.A, fraction))) continue;
                earliest = fraction;
                point = contact;
            }
            if (!float.IsPositiveInfinity(earliest))
                contacts.Add((body.Id, Mathf.Lerp(start, end, earliest), point));
        }

        contacts.Sort(static (left, right) => left.Time == right.Time
            ? left.Target.CompareTo(right.Target) : left.Time.CompareTo(right.Time));
    }

    /// <summary>取出当前火舌的真实实体，轮廓随同一套长宽和高度变化。</summary>
    /// <param name="index">从短侧火舌、长侧火舌到中央火舌的顺序。</param>
    /// <param name="at">需要取样的施放秒数。</param>
    internal static AbilityCapsule TongueAt(int index, float at, Vector3 mouth, Vector2 forward, float wingSpread,
        float size)
    {
        var tongue = Tongues[index];
        var (reach, spread, depth) = TongueAxes(index, at, forward, wingSpread, size);
        Matrix4x4 frame = Matrix4x4.identity;
        frame.SetColumn(0, reach);
        frame.SetColumn(1, Vector3.forward * depth);
        frame.SetColumn(2, spread);
        frame.SetColumn(3, new Vector4(mouth.x, mouth.y, mouth.z, 1f));
        Vector3 centre = mouth + reach * .55f + spread * (index == 2 ? 0f : .32f);
        return new AbilityCapsule(0, centre, centre, 0f, null, prism: new AbilityPrism(tongue.Outline, frame));
    }

    /// <summary>同一时点只用这一条曲线确定喷流的长度、侧向展开和厚度。</summary>
    internal static (Vector3 Reach, Vector3 Spread, float Depth) TongueAxes(int index, float at, Vector2 forward,
        float wingSpread, float size)
    {
        int next = 1;
        while (next < Motion.Length - 1 && at > Motion[next].Time) next++;
        var before = Motion[next - 1];
        var after = Motion[next];
        float progress = Mathf.InverseLerp(before.Time, after.Time, at);
        var tongue = Tongues[index];
        float length = tongue.Reach, width = tongue.Spread;
        if (index != 2 && wingSpread != 1f)
        {
            Vector2 tip = new(length + MouthOffset, width);
            Vector2 opened = new(tip.x, tip.y * wingSpread);
            opened = opened.normalized * tip.magnitude;
            length = opened.x - MouthOffset;
            width = opened.y;
        }
        Vector2 side = new(-forward.y, forward.x);
        Vector3 reach = ((Vector3)forward * (length * Mathf.Lerp(before.Reach, after.Reach, progress)) +
            Vector3.forward * (tongue.Lift * Mathf.Lerp(before.Curl, after.Curl, progress))) * size;
        Vector3 spread = (Vector3)side * (width * Mathf.Lerp(before.Spread, after.Spread, progress) * size);
        float depth = Mathf.Lerp(before.Depth, after.Depth, progress) * size;
        return (reach, spread, depth);
    }
}
