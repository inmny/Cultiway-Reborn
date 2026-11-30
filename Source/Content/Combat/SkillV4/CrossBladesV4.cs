using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CrossBladesCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class CrossBladesV4
{
    private const float Opening = MeetAt - ReleaseAt, GrandTail = 2.45f;
    private const SpellEventKind Stops = SpellEventKind.Expired | SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new CrossShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = Opening + RecoverAfter * GrandTail + .025f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private sealed class CrossShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            CrossArt art = Art(cast.Visuals, part.Step.Index);
            Actor actor = cast.Caster;
            Vector3 foot = SpatialActorPose.Foot(actor);
            art.Forward = part.Step.Forward;
            BodyControlLease stance = null;
            if (!part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
            {
                stance = BodyControlState.TryAcquire(actor.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                actor.stopMovement();
            }
            return new CrossControl(cast, part, art, stance, foot);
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
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Build(frame, frame.Progress * ReleaseAt, 0f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            CrossArt art = Art(world, frame.Seed);
            if (art.MetAt >= 0f) art.After(frame.LandedAge - art.MetAt);
            else
            {
                float opening = Mathf.Clamp01(frame.LandedAge / Opening);
                art.Build(frame, ReleaseAt + opening * Opening, opening);
            }
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Damage or SpellEventKind.Blocked or SpellEventKind.Expired)) return;
            CrossArt art = Art(world, frame.Seed);
            if (art.MetAt < 0f) return;
            if (result.Kind == SpellEventKind.Expired)
            {
                float elapsed = Mathf.Max(0f, frame.LandedAge - art.MetAt);
                float duration = art.Grand && art.DidDamage ? CrossBladesDrawing.AfterimageEnd : FadeAfter * art.Tail;
                world.KeepArt(frame.Seed, duration - elapsed, after => art.After(after + elapsed));
            }
            else
            {
                art.Impacts.Add(new BladeContact(result.Point, result.Direction));
                if (result.Kind == SpellEventKind.Damage) art.DidDamage = true;
            }
        }

        private static CrossArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new CrossArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class CrossControl(WorldSpellCast cast, SpellInstance part, CrossArt art, BodyControlLease stance,
        Vector3 foot) : IWorldSpellControl
    {
        private bool Holds => stance == null || stance.IsHeld && (SpatialActorPose.Foot(cast.Caster) - foot).sqrMagnitude <= .12f * .12f;
        public bool CanRelease() => Holds && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed)
        {
            if (actor != cast.Caster || stance?.IsHeld != true) return false;
            float clock = elapsed - (part.Step.Start - part.Recipe.Windup);
            float shrink = art.MetAt < 0f ? -1f : (clock - part.Recipe.Windup - part.Duration - art.MetAt) / art.Tail;
            Vector2 axis = part.Step.Forward;
            bool right = Mathf.Abs(axis.x) > .01f ? axis.x > 0f : actor.flip;
            return PaintPose(renderer, axis, right, clock, shrink);
        }

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (!Holds || !cast.Allows(next.Position))
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
            else if (art.MetAt >= 0f)
            {
                if (next.LandedAge - art.MetAt >= RecoverAfter * art.Tail)
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, next.Position)));
            }
            else if (next.LandedAge >= Opening) art.Strike(next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class CrossArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal Vector2 Forward;
        internal float MetAt { get; private set; } = -1f;
        internal bool DidDamage, Grand;
        internal float Tail => Grand ? GrandTail : 1f;
        internal readonly List<BladeContact> Impacts = new();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly HashSet<long> excluded = new();
        private Blade low, high;
        private CrossBladesDrawing drawing;

        private bool Allowed(WorldTile tile) => tile != null &&
            cast.Order.WorldScope?.Allows(cast.WorldAbility, tile) != false;

        private void Read(in SpellFrame frame, float open)
        {
            float span = WorldSpellEffects.GroundScale(frame.ContactSize);
            float size = frame.Size.z / frame.ContactSize.z;
            Grand = size > 1f;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            low = OpenBlade(false, Mathf.Lerp(.29f, 1f, open), frame.Position, Forward, span, World.world, kingdom,
                cast.Caster.id, Allowed);
            high = OpenBlade(true, Mathf.Lerp(.23f, 1f, open), frame.Position, Forward, span, World.world, kingdom,
                cast.Caster.id, Allowed);
            drawing ??= new CrossBladesDrawing(root, frame.Position, seed, span, new SpellAppearance(size, .24f));
            drawing.Place(frame.Position, true);
        }

        internal void Strike(in SpellFrame frame, List<SpellContact> contacts)
        {
            MetAt = frame.LandedAge;
            Read(frame, 1f);
            if (low.Block != null) contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Obstacle, low.Stop,
                direction: low.Axis)));
            if (high.Block != null) contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Obstacle, high.Stop,
                direction: high.Axis)));
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            CombatTargeting.CaptureBodies(frame.Position, CrossBladesCast.Range *
                WorldSpellEffects.GroundScale(frame.ContactSize), enemies, excluded, bodies);
            foreach (var body in bodies)
                if (cast.Allows(body.Boundary.A) &&
                    (Contact(low, body.Boundary, World.world, Allowed, out BladeContact hit) ||
                     Contact(high, body.Boundary, World.world, Allowed, out hit)))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, hit.Point, body.Id, direction: hit.Axis)));
        }

        internal void Build(in SpellFrame frame, float time, float opening)
        {
            Read(frame, opening);
            drawing.Draw(low, high, time, -1f, Impacts, -1f);
        }

        internal void After(float age) => drawing.Draw(low, high, MeetAt + age, age / Tail, Impacts, DidDamage ? age : -1f);
        public void Dispose() => drawing?.Dispose();
    }
}
