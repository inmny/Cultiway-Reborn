using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以同一实体比较上升弧上的墙、挡面和离地人物。</summary>
internal static partial class RisingPrismCast
{
    /// <summary>最早触点的时间比例、位置、法线与目标脚点。</summary>
    /// <param name="fraction">触点在小段中的位置。</param><param name="point">实际触点。</param>
    /// <param name="normal">从触面指向冰棱的法线。</param><param name="phase">本次实际挡面或触身事件。</param>
    /// <param name="target">被碰到的人物编号。</param><param name="foot">当时人物的真实脚点。</param>
    internal readonly struct Touch(float fraction, Vector3 point, Vector3 normal, string phase,
        long target = 0, Vector3 foot = default)
    {
        /// <summary>触点坐标及本小段中的时间比例。</summary>
        internal readonly Vector3 Point = point, Normal = normal;
        internal readonly float Fraction = fraction;

        /// <summary>事件名称及实际触身时的人物编号和脚点。</summary>
        internal readonly string Phase = phase;
        internal readonly long Target = target;
        internal readonly Vector3 Foot = foot;
    }

    internal static void FindObstruction(in AbilityCapsule before, in AbilityCapsule after, Kingdom kingdom, long sourceId,
        AbilityHeightField terrain, List<int> faces, ref Touch first)
    {
        if (ConstructedAbilityService.TryClipLobStone(before, after, kingdom, sourceId,
                out float fraction, out Vector3 point, out Vector3 normal))
            first = new Touch(fraction, point, normal, "升棱遇挡面");

        Bounds bounds = AbilityContactIndex.Swept(before, after);
        bounds.Expand(.00004f);
        foreach (var obstacle in ConstructedAbilityService.CaptureBodyEnvironment(bounds, terrain))
        {
            var mesh = obstacle.Mesh;
            mesh.Query(bounds, faces);
            foreach (int face in faces)
            {
                int index = face * 3;
                Vector3 corner = mesh.Points[mesh.Triangles[index]];
                Vector3 along = mesh.Points[mesh.Triangles[index + 1]];
                Vector3 across = mesh.Points[mesh.Triangles[index + 2]];
                if (AbilityTriangleSweep.Find(before, after, corner, along, across, corner, along, across,
                    out fraction, out point, out normal) && fraction < first.Fraction)
                    first = new Touch(fraction, point, -normal, "升棱遇墙");
            }
        }
    }

    internal static void FindAirBody(in AbilityCapsule before, in AbilityCapsule after, float frameStart, float frameEnd,
        List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> previousBodies,
        Func<Vector2, float> floor, Func<Vector2, bool> allows, ref Touch first)
    {
        const float air = .0001f;
        foreach (var body in bodies)
        {
            var current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var start = previous.At(current, frameStart);
            var end = previous.At(current, frameEnd);
            Vector3 firstFoot = start.A - Vector3.forward * start.Radius;
            Vector3 lastFoot = end.A - Vector3.forward * end.Radius;
            if (Mathf.Max(firstFoot.z, lastFoot.z) < air) continue;
            float from = firstFoot.z >= air ? 0f : Mathf.InverseLerp(firstFoot.z, lastFoot.z, air);
            float to = lastFoot.z >= air ? 1f : Mathf.InverseLerp(firstFoot.z, lastFoot.z, air);
            if (from > first.Fraction) continue;

            var airStart = WorldBody(start.At(end, from), floor);
            var airEnd = WorldBody(start.At(end, to), floor);
            if (!AbilityPairSweep.Find(before.At(after, from), before.At(after, to), airStart, airEnd,
                    out float step, out Vector3 point, out Vector3 normal)) continue;
            float at = Mathf.Lerp(from, to, step);
            if (at > first.Fraction || at == first.Fraction && (first.Target == 0 || body.Id >= first.Target)) continue;
            Vector3 foot = Vector3.Lerp(firstFoot, lastFoot, at);
            if (!allows(foot) || !allows(point)) continue;
            first = new Touch(at, point, -normal, "升棱触身", body.Id, foot);
        }
    }

    /// <summary>把人物的相对脚高换到飞行和墙共用的世界高度。</summary>
    /// <param name="body">该时点的人物身体边界。</param>
    private static AbilityCapsule WorldBody(in AbilityCapsule body, Func<Vector2, float> floor) =>
        body.At(body, 0f, Vector3.back * floor(body.A));
}
