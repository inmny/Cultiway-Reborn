using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.GuideBranchCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GuideBranchV4
{
    internal static SpellRecipe Recipe { get; } = new(new GuideShape())
    {
        Origin = AtHand,
        Trajectory = Reach,
        Windup = PrepareTime,
        Duration = ReachTime,
        AfterTravel = PullTime + RecoverTime + .10f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Pulled | SpellEventKind.Blocked, SpellEventKind.None),
        Effects = [new(SpellEventKind.Actor, Pull, SpellRepeat.OncePerPart) { Meaning = new("Pull") }],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * .37f) + Vector3.forward * .45f;

    private static Vector3 Reach(in CastStep step, float age)
    {
        float reach = Mathf.SmoothStep(0f, 1f, age / ReachTime);
        return Vector3.Lerp(step.Origin, step.Aim, reach) + Vector3.forward * (.18f * Mathf.Sin(reach * Mathf.PI));
    }

    private static bool Local(SpellInstance part) => !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;

    private static void Pull(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            var sourceCast = (WorldSpellCast)context.World;
            var receiver = new SpellOperations.Recipient(sourceCast, context.Result.Target);
            if (!receiver.Alive) return;
            Vector2 origin = Local(context.Part) ? sourceCast.Foot : context.Part.Step.Origin;
            Vector2 offset = origin - (Vector2)receiver.Foot;
            float requested = Mathf.Min(offset.magnitude - BodyGap, MaxPull * sourceCast.EffectScale * receiver.Response);
            if (requested >= MinPull) SpellOperations.Slide(context, receiver, offset.normalized, requested, PullTime, MinPull,
                PullTime + .08f, pull: true);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        var hold = cast.Motion<PullMotion>(context.Part.Step.Index);
        if (hold?.Ready != true || hold.Target.id != context.Result.Target) return;
        Vector2 source = Local(context.Part) ? cast.Caster.current_position : (Vector2)context.Part.Step.Origin;
        hold.StartPull(source);
    }

    private sealed class GuideShape : SpellShape, ISpellShadowArt, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellMotion, IInkBody
    {
        private static PullMotion Track(WorldSpellCast cast,SpellInstance part)=>
            cast.Motion<PullMotion>(part.Step.Index)??cast.StartMotion(part.Step.Index,new PullMotion(cast,part));

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            var hold=Track(cast,part);
            hold.Track();
            Vector3 point = hold.Ready ? hold.ContactPoint : part.Step.Aim;
            Vector2 offset = (Vector2)point - cast.Caster.current_position;
            Vector2 axis = offset.sqrMagnitude > .0001f ? offset.normalized : part.Step.Forward;
            Vector3 start = Local(part) ? CasterHand(cast.Caster, axis) + (Vector3)(axis * .14f) + Vector3.forward * .11f
                : part.Step.Origin;
            part.MoveOrigin(start, axis, point);
        }

        public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned)
        {
            var hold=Track(cast,part);
            if (!hold.Ready || hold.Acted || part.Recipe.Trajectory != (TrajectoryRule)Reach) return planned;
            CastStep step = part.Step;
            return Reach(new CastStep(step.Origin, hold.ContactPoint, step.Forward, step.Start, step.Index),
                Mathf.Min(age, part.Duration));
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * .21f, frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            var hold=Track(cast,part);
            if (next.LandedAge < 0f) return SpellEventKind.None;
            if (hold.Acted) hold.TrackPull(next.Age, contacts);
            else
            {
                hold.Acted = true;
                float radius = WorldSpellEffects.GroundScale(next.ContactSize) * .21f;
                bool reached = hold.Ready && cast.Allows(hold.ContactPoint) &&
                    (hold.ContactPoint - next.Position).sqrMagnitude <= radius * radius;
                hold.Touch(next.Position, reached ? next.Age : -1f);
                if (reached)
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, hold.ContactPoint,
                        hold.Target.id, direction: next.Forward)));
            }
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

        private static void Paint(in SpellFrame frame, ISpellBrush brush, bool prep)
        {
            if(brush is not WorldSpellBrush world||world.Cast.PartAt(frame.Seed) is not { } part)return;
            var cast=world.Cast;
            if(cast.Local==null&&cast.Motion<PullMotion>(frame.Seed) is { } hold)
            {
                hold.Draw(frame,prep,world);
                return;
            }
            var tip=frame.Position;
            if(!prep&&cast.Local!=null&&frame.LandedAge>=0&&
                cast.Local.Find(part.Step.TargetId) is { Alive:true } unit)
                tip=unit.Foot+Vector3.forward*(unit.Height*.51f);
            Show(world,frame,prep,part.Step.Origin,tip,
                frame.LandedAge>=0?Mathf.Clamp01((frame.LandedAge-PullTime)/RecoverTime):0f,0);
        }

        internal static void Show(WorldSpellBrush world,in SpellFrame frame,bool prep,Vector3 hand,Vector3 tip,
            float release,int state)
        {
            float retract=Mathf.SmoothStep(0,1,release);
            var from=InkPose.Project(hand);
            var section=(InkPose.Project(tip)-from)*(1-retract);
            float size=Mathf.Clamp(Mathf.Sqrt(frame.DetailScale),.8f,2.89f);
            var pose=new InkPose(from,frame.Forward,frame.Side,frame.Age,prep?frame.Progress:release,size,
                world.Seed+frame.Seed,new((tip.y-hand.y)*(1-retract),frame.DetailScale),actionAge:prep?-1:frame.Age,
                ground:hand.y,working:prep?frame.Progress:1-retract,section:section,contents:state,tension:frame.Tension);
            world.Paint(Brushwork.CrookTether,pose,Pigment.WildBough,section.magnitude+2.32f*size);
        }
    }

    /// <summary>实拉、受阻和归还由本场动作持有，是否创建画布不改变受术者的自由。</summary>
    private sealed class PullMotion(WorldSpellCast cast,SpellInstance part) : IDisposable
    {
        private readonly MapBox map=World.world;
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private ActorData identity;
        private ActorActionControl stance;
        private Vector3 tip, velocity;
        private Vector2 start, end, inward;
        private float contact = -1f, recoil = -1f, requested;
        private bool settled, blocked;
        internal bool Acted;
        internal Actor Target { get; private set; }
        private bool Alive => Target?.data != null && Target.data == identity && Target.isAlive();
        private bool Owning => Alive && stance?.IsHeld == true && ConstructedActorImpulse.Owns(Target) &&
            ConstructedActorImpulse.Velocity(Target).Equals(velocity);
        internal Vector3 ContactPoint => SpatialActorPose.Foot(Target) + SidePoint(Target, part.Step.Forward);
        internal bool Ready => Alive && Accepts(Target);

        private bool Accepts(Actor actor) => CanTarget(cast.Caster,
            new ActiveAbilityTarget(actor, actor.current_position, worldScope: scope));

        internal void Track()
        {
            if (Target != null) return;
            Target = WorldSpellEffects.ActorAtSlot(part.Step, Accepts);
            identity = Target?.data;
        }

        internal void Touch(Vector3 position, float age)
        {
            contact = age;
            tip = position;
        }

        internal void StartPull(Vector2 source)
        {
            start = end = Target.current_position;
            Vector2 offset = source - start;
            inward = offset.normalized;
            requested = Mathf.Min(offset.magnitude - BodyGap,
                MaxPull * cast.EffectScale * Mathf.Clamp01(Target.GetExtend().ForceResponseScale(cast.Caster)));
            if (requested < MinPull) return;
            float distance = ClearDistance(Target, map, start, inward, requested, scope);
            blocked = distance < requested;
            if (distance < MinPull) return;
            stance = ActorActionControl.TryStart(Target.id);
            if (stance == null) return;
            end = start + inward * distance;
            velocity = (end - start) / PullTime;
            PathFinder.Instance.Cancel(Target);
            ConstructedActorImpulse.BeginDirected(Target, velocity, PullTime, CombatTerrain.BodyTerrain);
        }

        internal void TrackPull(float age, List<SpellContact> contacts)
        {
            if (recoil >= 0f) return;
            if (stance == null)
            {
                recoil = age;
                return;
            }
            bool valid = Alive && SameSide(cast.Caster, Target) && scope?.IsValid() != false &&
                Target.position_height == 0f && !Target.isInAir() && !Target.isInsideSomething() &&
                !Target.is_unconscious && !Target.isAiFrozen();
            if (Owning)
            {
                if (valid && PathOpen(Target, map, Target.current_position, end, scope))
                {
                    tip = ContactPoint;
                    return;
                }
                ConstructedActorImpulse.HoldHorizontal(Target);
                blocked |= valid;
            }
            if (valid)
            {
                end = Target.current_position;
                Vector2 change = end - start;
                float moved = Vector2.Dot(change, inward);
                settled = !Target.under_forces && stance.IsHeld && moved >= -MinPull && moved <= requested + MinPull &&
                    (change - inward * moved).sqrMagnitude <= MinPull * MinPull;
                if (settled)
                {
                    tip = ContactPoint;
                    if (moved >= MinPull)
                        contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Pulled, end, Target.id, moved, inward)));
                    blocked |= moved < requested - MinPull;
                }
            }
            stance.Dispose();
            stance = null;
            recoil = age;
            if (blocked)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Blocked, end, direction: inward)));
        }

        internal void Draw(in SpellFrame frame, bool prep,WorldSpellBrush world)
        {
            Vector2 axis = part.Step.Forward;
            Vector3 hand = cast.Local == null && Local(part) ? CasterHand(cast.Caster, axis) : part.Step.Origin;
            Vector3 head = Acted ? tip : frame.Position;
            if (prep && Local(part))
                head = hand + (Vector3)(axis * .14f) + Vector3.forward * (.03f + .08f * frame.Progress);
            float after=recoil<0?0:Mathf.Clamp01((frame.Age-recoil)/RecoverTime);
            GuideShape.Show(world,frame,prep,hand,head,after,blocked?-1:contact>=0?1:0);
        }

        public void Dispose()
        {
            if (map == World.world && Owning) ConstructedActorImpulse.HoldHorizontal(Target);
            stance?.Dispose();
        }
    }
}
