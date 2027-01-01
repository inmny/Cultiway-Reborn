using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.IronHammerCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal static class IronHammerV4
{
    private const float Drop = LandAt - ReleaseAt;
    private const SpellEventKind Stops = SpellEventKind.Interrupted | SpellEventKind.Expired;

    internal static SpellRecipe Recipe { get; } = new(new HammerShape())
    {
        Origin = AtImpact,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = Drop + RecoverAfter + .015f,
        Contact = new ContactRule(Stops | SpellEventKind.Blocked | SpellEventKind.Ground | SpellEventKind.Actor, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private static Vector3 AtImpact(in CastAim aim, Vector3 slot) => (Vector2)aim.Source + aim.Forward * Reach;

    private sealed class HammerShape : SpellShape, IInkBody, ISpellShadowArt, ISceneBody, IWorldSpellLaunch, IStrikeReach
    {
        public (float Min, float Max) StraightReach(Vector3 size) =>
            (Mathf.Max(0f, Reach - HalfDepth * size.y), Reach + HalfDepth * size.y);

        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            Vector3 foot = cast.Foot;
            HammerArt art = Art(cast.Visuals, part.Step.Index);
            art.Forward = part.Step.Forward;
            ActorActionControl stance = null;
            if (cast.Local == null && !part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)AtImpact)
            {
                stance = ActorActionControl.TryStart(actor.id);
                if (stance == null) return null;
                actor.stopMovement();
            }
            return new HammerControl(cast, part, art, stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtImpact) return;
            Vector2 forward = cast.Local == null ? AimDirection(cast.Caster, part.Step.Aim) : part.Step.Forward;
            part.MoveOrigin((Vector2)cast.Foot + forward * Reach, forward);
            Art(cast.Visuals, part.Step.Index).Forward = forward;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(HalfWidth, HalfDepth, HeadHeight), frame.Size),
                frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            HammerArt art = Art(world, frame.Seed);
            art.Fit(frame.Position, frame.ContactSize, frame.DetailScale);
            art.Draw(frame.Progress * art.ReleaseTime, -1f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            HammerArt art = Art(world, frame.Seed);
            if (frame.LandedAge < 0f) art.Fit(frame.Position, frame.ContactSize, frame.DetailScale);
            art.Draw(art.Pose, art.After);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Ground && result.Ground is {} pad)
            {
                var axis=pad.Volume.Forward;
                var half=pad.Volume.Half;
                var imprint=new InkPose(result.Point,axis*half.y,Vector2.Perpendicular(axis)*half.x,
                    0,0,frame.DetailScale,world.Seed+frame.Seed);
                world.After(Brushwork.RecoilDust,imprint,Pigment.Rock,.39f,Max(half.x,half.y)+2,world.FeedbackAge);
                // 只在主图取当地土层的断纹。其它场地用自己实际落击的长短轴。
                if (world.Cast.Local==null)
                    GroundImpactDrawing.Play(result,new Vector2(half.y,half.x),
                        GroundImpactMarks.Fractures|GroundImpactMarks.Dust|GroundImpactMarks.Debris,
                        world.Seed+frame.Seed,world.Cast.Allows);
            }
            if (result.Kind != SpellEventKind.Expired ||
                world.FindArt<HammerArt>(frame.Seed) is not { After: >= 0f } art) return;
            float pose = art.Pose, spent = art.After;
            world.KeepArt(frame.Seed, art.TailTime - spent, elapsed => art.Draw(pose, spent + elapsed));
        }

        private static HammerArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            _ => new HammerArt(world,index,Clamp(world.Cast.BodyHeight,.75f,1.6f)));
    }

    private sealed class HammerControl(WorldSpellCast cast, SpellInstance part, HammerArt art, ActorActionControl stance,
        Vector3 foot) : IWorldSpellControl
    {
        private float previousDrop;
        private float stoppedAt = -1f;
        private Vector3 stopPoint;
        private bool BodyReady => stance == null || stance.IsHeld &&
            (cast.Foot - foot).sqrMagnitude <= .12f * .12f;

        public bool CanRelease() => BodyReady && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.LandedAge < 0f) return;
            if (stoppedAt < 0f && (!BodyReady || next.Position.z > .035f || !cast.Allows(next.Position)))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return;
            }
            art.Fit(next.Position, next.Size, part.Recipe.ArtScale);
            if (stoppedAt < 0f)
            {
                float through = Mathf.Min(next.LandedAge, Drop);
                float start = Mathf.Lerp(art.ReleaseTime, art.LandTime, previousDrop / Drop);
                art.Pose = Mathf.Lerp(art.ReleaseTime, art.LandTime, through / Drop);
                if (cast.Local == null && TryBlock(start, art.Pose, next.Size.z, out Vector3 touch))
                {
                    stoppedAt = next.LandedAge;
                    stopPoint = touch;
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Blocked, touch, direction: art.Forward)));
                }
                else if (through >= Drop)
                {
                    stoppedAt = Drop;
                    stopPoint = next.Position;
                    Strike(next, contacts);
                }
                previousDrop = through;
            }
            if (stoppedAt < 0f) return;
            art.After = next.LandedAge - stoppedAt;
            if (art.After >= RecoverAfter)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, stopPoint)));
        }

        private void Strike(in SpellFrame frame, List<SpellContact> contacts)
        {
            Vector2 point = frame.Position, axis = art.Forward;
            float depth = HalfDepth * frame.Size.y, width = HalfWidth * frame.Size.x;
            var shape = new SpellGroundFootprint(new SpellVolume(point, new Vector3(width, depth, .04f), axis, true), point);
            var ground = GroundCoverageV4.Resolve(cast, shape, part.Step.FollowPermission);
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, point, direction: axis, ground: ground)));
            foreach (var (id, target) in cast.GroundTargets(point, Mathf.Max(width, depth), false, cast.Order.Object?.getID() ?? 0L))
                if (target.z <= GroundReach && WorldSpellEffects.IncludesGround(ground, target) && GroundCoverageV4.Contains(ground.Volume, target, 0f))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, target,
                        id, direction: axis, ground: ground)));
        }

        private bool TryBlock(float from, float to, float heightScale, out Vector3 point)
        {
            point = default;
            Vector3 head = art.HammerAt(from, -1f).Head;
            float force = CombatDamageEffects.PrepareDamage(cast.Caster, BaseDamage * cast.EffectScale,
                ElementComposition.Static.Iron, damageOrigin: cast.OriginFor(part)).Damage;
            while (from < to)
            {
                float at = Mathf.Min(from + .025f, to);
                Vector3 next = art.HammerAt(at, -1f).Head;
                if (ActionSimulation.InterceptSpellProjectile(head, next, HeadHeight * heightScale,
                        cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id, force, false, out var barrier))
                {
                    Vector3 centre = barrier.Centre;
                    point = barrier.Point;
                    Vector3 step = next - head;
                    float fraction = Mathf.InverseLerp(0f, step.sqrMagnitude, Vector3.Dot(centre - head, step));
                    art.Stop(Mathf.Lerp(from, at, fraction), centre, point);
                    return true;
                }
                from = at;
                head = next;
            }
            return false;
        }

        public void Dispose() => stance?.Dispose();
    }

    /// <summary>姿态由战斗控制持有，接触和画面共用。无相机时照常举槌、下落和被截停。</summary>
    private sealed class HammerArt(WorldSpellBrush brush,int member,float bodyHeight) : IDisposable
    {
        internal Vector2 Forward;
        internal float Pose, After = -1f;
        private Vector2 forward=>Forward;
        private Vector2 side=>Vector2.Perpendicular(Forward);
        private Vector2 impact;
        private Vector3 foot,stopPoint,blockedHead;
        private float blockedPoseAt=-1,halfWidth,halfDepth,headHeight,visual;
        private const float ShaftLength=1.29f,FadeAfter=.155f;
        private bool Grand=>visual>1;
        internal float ReleaseTime=>Grand?GrandReleaseAt:ReleaseAt;
        internal float LandTime=>Grand?GrandLandAt:LandAt;
        internal float TailTime=>Grand?GrandFinishAfter:FinishAfter;

        internal void Fit(Vector3 point,Vector3 size,float scale)
        {
            bool init=visual<=0;
            visual=scale;
            if (init) Pose=ReleaseTime;
            foot=point-(Vector3)(Forward*Reach);
            impact=point;
            halfDepth=HalfDepth*size.y;
            halfWidth=HalfWidth*size.x;
            headHeight=HeadHeight*size.z;
            if (blockedPoseAt<0) stopPoint=point;
        }

        /// <summary>槌脚八角收边后的形状，底面落地时嵌在真实椭圆内。</summary>
        private static readonly Vector2[] Outline =
            [new(.93f, -.35f), new(.93f, .35f), new(.58f, .81f), new(-.58f, .81f),
             new(-.93f, .35f), new(-.93f, -.35f), new(-.58f, -.81f), new(.58f, -.81f)];

        internal void Stop(float pose, Vector3 head, Vector3 contact)
        {
            blockedPoseAt = pose;
            blockedHead = head;
            stopPoint = contact;
        }

        /// <summary>前段举槌用整块材料翻转，下砸时加速，触地后把槌脚固定在击中区中心。</summary>
        /// <param name="age">施放以来经过的世界秒数。</param>
        /// <param name="after">实际触地后经过的秒数，负值表示仍在空中。</param>
        internal (Vector3 Grip, Vector3 Head, Vector3 Axis, Vector3 Up, float Size) HammerAt(float age, float after)
        {
            if (Grand) return GrandHammerAt(age, after);
            if (after >= 0f)
            {
                float shrink = SmoothStep(0f, 1f, InverseLerp(.048f, FadeAfter, after));
                float size = Lerp(1f, .55f, shrink);
                if (blockedPoseAt >= 0f)
                {
                    var stoppedPose = HammerAt(blockedPoseAt, -1f);
                    return (blockedHead - stoppedPose.Axis * (ShaftLength * size), blockedHead,
                        stoppedPose.Axis, stoppedPose.Up, size);
                }
                Vector3 head = (Vector3)impact + Vector3.forward * (headHeight * size);
                return (head - (Vector3)forward * (ShaftLength * size), head, forward, Vector3.forward, size);
            }

            float raise = SmoothStep(0f, 1f, InverseLerp(0f, ReleaseAt, age));
            float fall = DropProgress(age);
            float tilt = Lerp(Lerp(47f, 105f, raise), 0f, fall) * Deg2Rad;
            Vector3 axis = (Vector3)forward * Cos(tilt) + Vector3.forward * Sin(tilt);
            Vector3 up = Vector3.Cross(axis, side);
            Vector3 grip = (Vector3)((Vector2)foot + forward * Lerp(.31f - .13f * raise, Reach - ShaftLength, fall));
            grip.z = Lerp(foot.z + bodyHeight * (.49f + .18f * raise), headHeight, fall);
            float growth = Lerp(.55f, 1f, SmoothStep(0f, 1f, InverseLerp(.016f, .132f, age)));
            return (grip, grip + axis * (ShaftLength * growth), axis, up, growth);
        }

        /// <summary>共用的下落进度，最后一小段行得最快。</summary>
        /// <param name="age">施放以来经过的世界秒数。</param>
        private float DropProgress(float age)
        {
            float drop = InverseLerp(ReleaseTime, LandTime, age);
            return drop * Lerp(.22f, 1f, drop);
        }

        /// <summary>从手边举起槌头，在锁定的槌脚上方翻正，再沿原碰撞入口向下沉落。</summary>
        /// <param name="age">自起手以来的秒数。</param>
        /// <param name="after">距离确认触地或受阻的秒数。负值代表尚未接触。</param>
        private (Vector3 Grip, Vector3 Head, Vector3 Axis, Vector3 Up, float Size) GrandHammerAt(float age, float after)
        {
            if (after >= 0f && blockedPoseAt >= 0f)
            {
                var stoppedPose = GrandHammerAt(blockedPoseAt, -1f);
                return (stoppedPose.Grip, blockedHead, stoppedPose.Axis, stoppedPose.Up, stoppedPose.Size);
            }

            float raise = SmoothStep(0f, 1f, InverseLerp(0f, ReleaseTime, age));
            float fall = DropProgress(age);
            float size = Min(12f,visual);
            float tilt = Sin(raise * PI * .5f) * (1f - fall) * .72f;
            Vector3 axis = (Vector3)forward * Cos(tilt) + Vector3.forward * Sin(tilt);
            Vector3 up = Vector3.Cross(axis, side);
            Vector3 grip = foot + (Vector3)forward * .40f + Vector3.forward * (bodyHeight * .68f);
            Vector3 head = (Vector3)Vector2.Lerp((Vector2)foot, impact, raise);
            head.z = Lerp(grip.z + raise * size * .86f, headHeight, fall);
            return (grip, head, axis, up, size);
        }

        internal void Draw(float age,float after)
        {
            var (grip,head,axis,up,size)=HammerAt(age,after);
            float rise=SmoothStep(0f,1f,InverseLerp(0,ReleaseTime,age));
            float weight=Grand?Lerp(.16f,1f,rise):size;
            float fade=1f-SmoothStep(0,1,InverseLerp(.07f,TailTime,after));
            float recoil=after<=0?0:Exp(-16f*after)*Sin(31f*after);
            var spine=brush.Spine(member);
            spine.Begin();
            for(int cap=-1;cap<=1;cap+=2)
            {
                float depth=cap==1?.89f:1;
                foreach (var angle in Outline)
                {
                    var layer=axis*(angle.x*halfDepth)+(Vector3)side*(angle.y*halfWidth);
                    spine.Push(head+(layer*depth+up*(headHeight*cap))*weight);
                }
            }
            spine.Push(grip+Vector3.forward*(recoil*.21f));
            spine.Push(head);
            spine.Push(stopPoint);
            var pose=new InkPose(InkPose.Project(head),Forward*halfDepth,side*halfWidth,age,
                DropProgress(age),visual,brush.Seed+member,ground:head.y,working:fade,
                section:new(rise,recoil),actionAge:after,contents:blockedPoseAt<0?0:1,path:spine);
            brush.Paint(Brushwork.FallingMaul,pose,Pigment.Bronze,4+Max(halfWidth,halfDepth)+head.z);
        }

        public void Dispose() { }
    }
}
