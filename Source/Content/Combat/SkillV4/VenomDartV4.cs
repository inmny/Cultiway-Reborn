using Cultiway.Content.Visuals.PixelFx;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.VenomDartCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class VenomDartV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked |
        SpellEventKind.Arrived;
    private static readonly ConditionalWeakTable<SpellInstance, Flight> flights = new();
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new DartShape())
    {
        Origin = FromHand,
        Trajectory = Fly,
        Windup = ReleaseAt,
        Duration = ReachAt - ReleaseAt,
        Contact = new ContactRule(Stops, Stops),
        Effects =
        [
            WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Poison),
            new(SpellEventKind.Damage, PoisonAfterDamage, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied),
        ],
    };

    private static Vector3 FromHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * LaunchLead) + Vector3.forward * .45f;

    private static Vector3 Fly(in CastStep step, float age) => step.Origin + (Vector3)(step.Forward * (age * Speed));

    private static void PoisonAfterDamage(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellOperations.Affect(context, "poison", PoisonDuration, victim =>
        {
            if (cast.Local != null) return ApplyPoison(victim, cast.PresentAuthor, cast.CasterPower);
            if (!cast.Allows(victim.current_position) || !flights.TryGetValue(context.Part, out Flight flight)) return default;
            GetHitEvent attack = flight.Attack;
            Actor owner = attack.AttackerIsActor ? cast.ContactPerson(attack.AttackerID) : null;
            return ApplyPoison(victim, owner, attack.AttackerPowerLevel ?? 0f);
        }, PoisonPerSecond);
    }

    private sealed class Flight
    {
        internal GetHitEvent Attack;
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Before = new();
    }

    private sealed class DartShape() : InkProjectile(InkPatterns.Shard, SpellSkin.For(SpellV4Decorations.Poison)),
        IWorldSpellLaunch, IWorldSpellContacts
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromHand)
                part.MoveOrigin(LaunchCentre(cast.Caster, part.Step.Forward), part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Flight flight = flights.GetValue(part, _ => new Flight
            {
                Attack = CombatDamageEffects.PrepareDamage(cast.Caster, BaseDamage * cast.EffectScale,
                    ElementComposition.Static.Poison, damageOrigin: cast.OriginFor(part)),
            });
            SpellFrame previous = part.Frame;
            Vector3 from = previous.Position, to = next.Position;
            float radius = HeadRadius * next.Size.x;
            var first = new AbilityCapsule(0, from, from, HeadRadius * previous.Size.x, null);
            var last = new AbilityCapsule(0, to, to, radius, null);
            float nearest = FirstWall(World.world, cast.Order.WorldScope, cast.WorldAbility, next.Forward, first, last,
                out Vector3 point, out Vector3 normal);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom, part.Step.TargetId);
            Vector2 centre = (from + to) * .5f;
            CombatTargeting.CaptureBodies(centre, Vector2.Distance(from, to) * .5f + radius + 2f, enemies,
                noExclusions, flight.Bodies);
            long actor = 0;
            foreach (var body in flight.Bodies)
            {
                AbilityCapsule after = body.Boundary;
                if (!flight.Before.TryGetValue(body.Id, out AbilityCapsule before)) before = after;
                if (!AbilityPairSweep.Find(first, last, before, after, out float at, out Vector3 touch, out _) ||
                    at > nearest || at == nearest && (actor == 0 || body.Id >= actor) ||
                    !cast.Allows(touch) || !cast.Allows(Vector3.Lerp(before.A, after.A, at))) continue;
                nearest = at;
                point = touch;
                actor = body.Id;
            }
            Vector3 limit = Vector3.Lerp(from, to, Mathf.Min(1f, nearest));
            if (ActionSimulation.InterceptSpellProjectile(from, limit, radius, kingdom, cast.Caster.id,
                    flight.Attack.Damage, false, out var barrier))
            {
                Vector3 intercepted = barrier.Centre;
                Vector3 travel = to - from;
                float at = travel.sqrMagnitude > 1e-8f
                    ? Mathf.Clamp01(Vector3.Dot(intercepted - from, travel) / travel.sqrMagnitude) : 0f;
                Vector2 direction = -(Vector2)barrier.Normal;
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Blocked, barrier.Point,
                    direction: direction)));
            }
            else if (actor != 0)
                contacts.Add(new SpellContact(nearest, new SpellEvent(SpellEventKind.Actor, point, actor,
                    direction: next.Forward)));
            else if (nearest <= 1f)
                contacts.Add(new SpellContact(nearest, new SpellEvent(SpellEventKind.Obstacle, point,
                    direction: normal)));
            else if (next.Age >= part.Duration)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived,
                    to + (Vector3)(next.Forward * radius), direction: next.Forward)));
            flight.Before.Clear();
            foreach (var body in flight.Bodies) flight.Before[body.Id] = body.Boundary;
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            Vector3 half = new(HeadRadius * frame.Size.x, DartLength * .5f * frame.Size.y, HeadRadius * frame.Size.z);
            return new SpellVolume(frame.Position - (Vector3)(frame.Forward * half.y), half, frame.Forward, false);
        }
    }
}
