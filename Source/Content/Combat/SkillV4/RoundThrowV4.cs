using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>雪球与飞岩的球体接触共用一套查询，抛法、原画法与命中结果各自装配。</summary>
internal static class RoundThrowV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle |
                                         SpellEventKind.Ground | SpellEventKind.Intercepted;
    private static readonly HashSet<long> excluded = new();
    private static readonly ConditionalWeakTable<SpellInstance, SweepState> sweeps = new();

    internal static SpellRecipe Snowball { get; } = Make(new SnowShape(), SnowballCast.ReleaseAt,
        SnowFlight, SnowDuration, new EffectRule(SpellEventKind.Actor, Slow, SpellRepeat.OncePerPart,
            emits: SpellEventKind.StatusApplied));

    internal static SpellRecipe LobStone { get; } = Make(new RockShape(), LobStoneCast.ReleaseAt,
        RockFlight, RockDuration, WorldSpellEffects.Damage(LobStoneCast.BaseDamage, ElementComposition.Static.Earth));

    internal static SpellRecipe DroppedBell { get; } = new(new BellShape())
    {
        Origin = AtHand,
        Windup = DroppedBellCast.ReleaseAt,
        Duration = DroppedBellCast.LandAt - DroppedBellCast.ReleaseAt,
        Trajectory = BellFlight,
        Contact = new ContactRule(Stops, Stops & ~SpellEventKind.Actor),
        ContactEvents =
        [
            new(SpellEventKind.Released, PrepareFlight, SpellRepeat.OncePerPart),
            new(SpellEventKind.Ground, RingNearest, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects = [new(SpellEventKind.Actor, Stun, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied)],
    };

    private static SpellRecipe Make(SpellShape shape, float windup, TrajectoryRule route,
        Func<CastStep, float> duration, EffectRule effect) => new(shape)
    {
        Origin = AtHand,
        Windup = windup,
        Duration = .60f,
        DurationByStep = duration,
        Trajectory = route,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents = [new(SpellEventKind.Released, PrepareFlight, SpellRepeat.OncePerPart)],
        Effects = [effect],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .56f;

    private static float Floor(Vector2 point) => ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;
    private static float Distance(in CastStep step, float max) => Mathf.Clamp01((Vector2.Distance(step.Origin, step.Aim) + .22f) / max);
    private static float SnowDuration(CastStep step) => Mathf.Lerp(.24f, .42f, Distance(step, SnowballCast.Range));
    private static float RockDuration(CastStep step) => Mathf.Lerp(.30f, .54f, Distance(step, LobStoneCast.Range));

    private static Vector3 SnowFlight(in CastStep step, float age) => Throw(step, age / SnowDuration(step),
        SnowballCast.Radius, Mathf.Lerp(.30f, .55f, Distance(step, SnowballCast.Range)));

    private static Vector3 RockFlight(in CastStep step, float age) => Throw(step, age / RockDuration(step),
        LobStoneCast.Radius, Mathf.Lerp(.33f, .95f, Distance(step, LobStoneCast.Range)));

    private static Vector3 BellFlight(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / (DroppedBellCast.LandAt - DroppedBellCast.ReleaseAt));
        Vector2 point = Vector2.Lerp(step.Origin, step.Aim, Mathf.Clamp01(progress / .93f));
        float height = Mathf.Lerp(step.Origin.z, Floor(step.Aim) + DroppedBellCast.BodyRadius, progress * progress) +
            .56f * progress * (1f - progress);
        return new Vector3(point.x, point.y, height);
    }

    private static void RingNearest(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Vector3 point = context.Result.Point;
        float reach = DroppedBellCast.EchoRadius * WorldSpellEffects.GroundScale(context.Part.Frame.Size);
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
        Actor nearest = null;
        float closest = reach * reach;
        foreach (Actor candidate in CombatTargeting.EnemiesAround(point, reach, enemies))
        {
            if (!DroppedBellCast.IsGrounded(World.world, candidate) || !cast.Allows(candidate.current_position)) continue;
            float distance = ((Vector2)point - candidate.current_position).sqrMagnitude;
            if (distance > closest || distance == closest && nearest != null && candidate.id >= nearest.id) continue;
            nearest = candidate;
            closest = distance;
        }
        if (nearest != null)
            context.Emit(new SpellEvent(SpellEventKind.Actor, SpatialActorPose.Foot(nearest), nearest.id,
                direction: context.Result.Direction));
    }

    private static void Stun(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !actor.isAlive() || !world.Allows(touch.Point) || !DroppedBellCast.TryStun(actor)) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, touch.Point, actor.id, DroppedBellCast.StunTime,
            touch.Direction));
    }

    private static Vector3 Throw(in CastStep step, float progress, float radius, float lift)
    {
        Vector3 land = step.Aim + Vector3.forward * (radius + Floor(step.Aim));
        Vector3 centre = Vector3.Lerp(step.Origin, land, progress);
        centre.z = Mathf.LerpUnclamped(step.Origin.z, land.z, progress) + 4f * lift * progress * (1f - progress);
        return centre;
    }

    private static void PrepareFlight(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellInstance part = context.Part;
        var shape = (RoundShape)part.Recipe.Shape;
        FlightArt art = shape.GetArt(world.Visuals, part.Frame.Seed);
        art.Step = part.Step;
        art.Route = part.Recipe.Trajectory;
    }

    private static void Slow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !world.Allows(touch.Point)) return;
        var status = CombatStatusEffects.ApplyConfirmedStatus(actor, StatusEffects.Slow, SnowballCast.SlowTime,
            world.Caster, world.Caster.GetExtend().GetPowerLevel());
        if (!status.IsNull)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, touch.Point, touch.Target,
                status.GetComponent<AliveTimeLimit>().value, touch.Direction));
    }

    private abstract class FlightArt : IDisposable
    {
        internal CastStep Step;
        internal TrajectoryRule Route;
        internal Vector3 Normal;
        internal Vector3 At(float age) => Route(Step, age);

        internal abstract void Flight(in SpellFrame frame, float form);
        internal abstract void Break(in SpellFrame frame, Vector3 touch, bool landed, float age);
        public abstract void Dispose();
    }

    private sealed class SweepState
    {
        internal float SurfaceRadius;
        internal BodySurfaceMesh Surface;
        internal readonly List<int> Faces = new();
        internal readonly List<CombatTargeting.TargetBody> Current = new();
        internal readonly Dictionary<long, AbilityCapsule> Previous = new();
    }

    private abstract class RoundShape(float radius, float range) : SpellShape, IWorldSpellLaunch, IWorldSpellContacts
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtHand) return;
            Vector2 foot = world.Caster.current_position;
            Vector2 reach = Vector2.ClampMagnitude((Vector2)part.Step.Aim - foot, range);
            Vector2 forward = reach.sqrMagnitude > 1e-6f ? reach.normalized : part.Step.Forward;
            float time = world.Visuals.Clock - (part.Step.Start - part.Recipe.Windup);
            part.MoveOrigin(Hand(world.Caster, foot, forward, reach.magnitude, time), forward, foot + reach);
        }

        protected abstract Vector3 Hand(Actor caster, Vector2 foot, Vector2 forward, float distance, float time);
        protected abstract FlightArt CreateArt(Transform root, int seed);

        internal FlightArt GetArt(WorldSpellBrush world, int seed)
        {
            int random = unchecked((int)world.Cast.Id - seed);
            return world.UseArt(seed, root => CreateArt(root, random));
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * radius, frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.Age <= part.Frame.Age) return SpellEventKind.None;
            SweepState state = sweeps.GetValue(part, static _ => new());
            float reach = radius * Mathf.Max(next.Size.z, WorldSpellEffects.GroundScale(next.Size));
            if (state.Surface == null || state.SurfaceRadius != reach)
            {
                state.Surface = SnowballCast.CreateGroundShape(reach);
                state.SurfaceRadius = reach;
            }
            Kingdom kingdom = world.AttackKingdom ?? world.Caster.kingdom;
            Vector2 middle = (part.Frame.Position + next.Position) * .5f;
            ReadBodies(world, part, middle, Vector2.Distance(part.Frame.Position, next.Position) * .5f + reach + 1.5f,
                state.Current);
            AbilityHeightField terrain = ConstructedAbilityService.BodyTerrain;
            Vector3 from = part.Frame.Position;
            for (float start = part.Frame.Age; start < next.Age;)
            {
                float end = Mathf.Min(next.Age, start + .02f);
                Vector3 to = end == next.Age ? next.Position : part.Recipe.Trajectory(part.Step, end);
                var before = new AbilityCapsule(0, from, from, reach, null);
                var after = new AbilityCapsule(0, to, to, reach, null);
                Bounds bounds = AbilityContactIndex.Swept(before, after);
                bounds.Expand(BodySurfaceSweep.Tolerance * 4f);
                var nearest = SnowballCast.FirstSurface(World.world, terrain, state.Surface, reach, before, after, bounds,
                    world.Order.WorldScope, world.WorldAbility, kingdom, world.Caster.id, state.Faces);
                float inStart = Mathf.InverseLerp(part.Frame.Age, next.Age, start);
                float inEnd = Mathf.InverseLerp(part.Frame.Age, next.Age, end);
                foreach (var body in state.Current)
                {
                    if (!state.Previous.TryGetValue(body.Id, out AbilityCapsule previous)) previous = body.Boundary;
                    AbilityCapsule first = WorldBody(previous.At(body.Boundary, inStart));
                    AbilityCapsule last = WorldBody(previous.At(body.Boundary, inEnd));
                    if (!AbilityPairSweep.Find(before, after, first, last, out float fraction, out Vector3 point,
                            out Vector3 normal) || fraction > nearest.Fraction || fraction == nearest.Fraction &&
                        (nearest.Kind != SnowballCast.Ending.Enemy || body.Id >= nearest.Target) ||
                        !world.Allows(point) || !world.Allows(Vector3.Lerp(first.A, last.A, fraction))) continue;
                    nearest = new SnowballCast.Contact(fraction, point, -normal, SnowballCast.Ending.Enemy, body.Id);
                }
                if (nearest.Fraction <= 1f)
                {
                    FlightArt art = GetArt(world.Visuals, part.Frame.Seed);
                    contacts.Add(new SpellContact(Mathf.Lerp(inStart, inEnd, nearest.Fraction),
                        new SpellEvent(ContactOn(world, nearest), nearest.Point, nearest.Target, direction: next.Forward),
                        () => art.Normal = nearest.Normal));
                    break;
                }
                from = to;
                start = end;
            }
            state.Previous.Clear();
            foreach (var body in state.Current) state.Previous.Add(body.Id, body.Boundary);
            return SpellEventKind.None;
        }

        private static AbilityCapsule WorldBody(in AbilityCapsule body)
        {
            Vector3 rise = Vector3.forward * Floor(body.A);
            return new AbilityCapsule(0, body.A + rise, body.B + rise, body.Radius, null);
        }

        protected virtual void ReadBodies(WorldSpellCast cast, SpellInstance part, Vector2 middle, float reach,
            List<CombatTargeting.TargetBody> found)
        {
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                part.Step.TargetId);
            CombatTargeting.CaptureBodies(middle, reach, enemies, excluded, found);
        }

        protected virtual SpellEventKind ContactOn(WorldSpellCast world, SnowballCast.Contact hit) => hit.Kind switch
        {
            SnowballCast.Ending.Enemy => SpellEventKind.Actor,
            SnowballCast.Ending.Ground => SpellEventKind.Ground,
            SnowballCast.Ending.Ward => SpellEventKind.Intercepted,
            _ => SpellEventKind.Obstacle,
        };

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                GetArt(world, frame.Seed).Flight(new SpellFrame(frame.Position, frame.Forward, frame.Size, 0f, 0f,
                    frame.Seed), frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) GetArt(world, frame.Seed).Flight(frame, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & Stops) == 0 || brush is not WorldSpellBrush world) return;
            FlightArt art = GetArt(world, frame.Seed);
            SpellFrame stopped = frame;
            Vector3 point = result.Point;
            bool landed = result.Kind == SpellEventKind.Ground;
            world.KeepArt(frame.Seed, FadeLength(frame, landed), age => art.Break(stopped, point, landed, age));
        }

        protected abstract float Fade { get; }
        protected virtual float FadeLength(in SpellFrame frame, bool landed) => Fade;
    }

    private sealed class SnowShape() : RoundShape(SnowballCast.Radius, SnowballCast.Range)
    {
        protected override float Fade => SnowballCast.ScatterTime;
        protected override Vector3 Hand(Actor caster, Vector2 foot, Vector2 forward, float distance, float time)
        {
            Vector3 mount = caster.getThrowStartPosition();
            return new Vector3(mount.x, foot.y, mount.y - foot.y + Floor(foot));
        }

        protected override FlightArt CreateArt(Transform root, int seed) => new SnowArt(new SnowballDrawing(root, seed, Floor));
    }

    private sealed class RockShape() : RoundShape(LobStoneCast.Radius, LobStoneCast.Range), IWorldSpellPose
    {
        protected override float Fade => LobStoneCast.DebrisTime;
        protected override Vector3 Hand(Actor caster, Vector2 foot, Vector2 forward, float distance, float time) =>
            LobStoneCast.HandAt(caster, forward, distance, time, Floor(foot));

        protected override FlightArt CreateArt(Transform root, int seed) => new RockArt(new LobStoneDrawing(root, seed, default));
        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            LobStoneCast.PaintThrow(caster, renderer, forward, elapsed);
    }

    private sealed class BellShape() : RoundShape(DroppedBellCast.BodyRadius, DroppedBellCast.Range), IWorldSpellPlacement,
        IWorldSpellPose
    {
        protected override float Fade => DroppedBellCast.EchoTime;
        protected override float FadeLength(in SpellFrame frame, bool landed) => !landed ? .085f :
            WorldSpellEffects.GroundScale(frame.Size) > 1f ? DroppedBellDrawing.GrandEchoTime : Fade;
        protected override Vector3 Hand(Actor caster, Vector2 foot, Vector2 forward, float distance, float time) =>
            DroppedBellCast.HandAt(caster, forward, distance, time, Floor(foot));
        protected override FlightArt CreateArt(Transform root, int seed) => new BellArt(new DroppedBellDrawing(root, 1f));

        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            HangingBladeContact.IsOpenGround(World.world, step.Aim);

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            DroppedBellCast.PaintThrow(caster, renderer, forward, elapsed);

        protected override void ReadBodies(WorldSpellCast cast, SpellInstance part, Vector2 middle, float reach,
            List<CombatTargeting.TargetBody> found)
        {
            found.Clear();
            foreach (Actor actor in CombatTargeting.CandidateChunks(middle, reach))
            {
                if (actor?.data == null || actor == cast.Caster || actor.isRekt() || !actor.isAlive() ||
                    actor.isInMagnet() || actor.isInsideSomething()) continue;
                float height = SpatialActorPose.Height(actor);
                found.Add(new CombatTargeting.TargetBody(actor.id, height,
                    ActorHitBoundary.Create(SpatialActorPose.Foot(actor), height, Vector3.zero)));
            }
        }

        protected override SpellEventKind ContactOn(WorldSpellCast world, SnowballCast.Contact hit) =>
            hit.Kind == SnowballCast.Ending.Enemy || hit.Kind == SnowballCast.Ending.Ground &&
            !HangingBladeContact.IsOpenGround(World.world, hit.Point)
                ? SpellEventKind.Obstacle : base.ContactOn(world, hit);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Actor) base.DrawFeedback(frame, result, brush);
        }
    }

    private sealed class BellArt(DroppedBellDrawing drawing) : FlightArt
    {
        private static float Scale(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal override void Flight(in SpellFrame frame, float form) =>
            drawing.Draw(frame.Position, Floor(frame.Position), frame.Position, frame.Forward, frame.Progress, form,
                -1f, false, frame.Forward.y > .22f && frame.Age < .07f, Scale(frame));

        internal override void Break(in SpellFrame frame, Vector3 touch, bool landed, float age) =>
            drawing.Draw(frame.Position, Floor(frame.Position), touch, frame.Forward, frame.Progress, 1f,
                age, landed, false, Scale(frame));

        public override void Dispose() => drawing.Dispose();
    }

    private sealed class SnowArt(SnowballDrawing drawing) : FlightArt
    {
        internal override void Flight(in SpellFrame frame, float form)
        {
            drawing.SetSize(frame.Size);
            drawing.BeginFrame(frame.Position);
            PaintTrail(frame, frame.Age);
            drawing.Airborne(frame.Position, frame.Forward, frame.Progress, form);
            drawing.Publish();
        }

        internal override void Break(in SpellFrame frame, Vector3 touch, bool landed, float age)
        {
            drawing.BeginFrame(touch);
            PaintTrail(frame, frame.Age + age);
            drawing.Breaking(frame.Position, touch, Normal, frame.Forward, frame.Progress, age, landed);
            drawing.Publish();
        }

        private void PaintTrail(in SpellFrame frame, float time)
        {
            for (int index = 0; index < 8; index++)
            {
                float born = .032f + .048f * index;
                if (born >= frame.Age) break;
                float gap = time - born;
                if (gap < .13f) drawing.Trail(At(born), frame.Forward, gap, index);
            }
        }

        public override void Dispose() => drawing.Dispose();
    }

    private sealed class RockArt(LobStoneDrawing drawing) : FlightArt
    {
        internal override void Flight(in SpellFrame frame, float form)
        {
            float floor = Floor(frame.Position);
            drawing.SetSize(frame.Size);
            drawing.Airborne(frame.Position, floor, frame.Position, floor, frame.Forward, frame.Progress, form,
                LobStoneCast.ReleaseAt + frame.Age, frame.Forward.y > .24f && frame.Age < .055f);
        }

        internal override void Break(in SpellFrame frame, Vector3 touch, bool landed, float age) =>
            drawing.Breaking(frame.Position, touch, Normal, frame.Forward, frame.Progress, age, LobStoneCast.ReleaseAt + frame.Age,
                landed, Floor);

        public override void Dispose() => drawing.Dispose();
    }
}
