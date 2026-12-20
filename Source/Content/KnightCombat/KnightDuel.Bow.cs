using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Patch;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightDuel
{
    /// <summary>箭使用同一组离弦速度和重力，本地运动只与本场人物接触。</summary>
    private sealed class Flight(Vector3 from, Vector3 speed, float start, float duration, KnightArrowFlight kind, bool strong, float power)
    {
        internal readonly float Start = start, Duration = duration, Power = power;
        internal readonly KnightArrowFlight Kind = kind;
        internal readonly bool Strong = strong;
        private readonly Vector3 origin = from;
        internal Vector3 Last = from;
        internal Vector3 At(float t) => origin + speed * t - Vector3.forward * (.5f * SimGlobals.m.gravity * t * t);
    }

    private readonly SpellV4Cadence? cadence;
    private readonly List<Flight> arrows = new();
    private int released;
    private WorldSpellBrush bow;

    private void Shoot(Vector3 hand, KnightArrowFlight kind, float age, int stage)
    {
        hand.z = Mathf.Max(.25f, hand.z);
        int count = KnightWeaponTechniques.ArrowCount(kind, cadence);
        bool strong = KnightWeaponTechniques.StrongArrow(kind, stage);
        for (int i = 0; i < count; i++)
        {
            var shot = KnightWeaponTechniques.ArrowPath(hand, aim, kind, technique.ActiveUse.Maneuver.Range, cadence, i, count, strong);
            var speed = PatchConstructedProjectileBarrier.ArrowVelocity(hand, shot.Point, shot.Time, shot.Height);
            arrows.Add(new Flight(hand, speed, age, shot.Time, kind, strong, technique.AiDamageMultiplier * (stage == 2 ? 1.45f : 1f)));
        }
    }

    private void Fly(SubWorldCombat scene, float time, Action<SpellEvent> report)
    {
        bow.Begin(time);
        for (int i = arrows.Count - 1; i >= 0; i--)
        {
            Flight flight = arrows[i];
            float t = Mathf.Min(time - flight.Start, flight.Duration);
            Vector3 point = flight.At(t);
            Vector2 forward = ((Vector2)(point - flight.Last)).normalized;
            PatchKnightArrowFollows.DrawWake(bow, point, forward, flight.Kind, flight.Strong);
            var from = new AbilityCapsule(0, flight.Last, flight.Last, .09f, "iron");
            var to = new AbilityCapsule(0, point, point, .09f, "iron");
            float first = float.PositiveInfinity;
            SubWorldCombat.Fighter victim = null;
            Vector3 hit = default;
            foreach (var target in scene.Fighters)
            {
                if (!target.Alive || target.Allied(caster)) continue;
                var body = ActorHitBoundary.Create(target.Foot, target.Height, Vector3.zero);
                var prior = scene.Runtime == null ? body : ActorHitBoundary.Create(target.PreviousFoot, target.Height, Vector3.zero);
                if (!AbilityPairSweep.Find(from, to, prior, body, out float at, out var contact, out _) || at >= first) continue;
                first = at;
                victim = target;
                hit = contact;
            }
            float damage = Strength * flight.Power;
            var guard = scene.FindGuard?.Invoke(caster, flight.Last, point, .09f, damage);
            bool blocked = guard.HasValue && guard.Value.Fraction < first;
            Vector3 end = blocked ? guard.Value.Result.Point : victim != null ? hit : point;
            if (!scene.ClearPath(flight.Last, end)) arrows.RemoveAt(i);
            else if (blocked)
            {
                guard.Value.Confirm();
                arrows.RemoveAt(i);
            }
            else if (victim != null)
            {
                var result = WorldSpellCast.ResolveLocal(scene, victim, damage, ElementComposition.Static.Iron, caster.Power, hit, caster);
                var touch = new SpellEvent(SpellEventKind.Actor, hit, victim.Id, direction: forward);
                report?.Invoke(WorldSpellEffects.DamageResult(touch, forward, result, victim.Foot));
                arrows.RemoveAt(i);
            }
            else if (t >= flight.Duration) arrows.RemoveAt(i);
            else flight.Last = point;
        }
        bow.Publish();
    }
}
