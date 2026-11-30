using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ShatterFrostCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ShatterFrostV4
{
    private const SpellEventKind Stops = SpellEventKind.Expired | SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new FrostShape())
    {
        Origin = AtFoot,
        Windup = BreakAt,
        Duration = .01f,
        AfterTravel = RecoverAfter + .015f,
        Contact = new ContactRule(SpellEventKind.Actor | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Ice)],
    };

    private static Vector3 AtFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;
    private static float Reach(Vector3 size) => size.y / Mathf.Sqrt(size.x);

    private sealed class FrostShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            FrostArt art = Art(cast.Visuals, part.Step.Index);
            BodyControlLease stance = null;
            if (!part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)AtFoot)
            {
                if (!CanStart(actor)) return null;
                stance = BodyControlState.TryAcquire(actor.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                actor.stopMovement();
                if (actor.asset.can_flip && Mathf.Abs(part.Step.Forward.x) > .01f) actor.setFlip(part.Step.Forward.x > 0f);
                art.Held = true;
            }
            return new FrostControl(cast, part, art, stance, actor.current_position);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            FrostArt art = Art(cast.Visuals, part.Step.Index);
            art.Axis = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtFoot)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.49f, .44f, .22f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, .99f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Actor or SpellEventKind.Expired))
                return;
            FrostArt art = Art(world, frame.Seed);
            if (!art.Planted) return;
            if (result.Kind == SpellEventKind.Actor) art.Mark(frame, result.Point);
            else
            {
                SpellFrame held = frame;
                float finish = frame.Size.z > frame.ContactSize.z ? ShatterFrostGrandDrawing.FinishAfter : FinishAfter;
                world.KeepArt(frame.Seed, finish - art.Clock, seconds => art.Draw(held, 1f, seconds));
            }
        }

        private static FrostArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new FrostArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class FrostControl(WorldSpellCast cast, SpellInstance part, FrostArt art, BodyControlLease stance,
        Vector2 foot) : IWorldSpellControl
    {
        public bool CanRelease() =>
            (stance == null || stance.IsHeld && CanStart(cast.Caster) &&
                (cast.Caster.current_position - foot).sqrMagnitude <= .20f * .20f) &&
            cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed)
        {
            if (actor != cast.Caster || stance?.IsHeld != true) return false;
            float local = elapsed - (part.Step.Start - part.Recipe.Windup);
            bool right = Mathf.Abs(art.Axis.x) > .01f ? art.Axis.x > 0f : actor.flip;
            return ShatterFrostCast.PaintCaster(renderer, art.Axis, local,
                local < part.Recipe.Windup ? -1f : part.Recipe.Windup, right);
        }

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.LandedAge < 0f) return;
            if (!art.Planted && (next.Position.z > .035f || !art.Open(next.Position)))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return;
            }
            art.Advance(next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class FrostArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal Vector2 Axis;
        internal bool Held, Planted;
        internal float Clock;
        private Vector2 origin, previewAt;
        private Vector2 Side => new(-Axis.y, Axis.x);
        private readonly HashSet<long> touched = new();
        private Dictionary<long, Vector3> previous = new(), current = new();
        private ShatterFrostDrawing preview, drawing;
        private ShatterFrostGrandDrawing grand;
        private bool faded;

        internal bool Open(Vector2 point) => IsLand(TileAt(World.world, point)) && cast.Allows(point);

        internal void Advance(in SpellFrame frame, List<SpellContact> contacts)
        {
            if (!Planted)
            {
                Planted = true;
                origin = frame.Position;
                preview?.Dispose();
                preview = null;
                grand?.Dispose();
                grand = null;
            }
            if (Clock < FrontFor) Sweep(frame, contacts);
            Clock = frame.LandedAge;
            if (Clock >= RecoverAfter)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, origin, direction: Axis)));
        }

        private void Sweep(in SpellFrame frame, List<SpellContact> contacts)
        {
            float end = Mathf.Min(frame.LandedAge, FrontFor);
            float fraction = Mathf.InverseLerp(Clock, frame.LandedAge, end);
            float reach = Reach(frame.Size), spread = frame.Size.x;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            current.Clear();
            foreach (Actor actor in CombatTargeting.EnemiesAround(origin, ShatterFrostCast.Range *
                         Mathf.Max(1f, Mathf.Max(reach, spread)) + 2f, enemies))
            {
                if (actor.isInAir() || actor.isAffectedByLiquid() || touched.Contains(actor.id)) continue;
                Vector3 foot = SpatialActorPose.Foot(actor);
                current[actor.id] = foot;
                if (!previous.TryGetValue(actor.id, out Vector3 before)) before = foot;
                Vector3 after = Vector3.Lerp(before, foot, fraction);
                if (!Overlap(Local(before, reach, spread), Local(after, reach, spread), Clock / FrontFor, end / FrontFor,
                        out float enter, out float leave) ||
                    !FindGround(before, after, ref enter, leave, Open, out Vector3 touch)) continue;
                touched.Add(actor.id);
                contacts.Add(new SpellContact(fraction * enter,
                    new SpellEvent(SpellEventKind.Actor, touch, actor.id, direction: Axis)));
            }
            (previous, current) = (current, previous);
        }

        private Vector3 Local(Vector3 point, float reach, float spread)
        {
            Vector2 offset = (Vector2)point - origin;
            return new Vector3(Vector2.Dot(offset, Axis) / reach, Vector2.Dot(offset, Side) / spread, point.z);
        }

        internal void Mark(in SpellFrame frame, Vector3 point) =>
            Use(frame).MarkContact(point, BreakAt + Clock);

        internal void Draw(in SpellFrame frame, float charge, float after = 0f)
        {
            float size = frame.Size.z / frame.ContactSize.z;
            if (!Planted)
            {
                Vector2 anchor = (Vector2)frame.Position + Vector2.up * frame.Position.z;
                if (preview == null)
                {
                    previewAt = anchor;
                    Vector3 hand = Held ? SpatialActorPose.Hand(cast.Caster, Axis, .60f) :
                        (Vector3)(anchor + Axis * .60f) + Vector3.forward * .52f;
                    preview = new ShatterFrostDrawing(root, anchor, Axis, Side, hand, seed, static _ => true,
                        Reach(frame.ContactSize), frame.ContactSize.x);
                }
                preview.Offset(anchor - previewAt);
                preview.Draw(charge * BreakAt, -1f);
                if (Held && size > 1f)
                {
                    grand ??= new ShatterFrostGrandDrawing(root, anchor, Axis, Reach(frame.ContactSize),
                        frame.ContactSize.x, Open, new SpellAppearance(size, 0f));
                    grand.Draw(charge * BreakAt, -1f);
                }
                return;
            }
            float age = Clock + after;
            if (age <= FinishAfter) Use(frame).Draw(BreakAt + age, age);
            else if (!faded)
            {
                Use(frame).Draw(BreakAt + FinishAfter, FinishAfter);
                faded = true;
            }
            if (size <= 1f) return;
            grand ??= new ShatterFrostGrandDrawing(root, origin, Axis, Reach(frame.ContactSize), frame.ContactSize.x,
                Open, new SpellAppearance(size, 0f));
            grand.Draw(BreakAt + age, age);
        }

        private ShatterFrostDrawing Use(in SpellFrame frame) => drawing ??=
            new ShatterFrostDrawing(root, origin, Axis, Side, origin, seed, Open, Reach(frame.ContactSize),
                frame.ContactSize.x);

        public void Dispose()
        {
            preview?.Dispose();
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
