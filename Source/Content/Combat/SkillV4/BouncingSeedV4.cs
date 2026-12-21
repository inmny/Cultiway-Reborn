using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BouncingSeedCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class BouncingSeedV4
{
    private const SpellEventKind Stops = SpellEventKind.Obstacle | SpellEventKind.WaterReached |
        SpellEventKind.Actor | SpellEventKind.Arrived | SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new SeedShape())
    {
        Origin = AtHand,
        Trajectory = Toss,
        Windup = ReleaseAt,
        Duration = .53f,
        AfterTravel = .57f,
        Contact = new ContactRule(SpellEventKind.Ground | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wood)],
    };

    private static float Ground(Vector2 point) => ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * .37f + Vector3.forward * .48f;

    private static bool UsesHand(SpellInstance part) => !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;

    private static Vector3 Hand(Actor caster, Vector2 axis, float drive)
    {
        Vector3 point = SpatialActorPose.Hand(caster, axis, Mathf.Lerp(-.14f, .37f, drive));
        point.z = Ground(point) + Mathf.Max(Radius + .06f, point.z + Mathf.Lerp(-.10f, .10f, drive));
        return point;
    }

    private static Vector3 Toss(in CastStep step, float age)
    {
        Vector2 foot = (Vector2)step.Origin - step.Forward * .37f;
        float distance = Mathf.Clamp(Vector2.Distance(foot, step.Aim), 1.7f, BouncingSeedCast.Range);
        Vector2 landing = Vector2.Lerp(step.Origin, foot + step.Forward * distance, .56f);
        float duration = TossTime(distance);
        Vector3 end = new(landing.x, landing.y, (step.World is WorldSpellCast { Local: not null } ? 0f : Ground(landing)) + Radius);
        return Ballistic(step.Origin, end, duration, age);
    }

    private static Vector3 Ballistic(Vector3 from, Vector3 end, float duration, float age) =>
        Vector3.LerpUnclamped(from, end, age / duration) + Vector3.forward * (.5f * Gravity * age * (duration - age));

    private sealed class SeedShape : SpellShape, ISpellShadowArt, IWorldSpellLaunch, IWorldSpellContacts, ISceneMotion, IWorldSpellOpeningProjectile
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Vector2 axis = part.NominalForward;
            if (UsesHand(part)) part.MoveOrigin(Hand(cast.Caster, axis, 1f), axis);
        }

        public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned)
        {
            SeedArt art = Art(cast.Visuals, part.Step.Index);
            if (art.Bounced) return art.Rebound(age);
            if (cast.Local != null && planned.z <= Radius && age > 0f)
            {
                art.Bounce(part, (Vector2)planned, age, planned, part.Frame.ContactSize.z, part.Step.Forward);
                return art.Rebound(age);
            }
            return part.Recipe.Trajectory == (TrajectoryRule)Toss || part.Recipe.FlightRoute != SpellFlightRoute.Native
                ? planned : planned + Vector3.forward * Ground(planned);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> results)
        {
            Art(cast.Visuals, part.Step.Index).Sweep(cast, part, next, results);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * Radius, frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float time = frame.Progress * ReleaseAt;
            float drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.067f, ReleaseAt, time));
            Vector3 point = frame.Position;
            Vector3 hand = world.Cast.Local == null ? Hand(world.Cast.Caster, frame.Forward, 1f) : point;
            if (world.Cast.Local == null && (point - hand).sqrMagnitude < .00001f) point = Hand(world.Cast.Caster, frame.Forward, drive);
            Art(world, frame.Seed).Flight(point, frame.Forward, 0f, time, VisualSize(frame));
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            SeedArt art = Art(world, frame.Seed);
            art.Flight(art.Bounced ? art.Rebound(frame.Age) : frame.Position, frame.Forward,
                frame.Age, ReleaseAt + frame.Age, VisualSize(frame));
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            SeedArt art = Art(world, frame.Seed);
            float lifetime = VisualSize(frame) > 1f ? .86f : FinishTime;
            SpellEvent touch = result;
            float size = VisualSize(frame), age = frame.Age;
            Vector2 axis = result.DirectionOr(frame.Forward);
            world.KeepArt(frame.Seed, lifetime, elapsed => art.Finish(touch, axis, size, age, elapsed, lifetime));
        }

        private static SeedArt Art(WorldSpellBrush world, int seed) =>
            world.UseArt(seed, root => new SeedArt(root, unchecked((int)world.Cast.Id + seed)));

        private static float VisualSize(in SpellFrame frame) => frame.DetailScale;
    }

    private sealed class SeedArt(Transform root, int seed) : IDisposable
    {
        private readonly BouncingSeedDrawing drawing = new(root, seed);
        private BouncingSeedGrandDrawing grand;
        private Vector3 bounce, bounceCentre;
        private Vector2 axis;
        private float bounceAge = -1f, reboundDistance;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> excluded = new();

        internal bool Bounced => bounceAge >= 0f;

        internal Vector3 Rebound(float age) => Ballistic(bounceCentre, bounceCentre + (Vector3)axis * reboundDistance,
            HopTime, Mathf.Max(0f, age - bounceAge - PressTime));

        internal void Sweep(WorldSpellCast cast, SpellInstance part, in SpellFrame next, List<SpellContact> results)
        {
            float fromAge = part.Frame.Age;
            Vector3 from = part.Frame.Position, to = next.Position;
            if (Bounced)
            {
                if (next.Age <= bounceAge + PressTime) return;
                fromAge = Mathf.Max(fromAge, bounceAge + PressTime);
                from = Rebound(fromAge);
            }

            AbilityHeightField terrain = ConstructedAbilityService.BodyTerrain;
            Vector3 size = next.ContactSize;
            float radius = Radius * Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            var first = new AbilityCapsule(0, from, from, radius, null);
            var last = new AbilityCapsule(0, to, to, radius, null);
            Bounds area = AbilityContactIndex.Swept(first, last);
            BodySurfaceMesh shell = size == Vector3.one ? Shell : Shell.Transformed(Matrix4x4.Scale(size));
            var fromPose = new BodySurfaceTransform(Vector3.zero, from, Quaternion.identity);
            var toPose = new BodySurfaceTransform(Vector3.zero, to, Quaternion.identity);
            float at = 2f;
            Vector3 point = to;
            long target = 0;
            Surface surface = Surface.Boundary;
            if (BodySurfaceSweep.Find(shell, fromPose, toPose, terrain,
                ConstructedAbilityService.CaptureBodyEnvironment(area, terrain), out BodySurfaceHit meet, true))
            {
                at = meet.Fraction;
                point = meet.Point;
                surface = meet.Reason == "GroundContact" ? SurfaceAt(Tile(point)) : Surface.Wall;
            }
            if (!cast.Allows(to) || at <= 1f && !cast.Allows(point))
            {
                at = Mathf.Min(1f, at);
                surface = Surface.Boundary;
            }
            if (Bounced)
            {
                previous.Clear();
                foreach (var body in bodies) previous[body.Id] = body.Boundary;
                CombatTargeting.CaptureBodies(from, BouncingSeedCast.Range,
                    new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom),
                    excluded, bodies);
                foreach (var body in bodies)
                {
                    Actor actor = World.world.units.get(body.Id);
                    if (actor == null || actor.isInAir() || actor.isAffectedByLiquid() ||
                        SurfaceAt(Tile(actor.current_position)) != Surface.Dry || !cast.Allows(actor.current_position)) continue;
                    AbilityCapsule old = previous.TryGetValue(body.Id, out AbilityCapsule frame) ? frame : body.Boundary;
                    if (!AbilityPairSweep.Find(first, last, WithGround(old), WithGround(body.Boundary),
                        out float fraction, out Vector3 hit, out _) || fraction > at ||
                        fraction == at && (target == 0 || body.Id >= target)) continue;
                    at = fraction;
                    point = hit;
                    target = body.Id;
                    surface = Surface.Enemy;
                }
            }
            if (at > 1f) return;

            Vector2 heading = next.Forward;
            SpellEventKind kind = surface switch
            {
                Surface.Dry => Bounced ? SpellEventKind.Arrived : SpellEventKind.Ground,
                Surface.Water => SpellEventKind.WaterReached,
                Surface.Enemy => SpellEventKind.Actor,
                _ => SpellEventKind.Obstacle,
            };
            if (kind == SpellEventKind.Ground)
            {
                cast.Redirect(part, point, heading, out heading);
                Bounce(part, point, Mathf.Lerp(fromAge, next.Age, at), Vector3.Lerp(from, to, at), size.z, heading);
            }
            float fractionOfFrame = Mathf.InverseLerp(part.Frame.Age, next.Age, Mathf.Lerp(fromAge, next.Age, at));
            results.Add(new SpellContact(fractionOfFrame, new SpellEvent(kind, point, target, direction: heading)));
        }

        internal void Bounce(SpellInstance part, Vector3 point, float age, Vector3 centre, float scale, Vector2 heading)
        {
            bounce = point;
            bounceAge = age;
            bounceCentre = centre;
            bounceCentre.z = point.z + Radius * scale;
            axis = heading;
            reboundDistance = Mathf.Max(.92f, Vector2.Dot((Vector2)part.Step.Aim - (Vector2)point, axis));
        }

        internal void Flight(Vector3 point, Vector2 forward, float age, float time, float size)
        {
            float height = Mathf.Max(0f, point.z - Ground(point));
            float local = age - bounceAge;
            float press = Bounced ? .60f * (1f - Mathf.SmoothStep(0f, 1f, local / (PressTime + .037f))) : 0f;
            float split = Bounced ? Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(PressTime + .025f, PressTime + HopTime * .62f, local)) : 0f;
            float form = Mathf.Lerp(.69f, 1f, Mathf.InverseLerp(0f, ReleaseAt, time));
            if (size > 1f) grand ??= new BouncingSeedGrandDrawing(root);
            DrawPrint(size, age);
            drawing.Flight(point, height, forward, age, press, split, form, forward.y > .24f && time < ReleaseAt + .048f);
            grand?.Flight(point, height, forward, size, time, Bounced ? bounceAge + ReleaseAt : -1f,
                Bounced ? Mathf.Max(0f, PressTime - local) : 0f);
        }

        internal void Finish(SpellEvent touch, Vector2 direction, float size, float age, float elapsed, float lifetime)
        {
            DrawPrint(size, age + elapsed);
            float height = Mathf.Max(0f, touch.Point.z - Ground(touch.Point));
            bool water = touch.Kind == SpellEventKind.WaterReached;
            drawing.Finish(touch.Point, height, direction, elapsed, FinishTime, water);
            grand?.Break(touch.Point, height, direction, size, elapsed, lifetime, water);
        }

        private void DrawPrint(float size, float age)
        {
            if (!Bounced) return;
            drawing.Footprint(bounce, axis, age - bounceAge);
            grand?.Press(bounce, axis, size, age - bounceAge);
        }

        private static WorldTile Tile(Vector2 point) => World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        private static AbilityCapsule WithGround(in AbilityCapsule body)
        {
            Vector3 rise = Vector3.forward * Ground(body.A);
            return new AbilityCapsule(0, body.A + rise, body.B + rise, body.Radius, null);
        }

        public void Dispose()
        {
            drawing.Dispose();
            grand?.Dispose();
        }
    }
}
