using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class WearableGuardV4
{
    private const SpellEventKind Stops = SpellEventKind.Interrupted | SpellEventKind.Expired;

    internal static SpellRecipe Build(float lifetime, Func<Transform, WorldSpellCast, int, Guard> create) =>
        new(new GuardShape(create))
        {
            Origin = SpellOrigins.AtSource,
            Duration = .01f,
            AfterTravel = lifetime,
            Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Ground | Stops, Stops),
            Effects = [new(SpellEventKind.Actor, Attach, SpellRepeat.OncePerPart,
                emits: SpellEventKind.StatusApplied | SpellEventKind.Blocked)],
        };

    private static void Attach(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Actor actor = World.world.units.get(context.Result.Target);
        Guard guard = cast.Visuals.FindArt<Guard>(context.Part.Step.Index);
        if (actor?.data == null || guard == null || !guard.Attach(actor, context)) return;
        context.Part.HoldsStatus = guard.Holds;
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, SpatialActorPose.Foot(actor),
            actor.id, guard.Strength, context.Result.Direction));
    }

    private sealed class GuardShape(Func<Transform, WorldSpellCast, int, Guard> create) : SpellShape, IWorldSpellContacts
    {
        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            Guard guard = Art(cast.Visuals, part.Step.Index);
            if (guard.Delivered) guard.Advance(contacts);
            else
            {
                guard.Delivered = true;
                Actor actor = WorldSpellEffects.ActorAtSlot(part.Step, candidate => candidate.isAlive() &&
                    SkillTargetRelationResolver.IsFriendly(cast.Caster, candidate, cast.AttackKingdom) &&
                    cast.Allows(candidate.current_position));
                if (actor == null || (SpatialActorPose.Foot(actor) - next.Position).sqrMagnitude > .25f)
                {
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                    return SpellEventKind.None;
                }
                Vector3 foot = SpatialActorPose.Foot(actor);
                guard.Incoming = Vector3.Distance(part.Step.Origin, foot) > .3f;
                contacts.Add(new SpellContact(1f,
                    new SpellEvent(SpellEventKind.Actor, foot, actor.id, direction: next.Forward)));
            }
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.64f, .46f, .6f), frame.Size), frame.Forward, false);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame);
        }

        private Guard Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => create(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    internal abstract class Guard(WorldSpellCast cast, Dictionary<long, ISpellDamageGuard> active, float capacity)
        : IWorldSpellSurface, ISpellDamageGuard
    {
        protected readonly MapBox Map = World.world;
        protected Actor Wearer { get; private set; }
        protected long WearerId { get; private set; }
        protected float Age => (float)(Map.getCurWorldTime() - startedAt);
        protected bool Live => Map == World.world && Wearer?.data != null && Wearer.data == identity &&
            Wearer.id == WearerId && Wearer.isAlive();
        protected bool InScope => Live && cast.Order.WorldScope?.IsValid() != false && cast.Allows(Wearer.current_position);
        protected SpellEffectContext Activation;
        protected float Remaining;
        internal float Strength { get; private set; }
        internal bool Delivered, Incoming;
        public bool IsPresent => Wearer != null;
        private ActorData identity;
        private double startedAt;

        internal bool Attach(Actor actor, SpellEffectContext context)
        {
            if (!active.TryAdd(actor.id, this)) return false;
            Wearer = actor;
            WearerId = actor.id;
            identity = actor.data;
            Activation = context;
            startedAt = Map.getCurWorldTime();
            Remaining = Strength = capacity * cast.EffectScale;
            return true;
        }

        /// <summary>只允许仍在生效的原始护持实例供给寄印。</summary>
        internal bool Holds(long actor) => Live && actor == WearerId &&
            active.TryGetValue(actor, out var guard) && ReferenceEquals(guard, this);

        protected void Detach()
        {
            if (Wearer != null && active.TryGetValue(WearerId, out var current) && ReferenceEquals(current, this))
                active.Remove(WearerId);
        }

        protected bool OpenLanding(Vector2 point)
        {
            var tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            return GroundCoverageV4.OpenGround(tile) && tile.building?.isAlive() != true && cast.Allows(point);
        }

        public abstract void Absorb(ActorExtend target, BaseSimObject attacker, ref float damage);
        internal abstract void Advance(List<SpellContact> contacts);
        internal abstract void Draw(in SpellFrame frame);
        protected abstract void DisposeDrawing();

        public void Dispose()
        {
            Detach();
            DisposeDrawing();
        }
    }
}
