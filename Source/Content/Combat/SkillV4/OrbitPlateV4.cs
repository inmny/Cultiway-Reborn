using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.OrbitPlateCast;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed class OrbitPlateV4 : SpellShape, IInkBody, ISpellShadowArt, ISceneBody, ISceneMotion, ISpellPartArt
{
    public void Bind(WorldSpellCast cast, SpellInstance part)
    {
        cast.Visuals.UseArt(part.Step.Index, _ => new PlateArt(cast, part, part.Step.Origin,
            part.Step.Origin + Vector3.forward * .55f, 1f));
    }

    private const SpellEventKind Stop = SpellEventKind.Obstacle | SpellEventKind.Interrupted | SpellEventKind.Arrived;
    internal static SpellRecipe Recipe { get; } = new(new OrbitPlateV4())
    {
        Origin = SpellOrigins.AtSource,
        Trajectory = OrbitPath,
        Windup = ReleaseAt,
        Duration = CatchAt - ReleaseAt,
        Contact = new ContactRule(SpellEventKind.Actor | Stop, Stop),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private static Vector3 OrbitPath(in CastStep step, float age) => step.Origin;

    public bool CanSchedule(SpellRecipe recipe) => true;

    public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
    {
        Actor actor = cast.Caster;
        Vector3 foot = cast.Foot;
        bool local = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource && part.Recipe.Count == 1;
        float facing = cast.FacingRight ? 1f : -1f;
        ActorActionControl stance = null;
        if (local && cast.Local==null)
        {
            stance = ActorActionControl.TryStart(actor.id);
            if (stance == null) return null;
            actor.stopMovement();
            part.MoveOrigin(foot, Vector2.right * facing);
        }
        Vector3 anchor = part.Step.Origin;
        Vector3 hand=anchor+Vector3.forward*.55f;
        if (cast.Local==null)
        {
            actor.updatePos();
            Vector3 socket=actor.getThrowStartPosition();
            hand=anchor+new Vector3(socket.x-foot.x,0f,socket.y-foot.y-foot.z);
        }
        part.MoveOrigin(hand, part.Step.Forward);
        var drawing = cast.Visuals.UseArt(part.Step.Index, _ => new PlateArt(cast, part, anchor, hand, facing));
        return new Control(cast, part, drawing, stance, foot);
    }

    public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned) =>
        cast.Visuals.FindArt<PlateArt>(part.Step.Index)?.At(part.Recipe.Windup + age).A ?? planned;

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, Vector3.Scale(new Vector3(.31f, .17f, .07f), frame.Size), frame.Forward, true);

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<PlateArt>(frame.Seed) is { } art)
            art.Draw(frame.Progress * art.Windup);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<PlateArt>(frame.Seed) is { } art)
            art.Draw(art.Windup + frame.Age);
    }

    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if (brush is not WorldSpellBrush world ||
            result.Kind is not (SpellEventKind.Obstacle or SpellEventKind.Actor or SpellEventKind.Arrived)) return;
        var hit=new InkPose(InkPose.Project(result.Point),result.DirectionOr(frame.Forward),frame.Side,0,0,
            result.Kind==SpellEventKind.Arrived?.24f:.49f,world.Seed+frame.Seed,ground:result.Point.y);
        world.After(result.Kind==SpellEventKind.Arrived?Brushwork.Clang:InkPatterns.Sparks,
            hit,Pigment.Bronze,.18f,.86f,world.FeedbackAge);
    }

    private sealed class Control(WorldSpellCast cast, SpellInstance part, PlateArt art, ActorActionControl stance,
        Vector3 foot) : IWorldSpellControl
    {
        public bool CanRelease() => (stance == null || stance.IsHeld &&
            (cast.Foot - foot).sqrMagnitude <= .0144f) && cast.Allows(part.Step.Origin);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (!CanRelease())
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            else art.Sweep(next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class PlateArt(WorldSpellCast cast, SpellInstance part, Vector3 anchor, Vector3 hand,
        float facing) : IDisposable
    {
        internal float Windup => part.Recipe.Windup;
        private float Orbit => Windup + part.Duration * ((OrbitAt - ReleaseAt) / (CatchAt - ReleaseAt));
        private float Return => Windup + part.Duration * ((ReturnAt - ReleaseAt) / (CatchAt - ReleaseAt));
        private float Catch => Windup + part.Duration;
        private readonly float scale = WorldSpellEffects.GroundScale(part.Frame.ContactSize);
        private readonly Vector3 pivot = anchor + Vector3.forward * Mathf.Clamp(hand.z - anchor.z, .39f, .66f);
        private readonly bool native = part.Recipe.Trajectory == (TrajectoryRule)OrbitPath &&
            part.Recipe.Swarm is not { Path.Length: > 0 } && part.Recipe.FlightRoute == SpellFlightRoute.Native;
        private readonly HashSet<long> touched = new();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();

        private Vector3 PathAt(float time,float turn,float send,float fold)
        {
            if (!native) return part.PlannedAt(Mathf.Max(0,time-Windup));
            var rim=RimAt(pivot,turn,facing,scale);
            return Vector3.Lerp(Vector3.Lerp(hand,rim,send),hand,fold);
        }

        private Vector3 PathAt(float time) => PathAt(time,Mathf.InverseLerp(Orbit,Return,time),
            Mathf.InverseLerp(Windup,Orbit,time),Mathf.InverseLerp(Return,Catch,time));

        internal AbilityCapsule At(float time)
        {
            float turn=Mathf.InverseLerp(Orbit,Return,time);
            float send=Mathf.InverseLerp(Windup,Orbit,time);
            float fold=Mathf.InverseLerp(Return,Catch,time);
            return PlateAt(turn,send,fold,time,Windup,facing,PathAt(time,turn,send,fold),pivot);
        }

        internal void Sweep(in SpellFrame next, List<SpellContact> results)
        {
            float fromAge = Windup + part.Frame.Age, toAge = Windup + next.Age;
            if (toAge <= fromAge) return;
            cast.CaptureBodies(pivot,OrbitPlateCast.Radius*scale+Vector2.Distance(pivot,next.Position),
                touched,bodies,cast.Order.Object?.getID()??0L);
            int slices = Mathf.Max(1, Mathf.CeilToInt((toAge - fromAge) / ((Return - Orbit) / 12f)));
            for (int slice = 0; slice < slices; slice++)
            {
                float from = slice / (float)slices, to = (slice + 1f) / slices;
                var first = At(Mathf.Lerp(fromAge, toAge, from));
                var last = At(Mathf.Lerp(fromAge, toAge, to));
                Bounds area = AbilityContactIndex.MeasureSweep(first, last, out float speed);
                var turn = new AbilitySweepTurn(first.SweepPose, last.SweepPose);
                float stop = FirstBlock(first, last, area, cast, out Vector3 block, out _);
                foreach (var body in bodies)
                {
                    if (touched.Contains(body.Id)) continue;
                    AbilityCapsule older = previous.TryGetValue(body.Id, out var before) ? before : body.Boundary;
                    var old = older.At(body.Boundary, from);
                    var now = older.At(body.Boundary, to);
                    if (!area.Intersects(AbilityContactIndex.Swept(old, now)) ||
                        !AbilityPairSweep.FindMeasured(first, last, old, now, 0f, 1f, stop, speed, float.NaN,
                            out float at, out Vector3 hit, out _) || !cast.Allows(hit) ||
                        !cast.Allows(Vector3.Lerp(old.A, now.A, at))) continue;
                    float fraction = Mathf.Lerp(from, to, at);
                    Vector2 heading = first.Prism.VelocityTo(last.Prism, turn, hit, at);
                    touched.Add(body.Id);
                    results.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Actor, hit, body.Id, direction: heading.normalized)));
                }
                if (stop <= 1f)
                {
                    Vector2 heading = first.Prism.VelocityTo(last.Prism, turn, block, stop);
                    results.Add(new SpellContact(Mathf.Lerp(from, to, stop),
                        new SpellEvent(SpellEventKind.Obstacle, block, direction: heading.normalized)));
                    return;
                }
            }
            previous.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) previous[body.Id] = body.Boundary;
            if (native && next.Progress >= 1f)
                results.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, hand, direction: Vector2.right * -facing)));
        }

        internal void Draw(float time)
        {
            var plate=At(time);
            var world=cast.Visuals;
            var path=world.Spine(part.Step.Index);
            path.Surface(plate.Prism.Pose);
            // 留下一小段已走过的弧。异轨仍查实际招式的轨迹，绝不在没走到的一侧补整圈。
            int n=part.Recipe.ArtScale>1?12:7;
            float span=Mathf.Min(Mathf.Max(0,time-Windup),part.Duration*.29f);
            if (span>.001f)
                for (int j=1;j<=n;j++) path.Push(PathAt(time-span*j/n));
            var pose=new InkPose(InkPose.Project(plate.A),Vector2.right*facing,Vector2.up,time,
                Mathf.InverseLerp(Orbit,Return,time),Mathf.Max(scale,part.Recipe.ArtScale),world.Seed+part.Step.Index,
                ground:plate.A.y,path:path,working:Mathf.InverseLerp(.004f,.043f,time),contents:Outline.Length);
            world.Paint(Brushwork.RimmingSteel,pose,Pigment.Bronze,OrbitRadius*scale*2+2);
        }

        public void Dispose() { }
    }
}
