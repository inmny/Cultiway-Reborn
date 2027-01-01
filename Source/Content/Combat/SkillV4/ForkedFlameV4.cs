using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ForkedFlameCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ForkedFlameV4
{
    private const SpellEventKind Stops = SpellEventKind.Expired | SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new ForkShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = RecoverAt - ReleaseAt + .025f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Arrived | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private sealed class ForkShape : SpellShape, IInkBody, ISpellShadowArt, ISceneBody, IWorldSpellLaunch, IStrikeReach
    {
        // 正前方只能摸到两支火舌分开前的根部。
        public (float Min, float Max) StraightReach(Vector3 size) =>
            (RootReach, Radius * WorldSpellEffects.GroundScale(size) / Mathf.Sin(HalfAngle * Mathf.Deg2Rad));

        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            FireArt art = Art(cast.Visuals, part.Step.Index);
            art.Axis = part.Step.Forward;
            Actor actor = cast.Caster;
            Vector3 foot = cast.Foot;
            ActorActionControl stance = null;
            if (cast.Local == null && !part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
            {
                stance = ActorActionControl.TryStart(actor.id);
                if (stance == null) return null;
                actor.stopMovement();
            }
            return new FireControl(cast, part, art, stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Foot, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.33f, .35f, .23f), frame.Size), frame.Forward, false);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            // 改为远端投送时，尚未着地的火种只画本身，不能提前在出口分叉。
            if (frame.LandedAge>=0 || brush is not WorldSpellBrush world) return;
            var coal=new InkPose(InkPose.Project(frame.Position),frame.Forward,frame.Side,frame.Age,
                frame.Progress,.51f,world.Seed+frame.Seed,ground:frame.Position.y,working:1);
            world.Paint(Brushwork.Kindle,coal,Pigment.Flame,1.5f);
        }

        public override void DrawFeedback(in SpellFrame frame,in SpellEvent result,ISpellBrush brush)
        {
            if (result.Kind!=SpellEventKind.Obstacle || brush is not WorldSpellBrush world) return;
            var hit=new InkPose(InkPose.Project(result.Point),-result.DirectionOr(frame.Forward),frame.Side,
                0,0,.52f,world.Seed+frame.Seed,ground:result.Point.y);
            world.After(InkPatterns.Sparks,hit,Pigment.Flame,.23f,1.1f,world.FeedbackAge);
        }

        private static FireArt Art(WorldSpellBrush world,int index) =>
            world.UseArt(index,_=>new FireArt(world.Cast,world.Seed+index));
    }

    private sealed class FireControl(WorldSpellCast cast, SpellInstance part, FireArt art, ActorActionControl stance,
        Vector3 foot) : IWorldSpellControl
    {
        private bool Stable => stance == null || stance.IsHeld &&
            (cast.Foot - foot).sqrMagnitude <= .0225f;
        public bool CanRelease() => Stable && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (!Stable || !cast.Allows(next.Position))
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
            else if (next.LandedAge >= 0f) art.Sweep(next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class FireArt(WorldSpellCast cast,int seed) : IInkRemains
    {
        internal Vector2 Axis;
        private Branch[] branches;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly Dictionary<long, (float Fraction, Meeting Meeting)> found = new();
        private readonly HashSet<long> touched = new();
        private Vector3 foot;
        private float time=ReleaseAt;

        internal void Sweep(in SpellFrame frame, List<SpellContact> contacts)
        {
            foot=frame.Position;
            branches??=CreateBranches(Axis);
            float present = ReleaseAt + frame.LandedAge;
            float scale = WorldSpellEffects.GroundScale(frame.ContactSize);
            float reach = ForkedFlameCast.Range * scale, radius = Radius * scale;
            cast.CaptureBodies(foot, reach, touched, bodies);
            found.Clear();
            foreach (Branch branch in branches)
            {
                if (!float.IsPositiveInfinity(branch.StopAt)) continue;
                float end = Mathf.Min(present, branch.ReachAt);
                float first = branch.TipAt(time, reach, radius), last = branch.TipAt(end, reach, radius);
                bool blocked = FirstObstruction(foot, branch.Axis, last, radius, cast, out Vector3 stop, out _, out float limit);
                float cut = blocked ? Mathf.InverseLerp(first, last, limit) : float.PositiveInfinity;
                branch.Reach = blocked ? EdgeAt(limit, radius) : last + radius;
                if (blocked || end >= branch.ReachAt)
                {
                    branch.StopAt = blocked ? Mathf.Lerp(time, end, cut) : end;
                    branch.Clipped = blocked;
                    Vector3 point = blocked ? stop : At(foot, branch.Axis, reach);
                    contacts.Add(new SpellContact(Mathf.InverseLerp(time, present, branch.StopAt),
                        new SpellEvent(blocked ? SpellEventKind.Obstacle : SpellEventKind.Arrived, point, direction: branch.Axis)));
                }
                if (cut <= 0f) continue;
                var from = Shape(foot, branch.Axis, first, radius);
                var to = Shape(foot, branch.Axis, last, radius);
                Bounds bounds = AbilityContactIndex.Swept(from, to);
                foreach (var body in bodies)
                {
                    AbilityCapsule old = previous.TryGetValue(body.Id, out AbilityCapsule prior) ? prior : body.Boundary;
                    AbilityCapsule after = old.At(body.Boundary, Mathf.InverseLerp(time, present, end));
                    if (!bounds.Intersects(AbilityContactIndex.Swept(old, after)) ||
                        !AbilityPairSweep.FindWithin(from, to, old, after, 0f, 1f, cut, out float at, out Vector3 hit, out _) ||
                        !cast.Allows(hit) || !cast.Allows(Vector3.Lerp(old.A, after.A, at))) continue;
                    float clock = Mathf.Lerp(time, end, at), fraction = Mathf.InverseLerp(time, present, clock);
                    if (found.TryGetValue(body.Id, out var priorHit) && priorHit.Fraction <= fraction) continue;
                    found[body.Id] = (fraction, new Meeting(clock, hit, branch.Axis, body.Id));
                }
            }
            foreach (var pair in found.Values)
            {
                var hit = pair.Meeting;
                touched.Add(hit.Target);
                contacts.Add(new SpellContact(pair.Fraction,
                    new SpellEvent(SpellEventKind.Actor, hit.Point, hit.Target, direction: hit.Axis)));
            }
            previous.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) previous[body.Id] = body.Boundary;
            time = present;
        }

        public void Sample(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink) =>
            Picture(brush,frame,pattern,ink,false);

        public void Scatter(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink) =>
            Picture(brush,frame,pattern,ink,true);

        // 以每条火舌实扫过的距离绘制。停止的一支先退火，无需在画面层再次查询障碍。
        private void Picture(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink,bool scatter)
        {
            if (branches==null) return;
            float fade=frame.DetailScale>1f?.51f:Fade;
            float radius=Radius*WorldSpellEffects.GroundScale(frame.ContactSize);
            for (int j=0;j<branches.Length;j++)
            {
                var b=branches[j];
                if (b.Reach<=RootReach || time>=b.StopAt+fade) continue;
                var pose=new InkPose(InkPose.Project(foot+Vector3.forward*Lift),b.Axis*(b.Reach-RootReach),
                    Vector2.Perpendicular(b.Axis),time,0,radius,seed+j,new(RootReach,b.Clipped?1:0),
                    ground:foot.y,working:frame.DetailScale,section:new(Mathf.Min(b.StopAt,b.ReachAt),fade),
                    contents:j==0?1:-1,tension:frame.Tension);
                if (scatter) brush.After(pattern,pose,ink,fade,b.Reach+3,brush.FeedbackAge);
                else brush.Paint(pattern,pose,ink,b.Reach+3);
            }
        }

        public void Dispose() { }
    }
}
