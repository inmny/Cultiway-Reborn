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
    private sealed class Flight(Vector3 from, Vector3 speed, float start, float duration, KnightArrowFlight kind, bool strong, float power,int stage)
    {
        internal readonly float Start = start, Duration = duration, Power = power;
        internal readonly KnightArrowFlight Kind = kind;
        internal ArrowContacts Hits = new(kind);
        internal readonly bool Strong = strong;
        internal readonly int Stage=stage;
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
            arrows.Add(new Flight(hand, speed, age, shot.Time, kind, strong, KnightWeaponTechniques.ArrowStrength(technique.AiDamageMultiplier, stage),stage));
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
            PatchKnightArrowFollows.DrawWake(bow,point,flight.Last,forward,flight.Kind,flight.Strong,
                technique?.Accent,flight.Stage,t,scene.Casts.Ink);
            if (flight.Kind == KnightArrowFlight.Rain)
                PatchKnightArrowFollows.DrawLanding(bow, flight.At(flight.Duration), forward);
            float damage = Strength * flight.Power;
            SceneFlight.Sweep(scene, caster, flight.Last, point, flight.Hits.Sweeps ? .14f : .09f, damage, i,
                (_, _) => arrows.Remove(flight), touchesBodies: flight.Hits.CanTouch(flight.Last, point), stopsAtBody: Hit);

            bool Hit(SubWorldCombat.Fighter victim, Vector3 hit)
            {
                if (!flight.Hits.Accepts(victim.Id)) return false;
                float amount = damage * flight.Hits.Scale;
                bool stop = flight.Hits.StopsAt(victim.Id);
                if (stop) arrows.Remove(flight);
                var result = Equipped ? WorldSpellCast.Strike(scene, caster, victim, amount, ElementComposition.Static.Iron, hit)
                    : WorldSpellCast.ResolveLocal(scene, victim, amount, ElementComposition.Static.Iron, skillPower, hit, caster);
                var touch = new SpellEvent(SpellEventKind.Actor, hit, victim.Id, direction: forward);
                report?.Invoke(WorldSpellEffects.DamageResult(touch, forward, result, victim.Foot));
                return stop;
            }
            if (t >= flight.Duration) arrows.RemoveAt(i);
            else flight.Last = point;
        }
        bow.Publish();
    }
}
