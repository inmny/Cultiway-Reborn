using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SkySpearCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SkySpearV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;
    internal static SpellRecipe Recipe { get; } = new(new SpearShape())
    {
        Origin = AtHand,
        Trajectory = Fly,
        Windup = Windup,
        Duration = .40f,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wind)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * .55f + Vector3.forward * .45f;

    private static Vector3 Fly(in CastStep step, float age) =>
        step.Origin + (step.Aim - step.Origin).normalized * (age * Speed);

    private sealed class SpearShape : SpellShape, IInkRim, IInkBody, ISpellShadowArt, ISceneBody, IWorldSpellLaunch, ISpellPartArt
    {
        public void Trace(WorldSpellCast cast,in SpellFrame frame,bool preparing,InkPath path)
        {
            cast.Visuals.FindArt<SpearArt>(frame.Seed)?.Read(frame,preparing,path);
        }

        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            cast.Visuals.UseArt(part.Step.Index, _ => new SpearArt(cast, part, false));
        }

        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor caster = cast.Caster;
            bool byHand = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;
            ActorActionControl stance = null;
            if (cast.Local==null && byHand && part.Recipe.Count == 1)
            {
                stance = ActorActionControl.TryStart(caster.id);
                if (stance == null) return null;
                caster.stopMovement();
            }
            Vector3 aim=part.Step.Aim;
            if (cast.Local is {} local)
            {
                if (local.Find(part.Step.TargetId) is { Alive:true } person)
                    aim=person.Foot+Vector3.forward*(person.Height*.62f);
            }
            else if (WorldSpellEffects.ActorAtSlot(part.Step, actor =>
                SkillTargetRelationResolver.IsHostile(caster, actor, cast.AttackKingdom)) is {} target)
                aim=SpatialActorPose.Foot(target)+Vector3.forward*(SpatialActorPose.Height(target)*.62f);
            Vector2 delta=aim-cast.Foot;
            Vector2 facing = delta.sqrMagnitude > .0001f ? delta.normalized : part.Step.Forward;
            part.MoveOrigin(part.Step.Origin, facing, aim);
            var art = cast.Visuals.UseArt(part.Step.Index, _ => new SpearArt(cast, part, byHand));
            return new SpearControl(cast, part, art, stance);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (cast.Visuals.ContinueArt<SpearArt>(part.Step.Index) is not { } art) return;
            if (art.ByHand)
            {
                Vector3 hand = Hand(cast, part.Step.Forward, 0f, 1f);
                AimFrom(hand, part.Step.Aim, part.Step.Forward, out _, out Vector3 tip);
                part.MoveOrigin(tip, part.Step.Forward);
            }
            if (part.Recipe.Trajectory == (TrajectoryRule)Fly)
            {
                float overrun = Mathf.Clamp(SkySpearCast.Range - Vector2.Distance(cast.Foot,
                    part.Step.Aim), 0f, .48f);
                part.Duration = Mathf.Max(.01f, (Vector3.Distance(part.Step.Origin, part.Step.Aim) + overrun) / Speed);
            }
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position - (Vector3)frame.Forward * (BladeLength * .5f), new Vector3(BladeRadius,
                BladeLength * .5f, BladeRadius) * WorldSpellEffects.GroundScale(frame.Size), frame.Forward, false);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (!Config.shadows_active || brush is not WorldSpellBrush world) return;
            var axis=SpearArt.Axis(frame);
            float scale=WorldSpellEffects.GroundScale(frame.ContactSize);
            for (int j=0;j<=4;j++)
                world.Shade.Shadow(frame.Position-axis*(BladeLength*scale*j*.25f),.144f*scale,.094f*scale,.45f);
        }

        public override void DrawFeedback(in SpellFrame frame,in SpellEvent result,ISpellBrush brush)
        {
            if ((result.Kind & (Stops|SpellEventKind.Expired))==0 || brush is not WorldSpellBrush world ||
                world.FindArt<SpearArt>(frame.Seed) is not {} art) return;
            var rim=world.Spine(frame.Seed);
            rim.Begin();
            art.Read(frame,false,rim);
            rim.Push(result.Point);
            int ending=result.Kind==SpellEventKind.Actor?1:result.Kind==SpellEventKind.Expired?2:-1;
            var pose=new InkPose(InkPose.Project(frame.Position),frame.Forward,frame.Side,frame.Age,0,
                WorldSpellEffects.GroundScale(frame.ContactSize),world.Seed+frame.Seed,ground:frame.Position.y,
                working:1,path:rim,contents:ending,extrusion:new(frame.ContactSize.z,frame.DetailScale));
            world.After(Brushwork.PointTassels,pose,Pigment.Bronze,Fade,frame.DetailScale+3,world.FeedbackAge);
        }
    }

    private sealed class SpearControl(WorldSpellCast cast, SpellInstance part, SpearArt art, ActorActionControl stance)
        : IWorldSpellControl
    {
        public bool CanRelease() => stance?.IsHeld != false && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.Age >= Recovery) stance?.Dispose();
            art.Sweep(part.Frame, next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class SpearArt(WorldSpellCast cast, SpellInstance part, bool byHand) : IDisposable
    {
        internal bool ByHand => byHand;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> excluded = new();
        internal static Vector3 Axis(in SpellFrame frame) => frame.Velocity.sqrMagnitude > .0001f ? frame.Velocity.normalized :
            frame.Aim != frame.Position ? (frame.Aim - frame.Position).normalized : (Vector3)frame.Forward;

        /// <summary>从刃段往回取得矛杆和缨根。手上蓄力和离手飞行使用同一个矛尖。</summary>
        internal void Read(in SpellFrame frame,bool gather,InkPath path)
        {
            Vector3 tip=frame.Position,axis=Axis(frame);
            if(gather&&byHand)
            {
                float progress=frame.Progress;
                var hand=Hand(cast,part.Step.Forward,Mathf.Sin(progress*Mathf.PI),progress*progress);
                AimFrom(hand,part.Step.Aim,part.Step.Forward,out axis,out tip);
            }
            float scale=WorldSpellEffects.GroundScale(frame.ContactSize);
            var blade=Blade(tip,axis,scale);
            path.Push(blade.A);
            path.Push(tip);
            path.Push(blade.A-axis*(.59f+.35f*Mathf.Min(3,frame.DetailScale)));
        }

        internal void Sweep(in SpellFrame first, in SpellFrame next, List<SpellContact> contacts)
        {
            var before = Blade(first.Position, Axis(first), WorldSpellEffects.GroundScale(first.ContactSize));
            var after = Blade(next.Position, Axis(next), WorldSpellEffects.GroundScale(next.ContactSize));
            float at = float.PositiveInfinity;
            Vector3 point = default;
            SpellEventKind kind = SpellEventKind.None;
            if (ClipWall(cast, before, after, out at, out point)) kind = SpellEventKind.Obstacle;
            if (cast.Local==null && ActionSimulation.TryClipSkySpear(before,after,cast.Side,cast.AuthorId,
                out float shieldAt, out Vector3 shield) && shieldAt < at)
            {
                at = shieldAt;
                point = shield;
                kind = SpellEventKind.Blocked;
            }
            long target = 0;
            cast.CaptureBodies(next.Position,2.5f+BladeLength*WorldSpellEffects.GroundScale(next.ContactSize),
                excluded,bodies,part.Step.TargetId);
            foreach (var body in bodies)
            {
                AbilityCapsule prior = previous.TryGetValue(body.Id, out AbilityCapsule earlier) ? earlier : body.Boundary;
                if (!TryAirContact(before, after, prior, body.Boundary, out float contact, out Vector3 touch, out Vector3 foot) ||
                    contact > at || contact == at && (target == 0 || body.Id >= target) ||
                    !cast.Allows(foot) || !cast.Allows(touch)) continue;
                at = contact;
                point = touch;
                target = body.Id;
                kind = SpellEventKind.Actor;
            }
            if (kind != SpellEventKind.None)
                contacts.Add(new SpellContact(at, new SpellEvent(kind, point, target, direction: next.Forward)));
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
        }

        public void Dispose() { }
    }
}
