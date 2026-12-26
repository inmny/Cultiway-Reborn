using Cultiway.Content.Visuals.PixelFx;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SandSpindleCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SandSpindleV4
{
    private const float FormTime = FormAt - ReleaseAt;
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Arrived |
        SpellEventKind.Interrupted;
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new SpindleShape())
    {
        Origin = AtHand,
        Trajectory = FlyLow,
        Windup = ReleaseAt,
        Duration = ReachAt - ReleaseAt,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * HandLead) + Vector3.forward * SandSpindlePose.FlightHeight;

    private static Vector3 FlyLow(in CastStep step, float age)
    {
        Vector3 tip = step.Origin + (Vector3)(step.Forward * (age * Speed));
        tip.z = Mathf.Lerp(step.Origin.z, SandSpindlePose.FlightHeight, age / FormTime);
        return tip;
    }

    private static SandSpindlePose Pose(in SpellFrame frame, Vector3 size) =>
        new(frame.Position, Mathf.Lerp(.14f, 1f, frame.Age / FormTime) * size.x);

    private sealed class Flight
    {
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal Dictionary<long, AbilityCapsule> Before = new(), After = new();

        internal void Sweep(WorldSpellCast cast, in SpellFrame first, in SpellFrame last, float from, float to,
            List<SpellContact> contacts)
        {
            var begin = Solid(Pose(first, first.Size), first.Forward);
            var end = Solid(Pose(last, last.Size), last.Forward);
            var bounds = AbilityContactIndex.Swept(begin, end);
            var scope = cast.Order.WorldScope;
            WallStop wall = FirstBlock(World.world, scope, last.Forward, begin, end, bounds);
            if (FirstBody(World.world, scope, last.Forward, begin, end, bounds, Before, After, from, to,
                    wall.Fraction, out float at, out long actor, out Vector3 hit))
                contacts.Add(new SpellContact(Mathf.Lerp(from, to, at),
                    new SpellEvent(SpellEventKind.Actor, hit, actor, direction: last.Forward)));
            else if (wall.Fraction <= 1f)
                contacts.Add(new SpellContact(Mathf.Lerp(from, to, wall.Fraction),
                    new SpellEvent(SpellEventKind.Obstacle, wall.Point, wall.Tile?.tile_id ?? 0L, direction: wall.Away)));
        }
    }

    private sealed class SpindleShape() : InkProjectile(InkPatterns.Helix, SpellSkin.For(SpellV4Decorations.Earth)), IWorldSpellLaunch, IWorldSpellContacts
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            bool usesHand = !part.IsFollowUp && !part.Recipe.FormsRing && part.Recipe.Opening.Seconds <= 0f &&
                part.Recipe.Source == null && part.Recipe.Origin == (OriginRule)AtHand;
            if (!usesHand) return;
            Vector2 delta = (Vector2)part.Step.Aim - cast.Caster.current_position;
            Vector2 forward = delta.sqrMagnitude > .000001f ? delta.normalized : part.Step.Forward;
            part.MoveOrigin(HandAt(cast.Caster, forward, ReleaseAt), forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            var flight = cast.Motion<Flight>(part.Step.Index) ?? cast.StartMotion(part.Step.Index, new Flight());
            SpellFrame previous = part.Frame;
            if (previous.Age == 0f && !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand)
            {
                Actor caster = cast.Caster;
                if (!WallSparkContact.IsGrounded(World.world, caster))
                {
                    contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, previous.Position)));
                    return SpellEventKind.None;
                }
                SandSpindlePose hand = Pose(previous, previous.Size);
                Vector3 foot = new(caster.current_position.x, caster.current_position.y, hand.Tip.z);
                AbilityCapsule from = Solid(new SandSpindlePose(foot, hand.Size), previous.Forward);
                AbilityCapsule to = Solid(hand, previous.Forward);
                WallStop wall = FirstBlock(World.world, cast.Order.WorldScope, previous.Forward, from, to,
                    AbilityContactIndex.Swept(from, to));
                if (wall.Fraction <= 1f)
                {
                    contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Obstacle, wall.Point,
                        wall.Tile?.tile_id ?? 0L, direction: wall.Away)));
                    return SpellEventKind.None;
                }
            }

            Vector2 centre = (previous.Position + next.Position) * .5f;
            float reach = Vector2.Distance(previous.Position, next.Position) * .5f +
                SandSpindlePose.Length * next.Size.x + 2f;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                part.Step.TargetId);
            CaptureBodies(World.world, centre, reach, enemies, noExclusions, flight.Bodies, flight.After);
            if (previous.Age < FormTime && next.Age > FormTime)
            {
                SpellFrame formed = part.FrameAt(part.PlannedAt(FormTime), FormTime);
                float at = Mathf.InverseLerp(previous.Age, next.Age, FormTime);
                flight.Sweep(cast, previous, formed, 0f, at, contacts);
                if (contacts.Count == 0) flight.Sweep(cast, formed, next, at, 1f, contacts);
            }
            else flight.Sweep(cast, previous, next, 0f, 1f, contacts);

            if (contacts.Count == 0 && next.Age >= part.Duration)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, next.Position,
                    direction: next.Forward)));
            (flight.Before, flight.After) = (flight.After, flight.Before);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            var pose = Pose(frame, frame.Size);
            Vector3 half = new(SandSpindlePose.Width * pose.Size, SandSpindlePose.Length * .5f * pose.Size,
                SandSpindlePose.Depth * pose.Size);
            return new SpellVolume(pose.Tip - (Vector3)(frame.Forward * half.y), half, frame.Forward, false);
        }
    }
}
