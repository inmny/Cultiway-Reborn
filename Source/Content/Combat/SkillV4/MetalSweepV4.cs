using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.MetalSweepCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class MetalSweepV4
{
    internal static SpellRecipe Recipe { get; } = new(new EdgeShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = GrandEnd - ReleaseAt,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Interrupted, SpellEventKind.Interrupted),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private sealed class EdgeShape : SpellShape, IWorldSpellBody
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            Vector3 foot = SpatialActorPose.Foot(actor);
            bool local = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource;
            bool right = Mathf.Abs(part.Step.Forward.x) > .01f ? part.Step.Forward.x > 0f : actor.flip;
            BodyControlLease stance = null;
            if (local && part.Recipe.Count == 1)
            {
                stance = BodyControlState.TryAcquire(actor.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                actor.stopMovement();
                part.MoveOrigin(foot, part.Step.Forward);
            }
            float height = Mathf.Clamp(SpatialActorPose.Height(actor) * .48f, .42f, .67f);
            var art = cast.Visuals.UseArt(part.Step.Index, root => new EdgeArt(root, cast, part,
                height, right ? 1f : -1f));
            return new EdgeControl(cast, part, art, stance, foot);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.22f, .22f, .15f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, frame.Progress * ReleaseAt);
        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.LandedAge >= 0f ? ReleaseAt + frame.LandedAge : ReleaseAt - .001f);

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float age)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<EdgeArt>(frame.Seed) is { } art)
                art.Draw(frame.Position, age);
        }
    }

    private sealed class EdgeControl(WorldSpellCast cast, SpellInstance part, EdgeArt art, BodyControlLease stance,
        Vector3 atStart) : IWorldSpellControl
    {
        private bool SameFoot => stance == null || stance.IsHeld &&
            (SpatialActorPose.Foot(cast.Caster) - atStart).sqrMagnitude <= .0144f;

        public bool CanRelease() => SameFoot && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed)
        {
            if (actor != cast.Caster || stance?.IsHeld != true) return false;
            return MetalSweepDrawing.PaintPose(renderer, part.Step.Forward, art.Turn,
                elapsed - (part.Step.Start - part.Recipe.Windup));
        }

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            float age = ReleaseAt + next.LandedAge;
            if (age >= art.EndAt)
            {
                stance?.Dispose();
                return;
            }
            if (!SameFoot || !cast.Allows(next.Position))
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            else if (next.LandedAge >= 0f) art.Sweep(next, age, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class EdgeArt(Transform root, WorldSpellCast cast, SpellInstance part, float height, float turn)
        : IDisposable
    {
        internal float Turn => turn;
        internal float EndAt => part.Recipe.VisualScale > 1f ? GrandEnd : FinishAt;
        private readonly float size = WorldSpellEffects.GroundScale(part.Frame.ContactSize);
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> touched = new();
        private readonly List<MetalSweepCast.Contact> hits = new(), sparks = new();
        private MetalSweepDrawing drawing;
        private float time = ReleaseAt;

        internal void Draw(Vector3 point, float age)
        {
            drawing ??= new MetalSweepDrawing(root, cast.Id + part.Step.Index, MetalSweepCast.Range * size, size,
                new SpellAppearance(part.Recipe.VisualScale, part.Recipe.GrowthSeconds), cast.Allows);
            drawing.Place(point, point + Vector3.forward * height, part.Step.Forward, turn);
            drawing.Draw(age, sparks);
        }

        internal void Sweep(in SpellFrame frame, float age, List<SpellContact> contacts)
        {
            if (time >= RecoverAt || age <= time) return;
            float reach = MetalSweepCast.Range * size;
            Vector3 pivot = frame.Position + Vector3.forward * height;
            Vector2 axis = part.Step.Forward;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            CombatTargeting.CaptureBodies(frame.Position, reach, enemies, touched, bodies);
            for (int index = 1; index < SweepMotion.Length; index++)
            {
                float start = Mathf.Max(time, SweepMotion[index - 1].Time);
                float finish = Mathf.Min(age, SweepMotion[index].Time);
                if (start >= finish) continue;
                var first = BladeAt(start, pivot, axis, turn, reach, size);
                var last = BladeAt(finish, pivot, axis, turn, reach, size);
                SweepEdge(first, last, time, start, finish, age, pivot, turn, bodies, previous, touched, cast.Allows, hits);
                foreach (MetalSweepCast.Contact hit in hits)
                {
                    touched.Add(hit.Target);
                    sparks.Add(hit);
                    contacts.Add(new SpellContact(Mathf.InverseLerp(time, age, hit.Time),
                        new SpellEvent(SpellEventKind.Actor, hit.Point, hit.Target, direction: hit.Direction)));
                }
            }
            previous.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) previous[body.Id] = body.Boundary;
            time = age;
        }

        public void Dispose() => drawing?.Dispose();
    }
}
