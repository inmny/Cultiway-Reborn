using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.UpdraftCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class UpdraftV4
{
    private const SpellEventKind Stops = SpellEventKind.Interrupted | SpellEventKind.Expired;

    internal static SpellRecipe Recipe { get; } = new(new WindShape())
    {
        Gesture = SpellGesture.Lift,
        Windup = GatherTime,
        Duration = .01f,
        AfterTravel = .58f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Ground | Stops, Stops),
        Effects = [new(SpellEventKind.Actor, Raise, SpellRepeat.OncePerPart)],
    };

    private static void Raise(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.Lift(context, UpdraftCast.Lift, UpdraftCast.MaxFlight);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        Actor actor = World.world.units.get(context.Result.Target);
        WindArt art = cast.Visuals.FindArt<WindArt>(context.Part.Step.Index);
        if (art == null || actor?.data == null) return;
        var request = new ActiveAbilityTarget(actor, actor.current_position, attackKingdom: cast.AttackKingdom,
            runtimeData: cast.Order.RuntimeData, worldScope: art.Scope);
        if (!TryPlan(cast.Caster, request, out float speed, out float flight)) return;
        ConstructedActorImpulse.BeginDirected(actor, Vector3.forward * speed, 0f, CombatTerrain.BodyTerrain);
        if (ConstructedActorImpulse.Owns(actor)) art.Lift(actor, speed, flight, context.Result.Direction, cast.Visuals.Clock);
    }

    private sealed class WindShape : SpellShape, IWorldSpellContacts, IWorldSpellLaunch
    {
        private static bool Eligible(WorldSpellCast cast, Actor actor) =>
            actor.isAlive() && actor.position_height <= .035f && cast.Allows(actor.current_position) &&
            HasGround(TileAt(actor.current_position)) &&
            SkillTargetRelationResolver.IsHostile(cast.Caster, actor, cast.AttackKingdom);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            WindArt art = Art(cast.Visuals, part.Step.Index);
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)SpellOrigins.AtSlot ||
                part.Recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still) return;
            Actor actor = WorldSpellEffects.ActorAtSlot(part.Step, candidate => Eligible(cast, candidate));
            if (actor == null) return;
            Vector3 foot = SpatialActorPose.Foot(actor);
            art.Fit(actor);
            part.MoveOrigin(foot, part.Step.Forward, foot, actor.id);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            WindArt art = Art(cast.Visuals, part.Step.Index);
            if (art.IsPresent)
            {
                art.Advance(cast.Visuals.Clock, contacts);
                return SpellEventKind.None;
            }
            if (art.Delivered)
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, next.Position)));
                return SpellEventKind.None;
            }
            art.Delivered = true;
            Actor actor = WorldSpellEffects.ActorAtSlot(part.Step, candidate => Eligible(cast, candidate));
            if (actor != null && next.Position.z <= .035f &&
                Vector2.Distance(actor.current_position, next.Position) <= .36f * next.Size.x)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, SpatialActorPose.Foot(actor),
                    actor.id, direction: part.Step.Forward)));
            else contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.43f, .38f, .15f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Gather(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            WindArt art = Art(world, frame.Seed);
            if (art.IsPresent) art.DrawFlight(frame, world.Clock);
            else if (!art.Delivered) art.Gather(frame, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ground || brush is not WorldSpellBrush world) return;
            WindArt art = Art(world, frame.Seed);
            Vector2 point = result.Point;
            float tail = frame.DetailScale > 1f ? .32f : DustTime;
            world.KeepArt(frame.Seed, tail, age => art.Dust(point, age / tail));
        }

        private static WindArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new WindArt(root, world.Cast));
    }

    private sealed class WindArt(Transform root, WorldSpellCast cast) : IWorldSpellSurface
    {
        internal readonly ConstructionWorldScope Scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        internal bool Delivered;
        private UpdraftDrawing drawing;
        private Actor actor;
        private ActorData identity;
        private Vector2 foot, direction;
        private float startedAt, flightTime, previousSpeed, peak, width = .48f;
        public bool IsPresent => actor != null;

        internal void Fit(Actor target) => width = Mathf.Clamp(SpatialActorPose.Height(target) * .39f, .43f, .64f);

        internal void Lift(Actor target, float speed, float flight, Vector2 facing, float now)
        {
            actor = target;
            identity = target.data;
            foot = target.current_position;
            direction = facing;
            flightTime = flight;
            startedAt = now;
            previousSpeed = speed;
            Fit(target);
        }

        internal void Advance(float now, List<SpellContact> contacts)
        {
            if (actor.data != identity || !actor.isAlive() || actor.isRekt() || IsOccupied(actor) ||
                !HasGround(TileAt(foot)) || (actor.current_position - foot).sqrMagnitude > .000001f)
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, foot)));
                return;
            }
            float height = actor.position_height;
            if (!actor.under_forces && height == 0f && peak > 0f)
            {
                Vector3 point = SpatialActorPose.Foot(actor);
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, point, actor.id, peak, direction)));
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, point)));
                return;
            }
            Vector3 velocity = ConstructedActorImpulse.Velocity(actor);
            if (!ConstructedActorImpulse.Owns(actor) || (Vector2)velocity != Vector2.zero ||
                velocity.z > previousSpeed + .001f || now - startedAt > flightTime + .12f)
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, foot)));
                return;
            }
            previousSpeed = velocity.z;
            peak = Mathf.Max(peak, height);
        }

        internal void Gather(in SpellFrame frame, float progress) =>
            Use(frame.Size.z).Gather((Vector2)frame.Position + Vector2.up * frame.Position.z,
                width, progress, GatherTime * progress);

        internal void DrawFlight(in SpellFrame frame, float now)
        {
            float elapsed = Mathf.Max(0f, now - startedAt);
            Use(frame.Size.z).Flight(foot, width, actor.position_height, Mathf.Clamp01(elapsed / flightTime), GatherTime + elapsed);
        }

        internal void Dust(Vector2 point, float progress) => drawing?.Dust(point, width, progress);

        private UpdraftDrawing Use(float visual) => drawing ??= new UpdraftDrawing(root, new SpellAppearance(visual, 0f));

        public void Dispose() => drawing?.Dispose();
    }
}
