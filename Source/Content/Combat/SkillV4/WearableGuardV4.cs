using Cultiway.Utils.Extension;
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
            WornProtection = true,
            AfterTravel = lifetime,
            Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Ground | Stops, Stops),
            Effects = [new(SpellEventKind.Actor, Attach, SpellRepeat.OncePerPart,
                emits: SpellEventKind.StatusApplied | SpellEventKind.Blocked)],
        };

    private static void Attach(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        if (context.Part.EchoOf >= 0)
        {
            var origin = cast.Visuals.FindArt<Guard>(context.Part.EchoOf);
            if (origin?.Reinforce(context.Result.Target) == true)
                context.Emit(new SpellEvent(SpellEventKind.StatusApplied, context.Result.Point,
                    context.Result.Target, origin.Strength, context.Result.Direction));
            return;
        }
        Guard guard = cast.Visuals.FindArt<Guard>(context.Part.Step.Index);
        if (cast.Local != null)
        {
            guard?.AttachLocal(context);
            return;
        }
        Actor actor = World.world.units.get(context.Result.Target);
        if (actor?.data == null || guard == null || !guard.Attach(actor, context)) return;
        context.Part.HoldsStatus = guard.Holds;
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, SpatialActorPose.Foot(actor),
            actor.id, guard.Strength, context.Result.Direction));
    }

    private sealed class GuardShape(Func<Transform, WorldSpellCast, int, Guard> create) : SpellShape, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part) => Art(cast.Visuals, part.Step.Index);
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

    internal abstract class Guard(WorldSpellCast cast, Dictionary<long, ISpellDamageGuard> active, float capacity, float duration)
        : IWorldSpellSurface, ISpellDamageGuard, IInkPieces
    {
        protected readonly MapBox Map = World.world;
        protected Actor Wearer { get; private set; }
        protected long WearerId { get; private set; }
        protected Core.SubWorlds.Runtime.SubWorldCombat.Fighter LocalWearer { get; private set; }
        protected float Age => (float)((cast.Local?.Time ?? Map.getCurWorldTime()) - startedAt);
        protected float LocalRemaining => LocalWearer.ShieldAt(cast.Local.Time);
        protected abstract void LocalHit(Vector3 point, float absorbed);

        /// <summary>同一次施放的回响只为原护持增加一份容量，沿用原来的到期和解除。</summary>
        internal bool Reinforce(long target)
        {
            if (Age >= duration || Strength <= 0f) return false;
            if (LocalWearer != null)
            {
                if (LocalWearer.Id != target || !LocalWearer.Alive || LocalRemaining <= 0f) return false;
                if (charge == null) LocalWearer.Shield += Strength;
                else Remaining += Strength;
            }
            else
            {
                if (!Holds(target) || Available <= 0f) return false;
                Remaining += Strength;
            }
            return true;
        }

        internal void AttachLocal(SpellEffectContext context)
        {
            var wearer = cast.Local.Find(context.Result.Target);
            if (wearer == null || wearer.OnAbsorb != null) return;
            LocalWearer = wearer;
            startedAt = cast.Local.Time;
            Strength = capacity * cast.EffectScale;
            if (wearer.Person != null) wearer.Protection = Install(wearer.Person, Strength);
            else wearer.Shield = Strength;
            wearer.OnAbsorb = (amount, point) =>
            {
                LocalHit(point, amount);
                context.Emit(new SpellEvent(SpellEventKind.Blocked, point, wearer.Id, amount, Vector2.right, SpellSubject.Actor));
            };
            wearer.Apply("guard", cast.Local.Time, duration);
            context.Emit(SpellOperations.Applied(wearer, "guard", duration));
        }
        protected bool Live => Map == World.world && Wearer?.data != null && Wearer.data == identity &&
            Wearer.id == WearerId && Wearer.isAlive() && !ModClass.I.SubWorldManager.IsAway(Wearer);
        protected bool InScope => Live && cast.Order.WorldScope?.IsValid() != false && cast.Allows(Wearer.current_position);
        protected SpellEffectContext Activation;
        private Core.Combat.PersonalProtection.Charge charge;
        protected ref float Remaining => ref charge.Remaining;

        /// <summary>实际容量只存在于本人，两个世界的画稿都观察同一个数值。</summary>
        private Core.Combat.PersonalProtection.Charge Install(Actor actor, float strength)
        {
            var state = actor.GetExtend().Protection ??= new Core.Combat.PersonalProtection();
            charge = new Core.Combat.PersonalProtection.Charge { Remaining = strength, Until = startedAt + duration };
            if (active == SpiritGuardDamageHook.SpiritGuards) state.Spirit = charge;
            else state.Clay = charge;
            return charge;
        }
        public float Available => InScope && charge != null && Age < duration ? Remaining : 0f;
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
            Install(actor, Strength = capacity * cast.EffectScale);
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

        /// <summary>已附着的实甲把受护人的脚位和剩余容量交给面纹。回响增加的储备可以超过初值。</summary>
        public void Sample(WorldSpellBrush brush,in SpellFrame frame,InkPattern paint,in Pigment ink)
        {
            if(Strength<=0 || Age>=duration)return;
            bool local=LocalWearer!=null;
            float left=local ? LocalRemaining : Available;
            if(left<=0)return;
            var foot=local ? LocalWearer.Foot : SpatialActorPose.Foot(Wearer);
            float height=local ? 1f : SpatialActorPose.Height(Wearer);
            var axis=local ? frame.Forward : Wearer.flip?Vector2.left:Vector2.right;
            var pose=new InkPose(InkPose.Project(foot),axis,Vector2.Perpendicular(axis),Age,Age/duration,height,
                frame.Seed,new(left,Strength),actionAge:Age,ground:foot.y,working:Mathf.Clamp01(Age/.079f),
                tension:frame.Tension);
            brush.Paint(paint,pose,ink,2+height);
        }

        public abstract void Absorb(ActorExtend target, BaseSimObject attacker, ref float damage);
        internal abstract void Advance(List<SpellContact> contacts);
        internal abstract void Draw(in SpellFrame frame);
        protected abstract void DisposeDrawing();

        public void Dispose()
        {
            if (LocalWearer != null)
            {
                LocalWearer.Clear("guard", cast.Local.Time);
                LocalWearer.OnAbsorb = null;
                LocalWearer.Shield = 0;
            }
            Detach();
            DisposeDrawing();
        }
    }
}
