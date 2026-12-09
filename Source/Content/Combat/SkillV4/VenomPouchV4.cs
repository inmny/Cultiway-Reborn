using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.VenomPouchCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class VenomPouchV4
{
    private const SpellEventKind Surfaces = SpellEventKind.Ground | SpellEventKind.Obstacle | SpellEventKind.WaterReached;
    private static readonly ConditionalWeakTable<SpellInstance, DropContact> drops = new();

    internal static SpellRecipe Recipe { get; } = new(new PouchShape())
    {
        Origin = AtHand,
        Trajectory = Toss,
        Windup = ReleaseAt,
        Duration = .28f,
        DurationByStep = FlightTime,
        Contact = new ContactRule(Surfaces, Surfaces),
        ContactEvents =
        [
            new(SpellEventKind.Released, SavePower, SpellRepeat.OncePerPart),
            new(SpellEventKind.Ground, TouchFeet, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, ApplyPoison, SpellRepeat.OncePerTarget, emits: SpellEventKind.StatusApplied),
        ],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .42f;
    private static float Floor(Vector2 point) => GroundAt(ConstructedAbilityService.BodyTerrain, point);
    private static float FlightTime(CastStep step) => TimeFor(Vector2.Distance(step.Origin, step.Aim));
    private static Vector3 Toss(in CastStep step, float age)
    {
        Vector3 landing = step.Aim + Vector3.forward * (DropRadius + Floor(step.Aim));
        return DropPoint(step.Origin, landing, age / FlightTime(step));
    }

    private static DropContact ContactFor(SpellInstance part) => drops.GetValue(part, static _ => new());

    private static void SavePower(SpellEffectContext context) =>
        ContactFor(context.Part).Power = ((WorldSpellCast)context.World).Caster.GetExtend().GetPowerLevel();

    private static void TouchFeet(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        DropContact state = ContactFor(context.Part);
        Vector3 point = context.Result.Point;
        float reach = Radius * WorldSpellEffects.GroundScale(context.Part.Frame.Size);
        foreach (var candidate in state.CurrentFeet)
        {
            Vector3 foot = state.LastFeet.TryGetValue(candidate.Key, out Vector3 previous)
                ? Vector3.Lerp(previous, candidate.Value, state.At) : candidate.Value;
            if (foot.z > GroundReach || !OnSplashSurface(World.world, ConstructedAbilityService.BodyTerrain,
                    state.Allowed, point, foot, reach)) continue;
            Vector2 flow = (Vector2)foot - (Vector2)point;
            context.Emit(new SpellEvent(SpellEventKind.Actor, foot, candidate.Key, direction: flow.normalized));
        }
    }

    private static void ApplyPoison(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(touch.Point)) return;
        float duration = PutPoison(actor, cast.Caster, ContactFor(context.Part).Power, cast.EffectScale);
        if (duration > 0f)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, touch.Point, actor.id, duration, touch.Direction));
    }

    private sealed class DropContact
    {
        internal Dictionary<long, Vector3> CurrentFeet = new(), LastFeet = new();
        internal BodySurfaceMesh Shape;
        internal float BodySize, At, Power;
        internal Func<WorldTile, bool> Allowed;
    }

    private sealed class PouchShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellDirectionalFollow
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtHand) return;
            Vector2 delta = (Vector2)part.Step.Aim - world.Caster.current_position;
            Vector2 direction = delta.sqrMagnitude > .0001f ? delta.normalized : part.Step.Forward;
            Vector3 start = ReadHand(world.Caster, direction, Floor(world.Caster.current_position));
            part.MoveOrigin(start, direction);
        }

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position, DropRadius * frame.Size, frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.Age <= part.Frame.Age) return SpellEventKind.None;
            DropContact state = ContactFor(part);
            state.Allowed ??= tile => tile != null && cast.Allows(tile.posV3);
            float radius = DropRadius * Mathf.Max(WorldSpellEffects.GroundScale(next.Size), next.Size.z);
            if (state.Shape == null || Mathf.Abs(radius - state.BodySize) > .002f)
                state.Shape = CreateDropShape(state.BodySize = radius);
            ReadFeet(cast, part, state, next.Position, Radius * WorldSpellEffects.GroundScale(next.Size) + 1f);
            Vector3 from = part.Frame.Position;
            AbilityHeightField terrain = ConstructedAbilityService.BodyTerrain;
            for (float start = part.Frame.Age; start < next.Age;)
            {
                float end = Mathf.Min(next.Age, start + SweepStep);
                Vector3 to = end == next.Age ? next.Position : part.Recipe.Trajectory(part.Step, end);
                Impact hit = FirstImpact(World.world, terrain, state.Allowed, from, to, radius, state.Shape);
                if (hit.Fraction <= 1f)
                {
                    SpellEventKind kind = hit.Kind switch
                    {
                        Surface.Ground => SpellEventKind.Ground,
                        Surface.Water => SpellEventKind.WaterReached,
                        _ => SpellEventKind.Obstacle,
                    };
                    float at = Mathf.InverseLerp(part.Frame.Age, next.Age, Mathf.Lerp(start, end, hit.Fraction));
                    PouchArt art = Art(cast.Visuals, part.Step.Index);
                    contacts.Add(new SpellContact(at, new SpellEvent(kind, hit.Point, direction: next.Forward), () =>
                    {
                        state.At = at;
                        art.Normal = hit.Normal;
                    }));
                    break;
                }
                from = to;
                start = end;
            }
            return SpellEventKind.None;
        }

        private static void ReadFeet(WorldSpellCast cast, SpellInstance part, DropContact state, Vector2 at, float reach)
        {
            (state.LastFeet, state.CurrentFeet) = (state.CurrentFeet, state.LastFeet);
            state.CurrentFeet.Clear();
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                part.Step.TargetId);
            foreach (Actor actor in CombatTargeting.EnemiesAround(at, reach, enemies))
            {
                Vector3 foot = SpatialActorPose.Foot(actor);
                if (actor.isInAir()) foot.z = Mathf.Max(1f, foot.z);
                state.CurrentFeet[actor.id] = foot;
            }
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Fly(frame, frame.Progress, 0f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Fly(frame, 1f, frame.Progress);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & Surfaces) == 0) return;
            PouchArt art = Art(world, frame.Seed);
            Vector3 point = result.Point;
            Vector2 direction = result.DirectionOr(frame.Forward);
            bool open = result.Kind == SpellEventKind.Ground;
            float radius = Radius * WorldSpellEffects.GroundScale(frame.Size);
            float size = PouchArt.Size(frame);
            bool Allows(WorldTile tile) => tile != null && world.Cast.Allows(tile.posV3);
            bool Wet(Vector2 target) => OnSplashSurface(World.world, ConstructedAbilityService.BodyTerrain,
                Allows, point, target, radius);
            art.Drawing.BeginSpread(point, art.Normal, direction, result.Kind == SpellEventKind.Obstacle,
                result.Kind == SpellEventKind.WaterReached, Floor, Wet);
            world.KeepArt(frame.Seed, size > 1f ? VenomPouchGrandDrawing.SpreadTime : SplashTime,
                age => art.Splash(point, direction, age, size, open, Wet));
        }

        private static PouchArt Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new PouchArt(root, seed));
        }
    }

    private sealed class PouchArt(Transform root, int seed) : IDisposable
    {
        internal readonly VenomPouchDrawing Drawing = new(root, seed);
        internal Vector3 Normal = Vector3.forward;
        private VenomPouchGrandDrawing grand;

        internal static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Fly(in SpellFrame frame, float gather, float progress)
        {
            Vector2 axis = (Vector2)frame.Velocity + Vector2.up * frame.Velocity.z;
            if (axis.sqrMagnitude < .00001f) axis = frame.Forward + Vector2.up * .30f;
            axis.Normalize();
            float height = frame.Position.z - Floor(frame.Position);
            Drawing.Airborne(frame.Position, height, axis, progress, gather);
            float size = Size(frame);
            if (size <= 1f) return;
            grand ??= new VenomPouchGrandDrawing(root, seed);
            grand.Fly(frame.Position, height, axis, frame.Forward, size, progress);
        }

        internal void Splash(Vector3 point, Vector2 direction, float age, float size, bool open, Func<Vector2, bool> wet)
        {
            Drawing.Spread(age);
            if (size <= 1f) return;
            grand ??= new VenomPouchGrandDrawing(root, seed);
            grand.Spread(point, direction, age, size, open, wet);
        }

        public void Dispose()
        {
            Drawing.Dispose();
            grand?.Dispose();
        }
    }
}
