using System.Collections.Generic;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>横弧沿固定高度扫过相邻两帧之间的真实身位和挡面。</summary>
internal sealed partial class LateralBoltCast
{
    /// <summary>附近敌人的相邻两帧身位，地面投影不参与这个查询。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>采集共用的敌我结果和包含离地高度的人体边界。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(launch, Range, enemies, excluded, bodies);

    /// <summary>保存这帧的身体边界，下一次推进时从这帧一起扫过。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>先取共用的挡面，再按实际接触时点挑第一名敌人，挡面同刻优先。</summary>
    /// <param name="elapsed">这帧的世界时点。</param>
    private void Sweep(float elapsed)
    {
        float fromAt = Mathf.Max(time, Windup), toAt = Mathf.Min(elapsed, endAt);
        Vector3 next = Vector3.MoveTowards(launch, destination, (toAt - Windup) * Speed);
        var from = new AbilityCapsule(0, head, head, Radius, null);
        var to = new AbilityCapsule(0, next, next, Radius, null);
        var block = WallSparkContact.First(Map, head, next, Radius, null, wallScope, kingdom, Source.id);
        float frameStart = Mathf.InverseLerp(time, elapsed, fromAt);
        float frameEnd = Mathf.InverseLerp(time, elapsed, toAt);
        float earliest = 1f;
        long victim = 0;
        Vector3 contact = default;

        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            if (!AbilityPairSweep.FindWithin(from, to, previous.At(current, frameStart), previous.At(current, frameEnd),
                    0f, earliest, block.Fraction, out float fraction, out Vector3 point, out _) ||
                fraction == earliest && victim != 0 && body.Id >= victim) continue;
            earliest = fraction;
            victim = body.Id;
            contact = point;
        }

        if (victim != 0)
            Strike(victim, contact, Mathf.Lerp(fromAt, toAt, earliest), elapsed);
        else if (block.Fraction <= 1f)
        {
            float at = Mathf.Lerp(fromAt, toAt, block.Fraction);
            Stop(block.Point, at, Ending.Blocked);
            Note(block.Tile?.Type is { wall: true } or { block: true } or { mountains: true } ||
                 block.Tile?.top_type is { wall: true } or { block: true } ? "横弧墙挡" : "横弧受阻",
                block.Point, at, EffectEventKind.Clash, block.Tile?.tile_id ?? 0);
        }
        else
        {
            head = next;
            if (elapsed < endAt) return;
            Stop(destination, endAt, Ending.Empty);
            Note("横弧落空", destination, endAt, EffectEventKind.Recovering);
            ReportResult(SpellResultKind.Arrived, destination, forward, height: destination.z);
        }
    }

    /// <summary>停在首个触点，只提交一次普通雷伤，并记录正式队列回报。</summary>
    /// <param name="target">第一个碰到的敌人。</param>
    /// <param name="point">雷头和身体相接的真实位置。</param>
    /// <param name="at">在相邻两帧间求得的接触时点。</param>
    /// <param name="elapsed">发现接触的帧时点，用于对齐队列回报。</param>
    private void Strike(long target, Vector3 point, float at, float elapsed)
    {
        Stop(point, at, Ending.Contact);
        Note("横弧接触", point, at, EffectEventKind.Contact, target);
        double queuedAt = Map.getCurWorldTime();
        pendingDamage = CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
        {
            if (!pendingDamage || Map != World.world) return;
            pendingDamage = false;
            if (result.SettledCount == 0) return;
            if (result.HealthLost > 0)
                ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: point.z);
            float settledAt = elapsed + (float)(Map.getCurWorldTime() - queuedAt);
            string phase = result.HealthLost > 0 ? "横弧受伤" : result.ShieldAbsorbed > 0f ? "横弧护盾吸收" : "横弧无伤";
            Report(phase, point, settledAt, forward, target, result.HealthLost, result.ShieldAbsorbed,
                result.HealthLost > 0 ? EffectEventKind.Damage : EffectEventKind.WorldResult,
                strength: Mathf.Max(result.HealthLost, result.ShieldAbsorbed), height: point.z);
        });
    }
}
