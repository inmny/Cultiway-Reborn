using System.Collections.Generic;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>按发生顺序扫过实际折线，并和原版墙格、屏障及目标身位比较。</summary>
internal sealed partial class BentVoltCast
{
    /// <summary>前后两帧的敌对人物边界，接触时也计算人物在帧间的移动。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>从共用敌我与空间查询中读取本帧的敌人。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(path.Knots[0], Range, enemies, excluded, bodies);

    /// <summary>把这帧人物的边界存给下一次推进。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>沿这一小段寻找实际挡面，墙格、屏障和许可边界使用共用查询。</summary>
    /// <param name="from">这段雷头中心的起点。</param>
    /// <param name="to">这段雷头中心的终点。</param>
    private WallSparkContact.Stop Block(Vector3 from, Vector3 to) =>
        WallSparkContact.First(Map, from, to, Radius, null, wallScope, kingdom, Source.id);

    /// <summary>从上次实际雷头位置推进，每过一个折点就切开扫掠，任何一段收到触点便结束。</summary>
    /// <param name="elapsed">本帧的施放时点。</param>
    private void Sweep(float elapsed)
    {
        float limit = Mathf.Min(path.Length, (elapsed - Windup) * Speed);
        for (int leg = 0; leg < BentVoltPath.LegCount; leg++)
        {
            float start = path.Marks[leg], finish = path.Marks[leg + 1];
            if (distance >= finish || limit < start) continue;
            float from = Mathf.Max(distance, start), to = Mathf.Min(limit, finish);
            Vector2 direction = ((Vector2)(path.Knots[leg + 1] - path.Knots[leg])).normalized;
            if (SweepLeg(from, to, direction, elapsed)) return;
            if (to >= finish && leg < BentVoltPath.LegCount - 1)
                Note("弯雷过折", path.Knots[leg + 1], Windup + finish / Speed, direction, EffectEventKind.Marker);
        }

        distance = limit;
        if (distance < path.Length) return;
        Stop(path.At(distance), distance, path.DirectionAt(distance), Ending.Empty);
        Note("弯雷空收", stop, stoppedAt, stopDirection, EffectEventKind.Recovering);
        ReportResult(SpellResultKind.Arrived, stop, stopDirection, height: stop.z);
    }

    /// <summary>比较这段的真实身位与挡面，挡面同刻优先，敌人同刻按编号取首个。</summary>
    /// <param name="from">该段起点的累计距离。</param>
    /// <param name="to">该段终点的累计距离。</param>
    /// <param name="direction">这一段的飞行方向。</param>
    /// <param name="elapsed">本帧的施放时点。</param>
    private bool SweepLeg(float from, float to, Vector2 direction, float elapsed)
    {
        Vector3 head = path.At(from), next = path.At(to);
        var first = new AbilityCapsule(0, head, head, Radius, null);
        var last = new AbilityCapsule(0, next, next, Radius, null);
        var block = Block(head, next);
        float frameStart = Mathf.InverseLerp(time, elapsed, Windup + from / Speed);
        float frameEnd = Mathf.InverseLerp(time, elapsed, Windup + to / Speed);
        long victim = FirstBody(first, last, bodies, previousBodies, frameStart, frameEnd, block.Fraction,
            out float earliest, out Vector3 contact);
        if (victim != 0)
        {
            Stop(contact, Mathf.Lerp(from, to, earliest), direction, Ending.Enemy);
            Strike(victim, elapsed);
            return true;
        }
        if (block.Fraction > 1f) return false;

        Stop(block.Point, Mathf.Lerp(from, to, block.Fraction), direction, Ending.Blocked);
        Note("弯雷挡面", stop, stoppedAt, direction, EffectEventKind.Clash, block.Tile?.tile_id ?? 0);
        return true;
    }

    internal static long FirstBody(in AbilityCapsule first, in AbilityCapsule last,
        List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> previousBodies,
        float frameStart, float frameEnd, float limit, out float earliest, out Vector3 contact)
    {
        earliest = 1f;
        contact = default;
        long victim = 0;
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out var previous)) previous = current;
            if (!AbilityPairSweep.FindWithin(first, last, previous.At(current, frameStart), previous.At(current, frameEnd),
                    0f, earliest, limit, out float fraction, out Vector3 point, out _) ||
                fraction == earliest && victim != 0 && body.Id >= victim) continue;
            earliest = fraction;
            victim = body.Id;
            contact = point;
        }
        return victim;
    }

    /// <summary>在首个触点只排一次雷伤，扣血和护盾读正式结算的回报。</summary>
    /// <param name="victim">首个接触的实际人物。</param>
    /// <param name="elapsed">发现接触的帧时点。</param>
    private void Strike(long victim, float elapsed)
    {
        Note("弯雷接触", stop, stoppedAt, stopDirection, EffectEventKind.Contact, victim);
        double queuedAt = Map.getCurWorldTime();
        pendingDamage = CombatDamageEffects.QueueContact(damage, victim, stop, 1f, result =>
        {
            if (!pendingDamage || Map != World.world) return;
            pendingDamage = false;
            if (result.SettledCount == 0) return;
            if (result.HealthLost > 0)
                ReportResult(SpellResultKind.Damage, stop, stopDirection, victim, result.HealthLost, height: stop.z);
            float settledAt = elapsed + (float)(Map.getCurWorldTime() - queuedAt);
            string phase = result.HealthLost > 0 ? "弯雷受伤" : result.ShieldAbsorbed > 0f ? "弯雷护盾吸收" : "弯雷无伤";
            Report(phase, stop, settledAt, stopDirection, victim, result.HealthLost, result.ShieldAbsorbed,
                result.HealthLost > 0 ? EffectEventKind.Damage : EffectEventKind.WorldResult,
                strength: Mathf.Max(result.HealthLost, result.ShieldAbsorbed), height: stop.z);
        });
    }
}
