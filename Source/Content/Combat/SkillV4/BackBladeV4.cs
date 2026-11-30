using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BackBladeCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class BackBladeV4
{
    private const SpellEventKind Stops = SpellEventKind.Interrupted | SpellEventKind.Expired;
    internal static SpellRecipe Recipe { get; } = new(new BladeShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = Travel + Recovery + .025f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private sealed class BladeShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            BladeArt art = Art(cast.Visuals, part.Step.Index);
            Actor actor = cast.Caster;
            Vector3 foot = SpatialActorPose.Foot(actor);
            art.Reverse = -part.Step.Forward;
            BodyControlLease stance = null;
            if (!part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
            {
                if (!CanStart(actor)) return null;
                stance = BodyControlState.TryAcquire(actor.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                actor.stopMovement();
            }
            return new BladeControl(cast, part, art, stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(SpatialActorPose.Foot(cast.Caster), part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.30f, .30f, .20f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && frame.Progress >= .45f)
                Art(world, frame.Seed).Draw(frame, 0f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, Mathf.Clamp01(frame.LandedAge / Travel));
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Actor or SpellEventKind.Damage or SpellEventKind.Obstacle or SpellEventKind.Expired))
                return;
            BladeArt art = Art(world, frame.Seed);
            if (!art.Ended) return;
            if (result.Kind == SpellEventKind.Damage && frame.Size.z > frame.ContactSize.z)
            {
                art.Open(result.Point, frame.Size.z / frame.ContactSize.z);
                world.KeepArt(frame.Seed, .70f, art.DrawAfter);
            }
            else if (result.Kind != SpellEventKind.Expired || art.Impact.Target == 0 && art.Impact.Phase == null)
                world.KeepArt(frame.Seed, Fade, art.DrawAfter);
        }

        private static BladeArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new BladeArt(root, world.Cast));
    }

    private sealed class BladeControl(WorldSpellCast cast, SpellInstance part, BladeArt art, BodyControlLease stance,
        Vector3 sourceFoot) : IWorldSpellControl
    {
        private bool Still => stance == null || stance.IsHeld && IsSteady(cast.Caster) &&
            (SpatialActorPose.Foot(cast.Caster) - sourceFoot).sqrMagnitude <= .10f * .10f;

        public bool CanRelease() => Still && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed)
        {
            if (actor != cast.Caster || stance?.IsHeld != true) return false;
            float time = elapsed - (part.Step.Start - part.Recipe.Windup);
            float end = art.Ended ? art.EndedAt + part.Duration + part.Recipe.Windup : -1f;
            Vector2 axis = part.Step.Forward;
            bool right = Mathf.Abs(axis.x) > .01f ? axis.x > 0f : actor.flip;
            return PaintPose(renderer, -axis, right, time, end);
        }

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (!Still || !cast.Allows(next.Position))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return;
            }
            if (next.LandedAge >= 0f) art.Sweep(part.Frame, next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class BladeArt(Transform root, WorldSpellCast cast) : IDisposable
    {
        internal Vector2 Reverse;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> excluded = new();
        private BackBladeDrawing drawing;
        private BackBladeGrandDrawing grand;
        private Vector3 foot;
        private AbilityCapsule blade;
        private float opening;
        internal Contact Impact;
        internal float EndedAt { get; private set; } = -1f;
        internal bool Ended => EndedAt >= 0f;

        private float Shoulder => SpatialActorPose.Height(cast.Caster) * .52f;

        private AbilityCapsule Steel(Vector3 position, float breadth, float open) =>
            ShapeAt(position + Vector3.forward * Shoulder, Reverse, breadth, open);

        private bool Allowed(WorldTile tile) => tile != null &&
            cast.Order.WorldScope?.Allows(cast.WorldAbility, tile) != false;

        internal void Sweep(in SpellFrame before, in SpellFrame next, List<SpellContact> contacts)
        {
            if (Ended)
            {
                if (next.LandedAge - EndedAt >= Recovery)
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, Impact.Point)));
                return;
            }
            foot = next.Position;
            float breadth = WorldSpellEffects.GroundScale(next.ContactSize);
            float previousOpen = Mathf.Clamp01(before.LandedAge / Travel);
            float nextOpen = Mathf.Clamp01(next.LandedAge / Travel);
            var from = Steel(foot, breadth, previousOpen);
            var to = Steel(foot, breadth, nextOpen);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            CombatTargeting.CaptureBodies(foot, BackBladeCast.Range, new CombatTargeting.CastEnemies(cast.Caster.id, kingdom),
                excluded, bodies);
            Contact hit = FirstContact(from, to, foot, Reverse, 0f, 1f, World.world, kingdom,
                cast.Caster.id, Allowed, bodies, previous);
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
            if (hit.Fraction <= 1f)
            {
                blade = from.At(to, hit.Fraction);
                opening = Mathf.Lerp(previousOpen, nextOpen, hit.Fraction);
                Impact = hit;
                EndedAt = Mathf.Lerp(Mathf.Max(0f, before.LandedAge), next.LandedAge, hit.Fraction);
                SpellEventKind kind = hit.Target == 0 ? SpellEventKind.Obstacle : SpellEventKind.Actor;
                contacts.Add(new SpellContact(hit.Fraction, new SpellEvent(kind, hit.Point, hit.Target, direction: Reverse)));
            }
            else if (nextOpen >= 1f)
            {
                blade = to;
                opening = 1f;
                Impact = new Contact(1f, Tip(to), Reverse);
                EndedAt = next.LandedAge;
            }
        }

        internal void Draw(in SpellFrame frame, float opened)
        {
            if (Ended) return;
            Vector3 position = frame.Position;
            Use(position).Draw(Steel(position, WorldSpellEffects.GroundScale(frame.ContactSize), opened), opened, -1f, default);
        }

        internal void Open(Vector3 contact, float size)
        {
            grand = new BackBladeGrandDrawing(root, foot, Reverse, new SpellAppearance(size, .24f));
            grand.Open(contact);
        }

        internal void DrawAfter(float age)
        {
            Use(foot).Draw(blade, opening, age, Impact);
            grand?.Draw(age);
        }

        private BackBladeDrawing Use(Vector3 position)
        {
            drawing ??= new BackBladeDrawing(root, position, Shoulder, Reverse);
            drawing.Place(position, true);
            return drawing;
        }

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
