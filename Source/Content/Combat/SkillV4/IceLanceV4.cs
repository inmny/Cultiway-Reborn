using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.IceLanceCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class IceLanceV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Arrived;
    private static readonly ConditionalWeakTable<SpellInstance, Flight> flights = new();
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new LanceShape())
    {
        Origin = AtTip,
        Trajectory = Fly,
        Windup = ReleaseAt,
        Duration = ReachAt - ReleaseAt,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Ice)],
    };

    private static Vector3 AtTip(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * LaunchLead) + Vector3.forward * .50f;

    private static Vector3 Fly(in CastStep step, float age) => step.Origin + (Vector3)(step.Forward * (age * Speed));

    private sealed class Flight
    {
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Before = new();

        internal bool TryContact(WorldSpellCast cast, SpellInstance part, in SpellFrame previous, in SpellFrame next, out SpellContact found)
        {
            AbilityCapsule coreFrom = Boundary(previous.Position, previous.Forward, false, previous.Size);
            AbilityCapsule coreTo = Boundary(next.Position, next.Forward, false, next.Size);
            AbilityCapsule tipFrom = Boundary(previous.Position, previous.Forward, true, previous.Size);
            AbilityCapsule tipTo = Boundary(next.Position, next.Forward, true, next.Size);
            float closest = float.PositiveInfinity;
            Vector3 point = default;
            long actor = 0;
            foreach (var body in Bodies)
            {
                if (part.HasTouched(body.Id)) continue;
                AbilityCapsule current = body.Boundary;
                if (!Before.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
                Check(coreFrom, coreTo, prior, current, body.Id);
                Check(tipFrom, tipTo, prior, current, body.Id);
            }

            found = new SpellContact(closest, new SpellEvent(SpellEventKind.Actor, point, actor,
                direction: next.Forward));
            return actor != 0;

            void Check(in AbilityCapsule start, in AbilityCapsule end, in AbilityCapsule bodyStart,
                in AbilityCapsule bodyEnd, long id)
            {
                if (!AbilityPairSweep.Find(start, end, bodyStart, bodyEnd, out float fraction, out Vector3 contact, out _) ||
                    fraction > closest || fraction == closest && id >= actor ||
                    !cast.Allows(Vector3.Lerp(bodyStart.A, bodyEnd.A, fraction)) || !cast.Allows(contact)) return;
                closest = fraction;
                point = contact;
                actor = id;
            }
        }
    }

    private sealed class LanceShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellDirectionalFollow, ISpellPenetratingProjectile, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            Art(cast.Visuals, part.Step.Index).Part = part;

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            LanceArt art = Art(cast.Visuals, part.Step.Index);
            art.Part = part;
            if (!art.UsesHand) return;
            Vector2 delta = (Vector2)part.Step.Aim - cast.Caster.current_position;
            Vector2 forward = delta.sqrMagnitude > .0001f ? delta.normalized : part.Step.Forward;
            part.MoveOrigin(IceLanceDrawing.ChargeTip(cast.Caster, forward, ReleaseAt), forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Flight flight = flights.GetValue(part, static _ => new());
            SpellFrame previous = part.Frame;
            Vector2 centre = (previous.Position + next.Position) * .5f;
            float reach = Vector2.Distance(previous.Position, next.Position) * .5f + Length * next.Size.y + 2f;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                part.Step.TargetId);
            CombatTargeting.CaptureBodies(centre, reach, enemies, noExclusions, flight.Bodies);
            if (flight.TryContact(cast, part, previous, next, out SpellContact result))
                contacts.Add(result);
            else if (next.Age >= part.Duration)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, next.Position,
                    direction: next.Forward)));
            flight.Before.Clear();
            foreach (var body in flight.Bodies) flight.Before[body.Id] = body.Boundary;
            return part.Queries & (SpellEventKind.Obstacle | SpellEventKind.Blocked);
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            Vector3 half = new(HalfWidth * frame.Size.x, Length * .5f * frame.Size.y, HalfWidth * frame.Size.z);
            return new SpellVolume(frame.Position - (Vector3)(frame.Forward * half.y), half, frame.Forward, false);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            LanceArt art = Art(world, frame.Seed);
            float clock = ReleaseAt * frame.Progress;
            Vector3 tip = art.UsesHand ? IceLanceDrawing.ChargeTip(world.Cast.Caster, frame.Forward, clock) : frame.Position;
            Vector2 line = art.UsesHand ? (Vector2)world.Cast.Foot : art.LineOrigin;
            art.Use(world.Cast, frame).Draw(clock, tip, frame.Forward, line, art.GuideReach, frame.ContactSize);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            LanceArt art = Art(world, frame.Seed);
            art.Use(world.Cast, frame).Draw(ReleaseAt + frame.Age, frame.Position, frame.Forward,
                art.LineOrigin, art.GuideReach, frame.ContactSize);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.PenetrationContact ||
                (result.Kind & (Stops | SpellEventKind.Expired | SpellEventKind.Blocked | SpellEventKind.Obstacle)) == 0) return;
            if (result.Subject == SpellSubject.Actor && result.Kind == SpellEventKind.Blocked &&
                world.FindArt<LanceArt>(frame.Seed)?.Part.Recipe.Penetrations == 0) return;
            LanceArt art = Art(world, frame.Seed);
            IceLanceDrawing drawing = art.Use(world.Cast, frame);
            Vector3 point = result.Point;
            Vector2 forward = frame.Forward, scale = frame.ContactSize, line = art.LineOrigin;
            float clock = ReleaseAt + frame.Age, reach = art.GuideReach;
            bool hit = result.Kind == SpellEventKind.Actor;
            world.KeepArt(frame.Seed, hit ? ShatterTime : MissTime,
                age => drawing.Draw(clock + age, point, forward, line, reach, scale, clock, hit));
        }

        private static LanceArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new LanceArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class LanceArt(Transform root, int seed) : IDisposable
    {
        internal SpellInstance Part;
        internal bool UsesHand => Part.Step.World is not WorldSpellCast { Local: not null } && !Part.IsFollowUp && Part.Recipe.Origin == (OriginRule)AtTip;
        internal bool NativeFlight => UsesHand && Part.Recipe.Trajectory == (TrajectoryRule)Fly;
        internal Vector2 LineOrigin => (Vector2)Part.Step.Origin - Part.Step.Forward * (NativeFlight ? LaunchLead : 0f);
        internal float GuideReach => NativeFlight ? IceLanceCast.Range :
            Vector2.Distance(Part.Step.Origin, TipAt(ReleaseAt + Part.Duration));
        private float visual;
        private IceLanceDrawing drawing;

        private Vector3 TipAt(float clock) => Part.Recipe.Trajectory(Part.Step, Mathf.Max(0f, clock - ReleaseAt));

        internal IceLanceDrawing Use(WorldSpellCast cast, in SpellFrame frame)
        {
            float scale = frame.Size.z / frame.ContactSize.z;
            if (drawing == null || Mathf.Abs(scale - visual) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new IceLanceDrawing(root, seed, new SpellAppearance(scale, 0f), cast.Allows, TipAt);
            }
            return drawing;
        }

        public void Dispose() => drawing?.Dispose();
    }
}
