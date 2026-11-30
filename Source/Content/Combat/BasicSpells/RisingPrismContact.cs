using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以同一实体比较上升弧上的墙、挡面和离地人物。</summary>
internal sealed partial class RisingPrismCast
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

    /// <summary>共用敌我资料，以及前后两帧的人物边界。</summary>
    private CombatTargeting.CastEnemies enemies;
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();
    private readonly List<int> faces = new();

    /// <summary>采集整条短路线周围的实际敌人。</summary>
    /// <param name="centre">本次施放的起点。</param>
    private void SampleBodies(Vector2 centre) => CombatTargeting.CaptureBodies(centre, Range, enemies, excluded, bodies);

    /// <summary>保留本帧人物边界供下一帧同步扫掠。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>逐个短段扫到本帧或终点为止，最先触到的实体截断余下整条弧。</summary>
    /// <param name="elapsed">本次实际帧的时点。</param>
    private void FollowArc(float elapsed)
    {
        SampleBodies(launch);
        float reach = releasedAt + flightTime, until = Mathf.Min(elapsed, reach);
        AbilityCapsule before = ShapeAt(time);
        for (float start = time; start < until;)
        {
            float end = Mathf.Min(start + SweepStep, until);
            AbilityCapsule after = ShapeAt(end);
            var first = new Touch(float.PositiveInfinity, default, default, null);
            FindObstruction(before, after, ref first);
            FindAirBody(before, after, Mathf.InverseLerp(time, elapsed, start),
                Mathf.InverseLerp(time, elapsed, end), ref first);
            if (first.Phase != null)
            {
                stoppedShape = before.At(after, first.Fraction);
                BreakAt(Mathf.Lerp(start, end, first.Fraction), first);
                return;
            }
            before = after;
            start = end;
        }

        if (elapsed < reach)
        {
            RememberBodies();
            return;
        }

        stoppedAt = reach;
        stoppedShape = before;
        contact = before.A;
        scatter = (before.Prism.Pose.Vertex(1) - before.Prism.Pose.Vertex(0)).normalized;
        Note("升棱掠空", contact, reach, EffectEventKind.Recovering);
    }

    /// <summary>用现有挡面和有限墙体的真实面求最早触点。</summary>
    /// <param name="before">小段起点冰棱。</param><param name="after">小段终点冰棱。</param>
    /// <param name="first">当前找到的最早触点。</param>
    private void FindObstruction(in AbilityCapsule before, in AbilityCapsule after, ref Touch first) =>
        FindObstruction(before, after, kingdom, sourceId, terrain, faces, ref first);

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

    /// <summary>先切出人物实际离地的时窗，再用实体同时扫过这段人物位移。</summary>
    /// <param name="before">小段起点冰棱。</param><param name="after">小段终点冰棱。</param>
    /// <param name="frameStart">小段起点在真实帧中的比例。</param><param name="frameEnd">小段终点在真实帧中的比例。</param>
    /// <param name="first">当前找到的最早触点，同点时挡物优先。</param>
    private void FindAirBody(in AbilityCapsule before, in AbilityCapsule after, float frameStart, float frameEnd, ref Touch first)
        => FindAirBody(before, after, frameStart, frameEnd, bodies, previousBodies, Floor,
            point => Allows(Map, order, point), ref first);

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

    /// <summary>触点只记录一次。人物触点交给一次冰伤，挡面触点只触发碎裂。</summary>
    /// <param name="at">真实接触时点。</param><param name="hit">最早触点。</param>
    private void BreakAt(float at, in Touch hit)
    {
        stoppedAt = at;
        contact = hit.Point;
        shattered = true;
        Vector3 incoming = (stoppedShape.Prism.Pose.Vertex(1) - stoppedShape.Prism.Pose.Vertex(0)).normalized;
        scatter = hit.Target == 0 ? Vector3.Reflect(incoming, hit.Normal) : incoming;
        if (hit.Target == 0)
        {
            Note(hit.Phase, contact, at, EffectEventKind.Clash);
            return;
        }

        long target = hit.Target;
        float height = contact.z - Floor(contact);
        Report(hit.Phase, contact, at, facing, target, kind: EffectEventKind.Contact, height: height);
        Report("升棱触身脚高", hit.Foot, at, facing, target, kind: EffectEventKind.WorldResult, height: hit.Foot.z);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, target, contact, 1f, result =>
        {
            waitingForDamage = false;
            if (cancelled || Map != World.world || result.SettledCount == 0) return;
            if (result.HealthLost > 0)
                ReportResult(SpellResultKind.Damage, contact, facing, target, result.HealthLost, height: height);
            EffectEventKind kind = result.HealthLost > 0 ? EffectEventKind.Damage :
                result.ShieldAbsorbed > 0f ? EffectEventKind.Clash : EffectEventKind.WorldResult;
            Report("升棱冰伤结算", contact, at, facing, target, result.HealthLost, result.ShieldAbsorbed, kind, height: height);
        });
    }
}
