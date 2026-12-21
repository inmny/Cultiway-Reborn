using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ReturningDiscCast;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed class ReturningDiscV4 : SpellShape, ISpellShadowArt, IWorldSpellContacts, IWorldSpellMotion, IWorldSpellLaunch,
    IWorldSpellReturningProjectile, ISpellPartArt
{
    public void Bind(WorldSpellCast cast, SpellInstance part)
    {
        Art(cast.Visuals, part.Step.Index).Open(part);
    }

    private const SpellEventKind Stop = SpellEventKind.Obstacle | SpellEventKind.Arrived;

    internal static SpellRecipe Recipe { get; } = new(new ReturningDiscV4())
    {
        Origin = AtHand,
        Trajectory = Oval,
        Windup = ReleaseAt,
        Duration = FlightTime,
        Contact = new ContactRule(SpellEventKind.Actor | Stop, Stop),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * HandLead + Vector3.forward * .63f;

    private static Vector3 Oval(in CastStep step, float age) =>
        CentreAt(step.Origin - (Vector3)step.Forward * HandLead - Vector3.forward * .63f,
            step.Forward, 1f, Mathf.Clamp01(age / FlightTime));

    private static Vector3 Route(SpellInstance part, float age)
    {
        if (part.Recipe.Swarm is { Path.Length: > 0 }) return part.PlannedAt(age);
        if (part.Recipe.FlightRoute == SpellFlightRoute.Return)
        {
            Vector3 aim = part.Step.Aim;
            aim.z = part.Step.Origin.z;
            return SpellFlight.At(SpellFlightRoute.Return, part.Step.Origin, aim, default,
                part.Step.Forward, age, part.Duration, (part.Step.FormationIndex & 1) == 0 ? 1f : -1f);
        }
        if (part.Recipe.Trajectory != (TrajectoryRule)Oval || part.Recipe.FlightRoute != SpellFlightRoute.Native)
            return part.PlannedAt(age);
        Vector2 axis = part.Step.Forward;
        Vector3 anchor = part.Step.Origin - (Vector3)axis * HandLead - Vector3.forward * .63f;
        float progress = Mathf.Clamp01(age / part.Duration);
        Vector3 point = CentreAt(anchor, axis, WorldSpellEffects.GroundScale(part.Frame.ContactSize), progress);
        if (part.Recipe.FormsRing)
        {
            // 离阵的轮从阵位降至目标身高，再沿原弧线返回该阵位。
            float reach = Mathf.Max(.1f, Vector2.Distance(part.Step.Origin, part.Step.Aim));
            float travel = Vector2.Distance(part.Step.Origin, point);
            point.z = Mathf.Lerp(part.Step.Origin.z, part.Step.Aim.z + .48f, travel / reach);
        }
        return point;
    }

    public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) =>
        Art(cast.Visuals, part.Step.Index).Open(part);

    public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned) => Route(part, age);

    public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next, List<SpellContact> results)
    {
        Art(cast.Visuals, part.Step.Index).Sweep(cast, part, next, results);
        return SpellEventKind.None;
    }

    private static DiscArt Art(WorldSpellBrush brush, int seed) =>
        brush.UseArt(seed, root => new DiscArt(root, unchecked((int)brush.Cast.Id + seed)));

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, frame.Size * RimRadius, frame.Forward, true);

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is not WorldSpellBrush world) return;
        Art(world, frame.Seed).DrawPreparation(frame);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(ReleaseAt + frame.Age);
    }

    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if ((result.Kind & (Stop | SpellEventKind.Expired)) == 0 || brush is not WorldSpellBrush world ||
            world.FindArt<DiscArt>(frame.Seed) is not { } art) return;
        float at = ReleaseAt + frame.Age;
        art.Close(result, at);
        world.KeepArt(frame.Seed, art.Linger, elapsed => art.Draw(at + elapsed));
    }

    private sealed class DiscArt(Transform root, int seed) : IDisposable
    {
        private ReturningDiscDrawing drawing;
        private SpellInstance active;
        private float end = -1f;
        private Vector3 endPoint;
        private bool caught;
        private readonly List<Spark> sparks = new();
        private readonly HashSet<long> touched = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        internal float Linger => drawing?.Linger ?? .30f;

        internal void Open(SpellInstance part)
        {
            active = part;
            Vector2 axis = part.Step.Forward;
            drawing ??= new ReturningDiscDrawing(root, part.Step.Origin - (Vector3)axis * HandLead - Vector3.forward * .63f,
                axis, seed, new SpellAppearance(part.Recipe.ArtScale, part.Recipe.GrowthSeconds), PointAt, HeadingAt);
        }

        private Vector3 PointAt(float time) => Route(active, Mathf.Max(0f, time - ReleaseAt));
        private Vector2 HeadingAt(float time)
        {
            float age = Mathf.Clamp(time - ReleaseAt, 0f, active.Duration);
            Vector2 step = Route(active, Mathf.Min(active.Duration, age + .002f)) - Route(active, Mathf.Max(0f, age - .002f));
            return step.sqrMagnitude > .000001f ? step.normalized : active.Step.Forward;
        }

        internal void DrawPreparation(in SpellFrame frame)
        {
            if (active?.Recipe.FormsRing == true)
                drawing?.Place(frame.Position - (Vector3)frame.Forward * HandLead - Vector3.forward * .63f, frame.Forward);
            drawing?.Draw(frame.Progress * ReleaseAt, false, -1f, default, false, sparks);
        }

        internal void Draw(float time)
        {
            if (active?.Recipe.FormsRing == true)
                drawing?.Place(active.Step.Origin - (Vector3)active.Step.Forward * HandLead - Vector3.forward * .63f, active.Step.Forward);
            drawing?.Draw(time, true, end, endPoint, caught, sparks);
        }

        internal void Close(in SpellEvent result, float at)
        {
            end = at;
            endPoint = result.Point;
            caught = result.Kind == SpellEventKind.Arrived;
        }

        internal void Sweep(WorldSpellCast cast, SpellInstance part, in SpellFrame next, List<SpellContact> results)
        {
            Open(part);
            float startAge = part.Frame.Age, endAge = next.Age;
            if (endAge <= startAge) return;
            float radius = RimRadius;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom, cast.Order.Object?.getID() ?? 0L);
            CombatTargeting.CaptureBodies(part.Step.Origin, ReturningDiscCast.Range, enemies, touched, bodies);

            for (float age = startAge; age < endAge;)
            {
                float until = Mathf.Min(endAge, age + SweepStep);
                Vector3 from = Route(part, age), to = Route(part, until);
                var first = new AbilityCapsule(0, from, from, radius, null);
                var last = new AbilityCapsule(0, to, to, radius, null);
                float stop = FirstWall(first, last, World.world,
                    tile => tile != null && cast.Allows(new Vector2(tile.x + .5f, tile.y + .5f)), out Vector3 point, out Vector2 away);
                if (ConstructedAbilityService.InterceptSpellProjectile(from, Vector3.Lerp(from, to, stop), radius, kingdom,
                        cast.Caster.id, BaseDamage * cast.EffectScale, false, out var barrier))
                {
                    Vector2 step = (Vector2)(to - from);
                    Vector3 centre = barrier.Centre;
                    stop = Mathf.Min(Mathf.InverseLerp(0f, step.sqrMagnitude, Vector2.Dot((Vector2)(centre - from), step)), stop);
                    point = barrier.Point;
                    away = (Vector2)barrier.Normal;
                }
                float begin = Mathf.InverseLerp(startAge, endAge, age), finish = Mathf.InverseLerp(startAge, endAge, until);
                foreach (var body in bodies)
                {
                    if (touched.Contains(body.Id)) continue;
                    AbilityCapsule old = previous.TryGetValue(body.Id, out var prior) ? prior : body.Boundary;
                    AbilityCapsule before = old.At(body.Boundary, begin), after = old.At(body.Boundary, finish);
                    if (!AbilityPairSweep.Find(first, last, before, after, out float at, out Vector3 touch, out _) ||
                        at >= stop || !cast.Allows(touch) || !cast.Allows(Vector3.Lerp(before.A, after.A, at))) continue;
                    float time = Mathf.Lerp(age, until, at) + ReleaseAt;
                    Vector2 axis = HeadingAt(time);
                    touched.Add(body.Id);
                    sparks.Add(new Spark(touch, axis, time, false));
                    results.Add(new SpellContact(Mathf.Lerp(begin, finish, at),
                        new SpellEvent(SpellEventKind.Actor, touch, body.Id, direction: axis)));
                }
                if (stop <= 1f)
                {
                    float time = Mathf.Lerp(age, until, stop) + ReleaseAt;
                    Vector2 axis = HeadingAt(time);
                    sparks.Add(new Spark(point, away == Vector2.zero ? -axis : Vector2.Reflect(axis, away), time, true));
                    results.Add(new SpellContact(Mathf.Lerp(begin, finish, stop),
                        new SpellEvent(SpellEventKind.Obstacle, point, direction: axis)));
                    return;
                }
                age = until;
            }
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
            if (endAge >= part.Duration && part.Recipe.Trajectory == (TrajectoryRule)Oval)
                results.Add(new SpellContact(1f,
                    new SpellEvent(SpellEventKind.Arrived, next.Position, direction: HeadingAt(ReleaseAt + endAge))));
        }

        public void Dispose() => drawing?.Dispose();
    }
}
