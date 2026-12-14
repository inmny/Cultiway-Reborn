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
    private static readonly ConditionalWeakTable<SpellInstance, Flight> flights = new();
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

    private sealed class SpindleShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            SpindleArt art = Art(cast.Visuals, part.Step.Index);
            art.UsesHand = !part.IsFollowUp && !part.Recipe.FormsRing && part.Recipe.Opening.Seconds <= 0f &&
                part.Recipe.Source == null && part.Recipe.Origin == (OriginRule)AtHand;
            if (!art.UsesHand) return;
            Vector2 delta = (Vector2)part.Step.Aim - cast.Caster.current_position;
            Vector2 forward = delta.sqrMagnitude > .000001f ? delta.normalized : part.Step.Forward;
            part.MoveOrigin(HandAt(cast.Caster, forward, ReleaseAt), forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Flight flight = flights.GetValue(part, static _ => new());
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

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            SpindleArt art = Art(world, frame.Seed);
            Vector3 point = art.UsesHand
                ? HandAt(world.Cast.Caster, frame.Forward, frame.Progress * ReleaseAt) : frame.Position;
            art.Use(frame).Gather(point, frame.Forward, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Use(frame).Fly(Pose(frame, frame.ContactSize), frame.Forward, frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0 ||
                result.Kind == SpellEventKind.Interrupted) return;
            SandSpindleDrawing drawing = Art(world, frame.Seed).Use(frame);
            var pose = Pose(frame, frame.ContactSize);
            Vector2 forward = frame.Forward;
            Vector2 rebound = result.Kind == SpellEventKind.Obstacle ? result.Direction : Vector2.zero;
            Vector3 point = result.Point;
            float duration = frame.Size.z > frame.ContactSize.z ? .62f : DebrisTime;
            float impact = ReleaseAt + frame.Age;
            world.KeepArt(frame.Seed, duration, age => drawing.Break(pose, point, forward, rebound, age, duration, impact));
        }

        private static SpindleArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new SpindleArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class SpindleArt(Transform root, int seed) : IDisposable
    {
        internal bool UsesHand;
        private SandSpindleDrawing drawing;
        private float visual;

        internal SandSpindleDrawing Use(in SpellFrame frame)
        {
            float scale = frame.Size.z / frame.ContactSize.z;
            if (drawing == null || Mathf.Abs(visual - scale) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new SandSpindleDrawing(root, seed, new SpellAppearance(scale, 0f));
            }
            return drawing;
        }

        public void Dispose() => drawing?.Dispose();
    }
}
