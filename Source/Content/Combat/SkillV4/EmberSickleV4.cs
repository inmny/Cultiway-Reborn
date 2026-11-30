using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using SickleTouch = Cultiway.Content.Combat.BasicSpells.EmberSickleCast.Touch;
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

    private sealed class SickleShape : SpellShape, IWorldSpellLaunch, IWorldSpellBody
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            BodyControlLease stance = null;
            Vector3 foot = SpatialActorPose.Foot(cast.Caster);
            if (!part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)AtChest)
            {
                stance = BodyControlState.TryAcquire(cast.Caster.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                cast.Caster.stopMovement();
            }
            ArcArt art = Art(cast.Visuals, part.Step.Index);
            art.Part = part;
            return new SickleControl(cast, part, art, stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtChest) return;
            Vector3 foot = SpatialActorPose.Foot(cast.Caster);
            Vector2 forward = (Vector2)part.Step.Aim - (Vector2)foot;
            forward = forward.sqrMagnitude > .000001f ? forward.normalized : part.Step.Forward;
            float height = Mathf.Clamp(SpatialActorPose.Height(cast.Caster) * .36f, .25f, .55f);
            float lead = part.Recipe.Trajectory == (TrajectoryRule)SweepForward ? keyframes[0].Lead : 0f;
            part.MoveOrigin(foot + (Vector3)(forward * lead) + Vector3.forward * height, forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.75f, .50f, .28f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(world.Cast, frame, frame.Progress * ReleaseAt, false, Fade);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(world.Cast, frame, Clock(frame), false, Fade);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Expired or SpellEventKind.Obstacle))
                return;
            ArcArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            float clock = Clock(frame), duration = frame.Size.z > frame.ContactSize.z * 3f ? .69f : Fade;
            world.KeepArt(frame.Seed, duration, age => art.Draw(world.Cast, stopped, clock + age, true, duration));
        }

        private static ArcArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new ArcArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class SickleControl(WorldSpellCast cast, SpellInstance part, ArcArt art, BodyControlLease stance,
        Vector3 foot) : IWorldSpellControl
    {
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly (AbilityCapsule Start, AbilityCapsule End, Bounds Area)[] strips =
            new (AbilityCapsule, AbilityCapsule, Bounds)[RibCount - 1];

        public bool CanRelease() => cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim) &&
            (stance == null || stance.IsHeld && (SpatialActorPose.Foot(cast.Caster) - foot).sqrMagnitude <= .0225f);

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed) =>
            actor == cast.Caster && stance?.IsHeld == true &&
            PaintSwing(renderer, part.Step.Forward, art.Facing(cast, part.Step.Forward),
                elapsed - (part.Step.Start - ReleaseAt));

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            SpellFrame start = part.Frame;
            Vector2 middle = (start.Position + next.Position) * .5f;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom, part.Step.TargetId);
            float reach = Vector2.Distance(start.Position, next.Position) * .5f +
                EmberSickleCast.Range * Mathf.Max(start.Size.x, next.Size.x) * 2.1f;
            CombatTargeting.CaptureBodies(middle, reach, enemies, noExclusions, bodies);
            if (start.Age == 0f && previous.Count == 0) RememberBodies();
            float startFraction = 0f;
            SpellFrame before = start;
            bool ended = false;
            for (int index = 1; index < keyframes.Length - 1; index++)
            {
                float age = (keyframes[index].Time - ReleaseAt) * part.Duration / Travel;
                if (age <= start.Age || age >= next.Age) continue;
                SpellFrame boundary = part.FrameAt(part.Recipe.Trajectory(part.Step, age), age);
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
            Arc before = art.Shape(cast, first, first.Size), after = art.Shape(cast, last, last.Size);
            float stop = float.PositiveInfinity;
            Vector3 stopPoint = default, normal = default;
            for (int index = 0; index < strips.Length; index++)
            {
                AbilityCapsule from = before.Section(index), to = after.Section(index);
                Bounds area = AbilityContactIndex.Swept(from, to);
                strips[index] = (from, to, area);
                if (FirstWall(World.world, cast.Order.WorldScope, cast.WorldAbility, from, to, area, stop,
                        out float at, out Vector3 wall, out Vector3 toward))
                    (stop, stopPoint, normal) = (at, wall, toward);
                if (ConstructedAbilityService.TryEmberSickleBarrier(from, to, kingdom, cast.Caster.id,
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
                Vector3 point = default, outward = default;
                foreach (var strip in strips)
                {
                    if (!area.Intersects(strip.Area) ||
                        !AbilityPairSweep.Find(strip.Start, strip.End, from, to,
                            out float at, out Vector3 hit, out Vector3 direction) || at >= nearest ||
                        !cast.Allows(hit) || !cast.Allows(Vector3.Lerp(from.A, to.A, at))) continue;
                    (nearest, point, outward) = (at, hit, direction);
                }
                if (nearest >= stop) continue;
                var touch = new SickleTouch(Mathf.Lerp(before.Pose.Time, after.Pose.Time, nearest), point, outward, body.Id);
                contacts.Add(new SpellContact(Mathf.Lerp(start, end, nearest),
                    new SpellEvent(SpellEventKind.Actor, point, body.Id, direction: after.Forward),
                    () => art.Touches.Add(touch)));
            }
            if (stop > 1f) return false;
            var blocked = new SickleTouch(Mathf.Lerp(before.Pose.Time, after.Pose.Time, stop), stopPoint, normal, 0L);
            contacts.Add(new SpellContact(Mathf.Lerp(start, end, stop),
                new SpellEvent(SpellEventKind.Obstacle, stopPoint, direction: normal), () =>
                {
                    art.Wall = blocked.Normal;
                    art.Touches.Add(blocked);
                }));
            return true;
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class ArcArt(Transform root, int seed) : IDisposable
    {
        internal SpellInstance Part;
        internal readonly List<SickleTouch> Touches = new();
        internal Vector3 Wall;
        private EmberSickleDrawing drawing;
        private float physical, visual;

        internal bool Facing(WorldSpellCast cast, Vector2 forward) => Mathf.Abs(forward.x) > .01f
            ? forward.x > 0f : cast.Caster.flip;

        internal Arc Shape(WorldSpellCast cast, in SpellFrame frame, Vector3 size)
        {
            FlamePose pose = PoseAt(Clock(frame));
            Vector3 pivot = frame.Position;
            if (Part.Recipe.Trajectory == (TrajectoryRule)SweepForward)
                pivot -= (Vector3)(frame.Forward * pose.Lead);
            else
                pose = new FlamePose(pose.Time, 0f, pose.Span, pose.Swell, pose.Roll, pose.Drift);
            Vector2 side = frame.Side * (Facing(cast, frame.Forward) ? 1f : -1f);
            return new Arc(pose.Spread(size.x), pivot, frame.Forward, side);
        }

        internal void Draw(WorldSpellCast cast, in SpellFrame frame, float clock, bool ended, float fade)
        {
            Arc arc = Shape(cast, frame, frame.ContactSize);
            float scale = frame.Size.z / frame.ContactSize.z;
            if (drawing == null || Mathf.Abs(physical - frame.ContactSize.x) > .025f ||
                Mathf.Abs(visual - scale) > .025f)
            {
                drawing?.Dispose();
                physical = frame.ContactSize.x;
                visual = scale;
                drawing = new EmberSickleDrawing(root, arc.Root, arc.Forward, arc.Side, seed, physical,
                    new SpellAppearance(visual, 0f));
            }
            drawing.Place(arc.Root, arc.Forward, arc.Side);
            drawing.Draw(arc.Pose, clock, ended, fade, Wall, Touches);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
