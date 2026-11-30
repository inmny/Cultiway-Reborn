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
using static Cultiway.Content.Combat.BasicSpells.FlameBreathCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FlameBreathV4
{
    internal static SpellRecipe Recipe { get; } = new(new BreathShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = FinishAt - ReleaseAt,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Interrupted, SpellEventKind.Interrupted),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private sealed class BreathShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            bool atCaster = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource;
            BodyControlLease stance = null;
            if (atCaster && part.Recipe.Count == 1)
            {
                stance = BodyControlState.TryAcquire(actor.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                actor.stopMovement();
            }
            float elevation = Mathf.Clamp(SpatialActorPose.Height(actor) * .73f, .20f, 1.25f);
            BreathArt art = cast.Visuals.UseArt(part.Step.Index, root => new BreathArt(root, cast, part.Step.Index,
                part.Step.Forward, elevation, part.Recipe.VisualScale, part.Recipe.GrowthSeconds));
            return new BreathControl(cast, part, art, stance, SpatialActorPose.Foot(actor));
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(SpatialActorPose.Foot(cast.Caster), part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.31f, .28f, .16f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress * ReleaseAt);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.LandedAge >= 0f ? ReleaseAt + frame.LandedAge : ReleaseAt - .001f);

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float age)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<BreathArt>(frame.Seed) is { } art)
                art.Draw(frame, age);
        }
    }

    private sealed class BreathControl(WorldSpellCast cast, SpellInstance part, BreathArt art, BodyControlLease stance,
        Vector3 atStart) : IWorldSpellControl
    {
        private bool SameFoot => stance == null || stance.IsHeld &&
            (SpatialActorPose.Foot(cast.Caster) - atStart).sqrMagnitude <= .0225f;

        public bool CanRelease() => SameFoot && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.LandedAge < 0f) return;
            float age = next.LandedAge + ReleaseAt;
            if (!cast.Allows(next.Position) || age < BodyUntil && !SameFoot)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return;
            }
            if (age >= BodyUntil) stance?.Dispose();
            art.Sweep(next, age, contacts);
        }

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed)
        {
            if (actor != cast.Caster || stance?.IsHeld != true) return false;
            Vector2 axis = part.Step.Forward;
            bool right = Mathf.Abs(axis.x) > .01f ? axis.x > 0f : actor.flip;
            return FlameBreathDrawing.PaintPose(renderer, axis, right, elapsed - (part.Step.Start - part.Recipe.Windup));
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class BreathArt(Transform root, WorldSpellCast cast, int seed, Vector2 axis, float elevation,
        float visualScale, float growth) : IDisposable
    {
        private readonly FlameBreathDrawing picture = new(root, cast.Id + seed, new SpellAppearance(visualScale, growth),
            cast.Allows);
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> touched = new();
        private readonly (AbilityCapsule Before, AbilityCapsule After, Bounds Bounds)[] sweeps =
            new (AbilityCapsule, AbilityCapsule, Bounds)[Tongues.Length];
        private readonly List<(long Target, float Time, Vector3 Point)> hits = new(), sparks = new();
        private float time = ReleaseAt;

        private Vector3 Mouth(Vector3 foot) =>
            foot + (Vector3)(axis * MouthOffset) + Vector3.forward * elevation;

        internal void Draw(in SpellFrame frame, float age)
        {
            picture.Place(Mouth(frame.Position), frame.Position, axis, 1f, WorldSpellEffects.GroundScale(frame.ContactSize));
            picture.Draw(age, sparks);
        }

        internal void Sweep(in SpellFrame frame, float age, List<SpellContact> contacts)
        {
            if (time >= CoolAt || age <= time) return;
            Vector3 mouth = Mouth(frame.Position);
            float size = WorldSpellEffects.GroundScale(frame.ContactSize);
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            CombatTargeting.CaptureBodies(frame.Position, FlameBreathCast.Range * size, enemies, touched, bodies);
            for (int index = 1; index < FlameBreathCast.Motion.Length; index++)
            {
                float first = FlameBreathCast.Motion[index - 1].Time, last = FlameBreathCast.Motion[index].Time;
                if (age < first || time >= last) continue;
                SweepTongues((tongue, when) => TongueAt(tongue, when, mouth, axis, 1f, size), time,
                    Mathf.Max(time, first), Mathf.Min(age, last), age, bodies, touched, previous, cast.Allows, sweeps, hits);
                foreach (var hit in hits)
                {
                    touched.Add(hit.Target);
                    sparks.Add(hit);
                    Vector2 outward = ((Vector2)(hit.Point - mouth)).normalized;
                    contacts.Add(new SpellContact(Mathf.InverseLerp(time, age, hit.Time),
                        new SpellEvent(SpellEventKind.Actor, hit.Point, hit.Target,
                            direction: outward == Vector2.zero ? axis : outward)));
                }
            }
            previous.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) previous[body.Id] = body.Boundary;
            time = age;
        }

        public void Dispose() => picture.Dispose();
    }
}
