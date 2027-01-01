using Cultiway.Core.Visuals.ActorActions;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.EmberSickleCast;
using static Cultiway.Content.Combat.BasicSpells.EmberSickleShape;

namespace Cultiway.Content.Combat.SkillV4;

internal static class EmberSickleV4
{
    private const float Travel = ReachAt - ReleaseAt;
    private static readonly HashSet<long> noExclusions = new();
    private static readonly FlamePose[] keyframes = EmberSickleShape.Motion;

    internal static SpellRecipe Recipe { get; } = new(new SickleShape())
    {
        Origin = AtChest,
        Trajectory = SweepForward,
        Windup = ReleaseAt,
        Duration = Travel,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle, SpellEventKind.Obstacle),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private static Vector3 AtChest(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * keyframes[0].Lead) + Vector3.forward * .36f;

    private static Vector3 SweepForward(in CastStep step, float age) =>
        step.Origin + (Vector3)(step.Forward * (PoseAt(ReleaseAt + age).Lead - keyframes[0].Lead));

    private static FlamePose PoseAt(float clock)
    {
        for (int index = 1; index < keyframes.Length; index++)
            if (clock <= keyframes[index].Time) return Sample(index, clock);
        return keyframes[keyframes.Length - 1];
    }

    private static float Clock(in SpellFrame frame) => ReleaseAt + frame.Progress * Travel;

    private readonly struct Arc(FlamePose pose, Vector3 root, Vector2 forward, Vector2 side)
    {
        internal readonly FlamePose Pose = pose;
        internal readonly Vector3 Root = root;
        internal readonly Vector2 Forward = forward, Side = side;

        internal AbilityCapsule Section(int index) => Boundary(index, Pose, Root, Forward, Side);
    }

    private sealed class SickleShape : SpellShape, ISpellShadowArt, IWorldSpellLaunch, ISceneBody, IInkRim
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            ActorActionControl stance = null;
            Vector3 foot = cast.Foot;
            if (cast.Local == null && !part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)AtChest)
            {
                stance = ActorActionControl.TryStart(cast.Caster.id);
                if (stance == null) return null;
                cast.Caster.stopMovement();
            }
            return new SickleControl(cast, part, stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtChest) return;
            Vector3 foot = cast.Foot;
            Vector2 forward = (Vector2)part.Step.Aim - (Vector2)foot;
            forward = forward.sqrMagnitude > .000001f ? forward.normalized : part.Step.Forward;
            float height = Mathf.Clamp(cast.BodyHeight * .36f, .25f, .55f);
            float lead = part.Recipe.Trajectory == (TrajectoryRule)SweepForward ? keyframes[0].Lead : 0f;
            part.MoveOrigin(foot + (Vector3)(forward * lead) + Vector3.forward * height, forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.75f, .50f, .28f), frame.Size), frame.Forward, false);

        // 画稿由原术装配。每个截面依次传上表面内外两缘和外缘的下沿。
        public override void Draw(in SpellFrame frame, ISpellBrush brush) { }
        public void Trace(WorldSpellCast cast, in SpellFrame frame, bool preparing, InkPath path)
        {
            var part=cast.PartAt(frame.Seed);
            if(part==null)return;
            Arc arc=Shape(cast,part,frame,frame.ContactSize,preparing);
            for(int i=0;i<RibCount;i++)
            {
                path.Push(Point(i,arc.Pose,arc.Root,arc.Forward,arc.Side,-1,1));
                path.Push(Point(i,arc.Pose,arc.Root,arc.Forward,arc.Side,1,1));
                path.Push(Point(i,arc.Pose,arc.Root,arc.Forward,arc.Side,1,-1));
            }
        }
    }

    /// <summary>起手只展开第一帧的火腹。发出后与扫掠查询共用每一段弯曲和卷高。</summary>
    private static Arc Shape(WorldSpellCast cast,SpellInstance part,in SpellFrame frame,Vector3 size,bool preparing=false)
    {
        FlamePose pose=preparing?keyframes[0]:PoseAt(Clock(frame));
        Vector3 pivot=frame.Position;
        if (part.Recipe.Trajectory==(TrajectoryRule)SweepForward)
            pivot-=(Vector3)(frame.Forward*pose.Lead);
        else
            pose=new FlamePose(pose.Time,0,pose.Span,pose.Swell,pose.Roll,pose.Drift);
        pose=pose.Spread(size.x);
        if(preparing)
        {
            float load=Brushwork.Wind(frame.Progress,frame.Tension);
            pose=new FlamePose(pose.Time,pose.Lead*(.4f+.6f*load),pose.Span*(.22f+.78f*load),
                pose.Swell*(.35f+.65f*load),pose.Roll*load,pose.Drift*load);
        }
        bool right=Mathf.Abs(frame.Forward.x)>.01f ? frame.Forward.x>0 : cast.FacingRight;
        return new Arc(pose,pivot,frame.Forward,right?frame.Side:-frame.Side);
    }

    private sealed class SickleControl(WorldSpellCast cast, SpellInstance part, ActorActionControl stance,
        Vector3 foot) : IWorldSpellControl
    {
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly (AbilityCapsule Start, AbilityCapsule End, Bounds Area)[] strips =
            new (AbilityCapsule, AbilityCapsule, Bounds)[RibCount - 1];

        public bool CanRelease() => cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim) &&
            (stance == null || stance.IsHeld && (cast.Foot - foot).sqrMagnitude <= .0225f);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            SpellFrame start = part.Frame;
            Vector2 middle = (start.Position + next.Position) * .5f;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster?.kingdom;
            float reach = Vector2.Distance(start.Position, next.Position) * .5f +
                EmberSickleCast.Range * Mathf.Max(start.Size.x, next.Size.x) * 2.1f;
            cast.CaptureBodies(middle, reach, noExclusions, bodies, part.Step.TargetId);
            if (start.Age == 0f && previous.Count == 0) RememberBodies();
            float startFraction = 0f;
            SpellFrame before = start;
            bool ended = false;
            for (int index = 1; index < keyframes.Length - 1; index++)
            {
                float age = (keyframes[index].Time - ReleaseAt) * part.Duration / Travel;
                if (age <= start.Age || age >= next.Age) continue;
                SpellFrame boundary = part.FrameAt(part.PlannedAt(age), age);
                float at = Mathf.InverseLerp(start.Age, next.Age, age);
                ended = Sweep(before, boundary, startFraction, at, kingdom, contacts);
                if (ended) break;
                before = boundary;
                startFraction = at;
            }
            if (!ended) Sweep(before, next, startFraction, 1f, kingdom, contacts);
            RememberBodies();
        }

        private void RememberBodies()
        {
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
        }

        private bool Sweep(in SpellFrame first, in SpellFrame last, float start, float end, Kingdom kingdom,
            List<SpellContact> contacts)
        {
            Arc before = Shape(cast, part, first, first.Size), after = Shape(cast, part, last, last.Size);
            float stop = float.PositiveInfinity;
            Vector3 stopPoint = default, normal = default;
            for (int index = 0; index < strips.Length; index++)
            {
                AbilityCapsule from = before.Section(index), to = after.Section(index);
                Bounds area = AbilityContactIndex.Swept(from, to);
                strips[index] = (from, to, area);
                if (cast.Local != null) continue;
                if (FirstWall(World.world, cast.Order.WorldScope, cast.WorldAbility, from, to, area, stop,
                        out float at, out Vector3 wall, out Vector3 toward))
                    (stop, stopPoint, normal) = (at, wall, toward);
                if (ActionSimulation.TryEmberSickleBarrier(from, to, kingdom, cast.Caster.id,
                        out float barrierAt, out Vector3 barrier, out Vector3 facing) && barrierAt < stop)
                    (stop, stopPoint, normal) = (barrierAt, barrier, facing);
            }
            foreach (var body in bodies)
            {
                AbilityCapsule current = body.Boundary;
                if (!previous.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
                AbilityCapsule from = prior.At(current, start), to = prior.At(current, end);
                Bounds area = AbilityContactIndex.Swept(from, to);
                float nearest = stop;
                Vector3 point = default;
                foreach (var strip in strips)
                {
                    if (!area.Intersects(strip.Area) ||
                        !AbilityPairSweep.Find(strip.Start, strip.End, from, to,
                            out float at, out Vector3 hit, out _) || at >= nearest ||
                        !cast.Allows(hit) || !cast.Allows(Vector3.Lerp(from.A, to.A, at))) continue;
                    (nearest, point) = (at, hit);
                }
                if (nearest >= stop) continue;
                contacts.Add(new SpellContact(Mathf.Lerp(start, end, nearest),
                    new SpellEvent(SpellEventKind.Actor, point, body.Id, direction: after.Forward)));
            }
            if (stop > 1f) return false;
            contacts.Add(new SpellContact(Mathf.Lerp(start, end, stop),
                new SpellEvent(SpellEventKind.Obstacle, stopPoint, direction: normal)));
            return true;
        }

        public void Dispose() => stance?.Dispose();
    }
}
