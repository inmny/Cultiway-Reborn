using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.GeyserLiftCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GeyserLiftV4
{
    private const SpellEventKind Stops = SpellEventKind.Interrupted | SpellEventKind.Expired;

    internal static SpellRecipe Recipe { get; } = new(new SpringShape())
    {
        Gesture = SpellGesture.Lift,
        Windup = Windup,
        Duration = .01f,
        AfterTravel = 1.55f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Ground | Stops, Stops),
        Effects = [new(SpellEventKind.Actor, LiftBody, SpellRepeat.OncePerPart)],
    };

    private static ActiveAbilityTarget Remap(WorldSpellCast cast)
    {
        ConstructionWorldScope old = cast.Order.WorldScope;
        var scope = old == null ? null :
            new ConstructionWorldScope(old.IsValid, (_, tile) => old.Allows(cast.WorldAbility, tile));
        return new ActiveAbilityTarget(null, cast.Order.Position, worldScope: scope);
    }

    private static void LiftBody(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.Lift(context, Lift, EmptyFlight);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        var art = cast.Visuals.FindArt<SpringArt>(context.Part.Step.Index);
        Actor actor = World.world.units.get(context.Result.Target);
        if (art == null || actor?.data == null ||
            !TryLiftSpeed(World.world, cast.Caster, actor, context.Result.Point, art.Order, Gain(art.Spread), out float speed))
            return;
        ConstructedActorImpulse.BeginDirected(actor, Vector3.forward * speed, 0f, CombatTerrain.BodyTerrain);
        if (ConstructedActorImpulse.Owns(actor)) art.Watch(actor, speed);
    }

    private sealed class SpringShape : SpellShape, IWorldSpellPlacement, IWorldSpellContacts
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            AllowsGround(World.world, step.Aim, Remap(cast));

        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            SpringArt art = Art(cast.Visuals, part.Step.Index);
            if (art.IsPresent) art.Advance(cast.Visuals.Clock, next, contacts);
            else if (next.Position.z > .035f || !AllowsGround(World.world, next.Position, art.Order))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            else art.Form(next, part.Step.Forward, cast.Visuals.Clock, contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Gather(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            SpringArt art = Art(world, frame.Seed);
            if (art.IsPresent) art.Draw(frame, world.Clock);
            else art.Gather(frame, 1f);
        }

        private static SpringArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new SpringArt(root, world.Cast, (world.Cast.Id + index) % 2 == 0));
    }

    private sealed class SpringArt(Transform root, WorldSpellCast cast, bool mirror) : IWorldSpellSurface
    {
        internal readonly ActiveAbilityTarget Order = Remap(cast);
        internal float Spread { get; private set; } = 1f;
        private readonly GeyserLiftDrawing drawing = new(root, mirror);
        private GeyserLiftGrandDrawing grand;
        private Actor actor;
        private ActorData identity;
        private Vector2 foot, direction;
        private float begin, peak, height, previousSpeed;
        private bool lifted;
        public bool IsPresent { get; private set; }

        internal void Form(in SpellFrame frame, Vector2 axis, float now, List<SpellContact> contacts)
        {
            IsPresent = true;
            begin = now;
            foot = frame.Position;
            direction = axis;
            Spread = WorldSpellEffects.GroundScale(frame.ContactSize);
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            float nearest = float.PositiveInfinity;
            Actor chosen = null;
            foreach (Actor candidate in CombatTargeting.EnemiesAround(foot, Radius * Spread, enemies))
            {
                Vector2 point = candidate.current_position;
                float gap = (point - foot).sqrMagnitude;
                if (gap > nearest || gap == nearest && chosen != null && candidate.id >= chosen.id ||
                    !TryLiftSpeed(World.world, cast.Caster, candidate, point, Order, Gain(Spread), out _)) continue;
                nearest = gap;
                chosen = candidate;
            }
            if (chosen != null)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, SpatialActorPose.Foot(chosen),
                    chosen.id, direction: direction)));
        }

        internal void Watch(Actor person, float speed)
        {
            actor = person;
            identity = person.data;
            foot = person.current_position;
            previousSpeed = speed;
            lifted = true;
        }

        internal void Advance(float now, in SpellFrame next, List<SpellContact> contacts)
        {
            if (actor != null)
            {
                Vector3 velocity = ConstructedActorImpulse.Velocity(actor);
                bool same = actor.data == identity && actor.isAlive() && !actor.isInAir() &&
                    (actor.current_position - foot).sqrMagnitude <= .000001f && AllowsGround(World.world, foot, Order);
                if (same && ConstructedActorImpulse.Owns(actor) && (Vector2)velocity == Vector2.zero &&
                    velocity.z <= previousSpeed + .001f)
                {
                    previousSpeed = velocity.z;
                    height = actor.position_height;
                    peak = Mathf.Max(peak, height);
                }
                else
                {
                    if (same && !actor.under_forces && actor.position_height == 0f && peak > 0f)
                        contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground,
                            SpatialActorPose.Foot(actor), actor.id, peak, direction)));
                    height = 0f;
                    actor = null;
                }
            }
            float time = DrainTime * Mathf.Sqrt(Gain(Spread));
            if (next.DetailScale > 1f) time = Mathf.Max(time, GeyserLiftGrandDrawing.Duration);
            if (actor == null && now - begin >= time)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, foot)));
        }

        internal void Gather(in SpellFrame frame, float progress)
        {
            float radius = Radius * WorldSpellEffects.GroundScale(frame.ContactSize);
            Vector2 point = (Vector2)frame.Position + Vector2.up * frame.Position.z;
            drawing.Gather(point, radius, progress);
            Grand(frame)?.Gather(point, frame.Forward, radius, progress);
        }

        internal void Draw(in SpellFrame frame, float now)
        {
            float elapsed = now - begin, age = elapsed / Mathf.Sqrt(Gain(Spread));
            float rise = Mathf.Clamp01(age / EmptyFlight);
            float crest = lifted ? height : Lift * Gain(Spread) * 4f * rise * (1f - rise);
            if (age < DrainTime) drawing.Burst(foot, age, crest, FoldAt, DrainTime, Spread);
            else drawing.Clear();
            if (elapsed < GeyserLiftGrandDrawing.Duration) Grand(frame)?.Burst(foot, direction, Radius * Spread, elapsed, height);
            else grand?.Clear();
        }

        private GeyserLiftGrandDrawing Grand(in SpellFrame frame)
        {
            float scale = frame.DetailScale;
            return scale > 1f ? grand ??= new GeyserLiftGrandDrawing(root, new SpellAppearance(scale, 0f), mirror) : null;
        }

        public void Dispose()
        {
            drawing.Dispose();
            grand?.Dispose();
        }
    }
}
