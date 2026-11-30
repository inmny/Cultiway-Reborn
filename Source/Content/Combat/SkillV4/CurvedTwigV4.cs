using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CurvedTwigCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class CurvedTwigV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked |
        SpellEventKind.Ground;
    internal static SpellRecipe Recipe { get; } = new(new TwigShape())
    {
        Origin = AtHand,
        Trajectory = Curve,
        Windup = ReleaseAt,
        Duration = FlightTime,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wood)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * StartAt) + Vector3.forward * (HalfDepth + .35f);

    private static Vector3 Curve(in CastStep step, float time)
    {
        float progress = Mathf.Clamp01(time / FlightTime);
        Vector3 point = Vector3.Lerp(step.Origin, step.Aim, progress);
        Vector2 axis = step.Forward;
        Vector2 across = new Vector2(-axis.y, axis.x) * (axis.x < 0f ? -1f : 1f);
        float bend = Mathf.Min(.8f, Vector2.Distance(step.Origin, step.Aim) * .29f);
        point += (Vector3)(across * (4f * bend * progress * (1f - progress)));
        point.z = Mathf.Lerp(step.Origin.z, step.Aim.z, progress * progress * progress);
        return point;
    }

    private sealed class TwigShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            Vector3 foot = SpatialActorPose.Foot(actor);
            BodyControlLease stance = null;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand && part.Recipe.Count == 1)
            {
                stance = BodyControlState.TryAcquire(actor.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                actor.stopMovement();
            }
            var art = cast.Visuals.UseArt(part.Step.Index, root => new TwigArt(root, cast, part));
            return new TwigControl(cast, part, art, stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Vector3 origin = part.Step.Origin, aim = part.Step.Aim;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand)
            {
                Vector3 foot = SpatialActorPose.Foot(cast.Caster);
                origin = foot + (Vector3)(part.Step.Forward * StartAt) + Vector3.forward * (HalfDepth + .35f);
                if (part.Recipe.Trajectory == (TrajectoryRule)Curve)
                    aim = (Vector2)foot + part.Step.Forward * Mathf.Clamp(Vector2.Distance(aim, foot), 1.15f, CurvedTwigCast.Range);
            }
            if (part.Recipe.Trajectory == (TrajectoryRule)Curve) aim.z = HalfDepth;
            part.MoveOrigin(origin, part.Step.Forward, aim);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.22f, .48f, HalfDepth), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<TwigArt>(frame.Seed) is { } art)
                art.Draw(frame.Progress * ReleaseAt, 0f, End.Flying, -1f, default);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<TwigArt>(frame.Seed) is { } art)
                art.Draw(ReleaseAt + frame.Age, frame.Progress, End.Flying, -1f, default);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & (Stops | SpellEventKind.Expired)) == 0 || brush is not WorldSpellBrush world ||
                world.FindArt<TwigArt>(frame.Seed) is not { } art) return;
            End end = result.Kind switch
            {
                SpellEventKind.Actor => End.Enemy,
                SpellEventKind.Obstacle => End.Wall,
                SpellEventKind.Blocked => End.Barrier,
                _ => End.Land,
            };
            float progress = frame.Progress, clock = ReleaseAt + frame.Age;
            Vector3 point = result.Point;
            world.KeepArt(frame.Seed, art.SettleTime(end), age => art.Draw(clock + age, progress, end, clock, point));
        }
    }

    private sealed class TwigControl(WorldSpellCast cast, SpellInstance part, TwigArt art, BodyControlLease stance,
        Vector3 foot) : IWorldSpellControl
    {
        public bool CanRelease() => (stance == null || stance.IsHeld &&
            (SpatialActorPose.Foot(cast.Caster) - foot).sqrMagnitude <= .0225f) &&
            cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            stance?.Dispose();
            art.Check(part.Frame, next, contacts);
        }

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed) => actor == cast.Caster &&
            stance?.IsHeld == true && CurvedTwigDrawing.PaintPose(actor, renderer, part.Step.Forward,
                art.At(0f).Direction, (elapsed - part.Step.Start + part.Recipe.Windup) / part.Recipe.Windup);

        public void Dispose() => stance?.Dispose();
    }

    private sealed class TwigArt(Transform root, WorldSpellCast cast, SpellInstance part) : IDisposable
    {
        private readonly CurvedTwigDrawing drawing = new(root, new SpellAppearance(part.Recipe.VisualScale,
            part.Recipe.GrowthSeconds));
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> excluded = new();
        private Vector3 normal;

        private Vector2 Across(Vector2 direction) =>
            new Vector2(-direction.y, direction.x) * (part.Step.Forward.x < 0f ? -1f : 1f);

        internal BudPose At(float progress)
        {
            float at = progress * part.Duration;
            TrajectoryRule travel = part.Recipe.Trajectory;
            Vector3 point = travel(part.Step, at);
            Vector2 delta = travel(part.Step, Mathf.Min(part.Duration, at + .002f)) -
                travel(part.Step, Mathf.Max(0f, at - .002f));
            Vector2 direction = delta.sqrMagnitude > .00000001f ? delta.normalized : part.Step.Forward;
            Matrix4x4 pose = FrameAt(point, direction, part.Step.Forward.x < 0f ? -1f : 1f, part.Frame.ContactSize);
            return new BudPose(point, direction, pose);
        }

        internal float SettleTime(End end) => part.Recipe.VisualScale > 1f ? .62f : end == End.Land ? LandTime : BreakTime;

        internal void Draw(float age, float progress, End end, float stopped, Vector3 point)
        {
            Vector3 middle = Vector3.Lerp(part.Step.Origin, part.Step.Aim, .5f);
            drawing.Place((Vector2)middle + Vector2.up * middle.z, part.Step.Forward);
            drawing.Draw(age, progress, end, stopped, point, normal, SettleTime(end), part.Duration, At, Across);
        }

        internal void Check(in SpellFrame first, in SpellFrame last, List<SpellContact> contacts)
        {
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom, part.Step.TargetId);
            CombatTargeting.CaptureBodies(last.Position, CurvedTwigCast.Range, enemies, excluded, bodies);
            int steps = Mathf.Max(1, Mathf.CeilToInt((last.Progress - first.Progress) * 24f));
            for (int index = 1; index <= steps; index++)
            {
                float from = (index - 1f) / steps, to = (float)index / steps;
                BudPose previousPose = At(Mathf.Lerp(first.Progress, last.Progress, from));
                BudPose nextPose = At(Mathf.Lerp(first.Progress, last.Progress, to));
                var hit = CurvedTwigCast.Sweep(World.world, previousPose, nextPose, kingdom, cast.Caster.id,
                    bodies, previous, from, to, Open);
                if (hit.Result == End.Flying) continue;
                var kind = hit.Result == End.Enemy ? SpellEventKind.Actor : hit.Result == End.Barrier
                    ? SpellEventKind.Blocked : SpellEventKind.Obstacle;
                normal = hit.Normal;
                contacts.Add(new SpellContact(Mathf.Lerp(from, to, hit.Fraction),
                    new SpellEvent(kind, hit.Point, hit.Target, direction: nextPose.Direction)));
                return;
            }
            if (last.Progress >= 1f && last.Position.z <= HalfDepth + .035f && cast.Allows(last.Position))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, (Vector2)last.Position,
                    direction: last.Forward)));
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
        }

        private bool Open(WorldTile tile) => OpenTerrain(tile) &&
            cast.Order.WorldScope?.Allows(cast.WorldAbility, tile) != false;

        public void Dispose() => drawing.Dispose();
    }
}
