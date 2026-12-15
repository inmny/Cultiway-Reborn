using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SandMeteorCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SandMeteorV4
{
    private const SpellEventKind Stops = SpellEventKind.Ground | SpellEventKind.Obstacle | SpellEventKind.TileContact;

    internal static SpellRecipe Recipe { get; } = new(new MeteorShape())
    {
        Origin = AtLaunch,
        Trajectory = Descend,
        Windup = FallAt,
        Duration = FallLimit - FallAt,
        Contact = new ContactRule(Stops | SpellEventKind.Actor, Stops),
        ContactEvents = [new(SpellEventKind.Ground, SpellOperations.Bind(TouchGroundedEnemies, SpellOperations.Touch), SpellRepeat.OncePerPart, emits: SpellEventKind.Actor)],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth)],
    };

    private static Vector3 AtLaunch(in CastAim aim, Vector3 slot) =>
        ReadLaunch(aim.Source, aim.Forward.x >= 0f, slot, ConstructedAbilityService.BodyTerrain, out _, out _);

    private static Vector3 Descend(in CastStep step, float age) =>
        Vector3.LerpUnclamped(step.Origin, step.Aim, TravelAt(FallAt + age));

    private static float Reach(Vector3 size) => SandMeteorCast.Radius * WorldSpellEffects.GroundScale(size);

    private static Vector3 Tail(SpellInstance part, float age, float scale)
    {
        CastStep step = part.Step;
        Vector3 from = part.PlannedAt(age - .015f);
        Vector3 to = part.PlannedAt(age + .015f);
        Vector3 back = from - to;
        if (back.sqrMagnitude < 1e-8f) back = step.Origin - step.Aim;
        return (back.sqrMagnitude > 1e-8f ? back.normalized : Vector3.forward) * (BodyLength * scale);
    }

    private static void TouchGroundedEnemies(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Vector3 surface = context.Result.Point;
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
        var terrain = ConstructedAbilityService.BodyTerrain;
        foreach (Actor actor in CombatTargeting.EnemiesAround(surface, Reach(context.Part.Frame.Size), enemies))
        {
            Vector2 foot = actor.current_position;
            float height = actor.position_height;
            if (height > GroundReach || actor.isInAir() || actor.under_forces || actor.isAffectedByLiquid() ||
                context.Result.Ground is { } area && !WorldSpellEffects.IncludesGround(area, foot) ||
                !OpenPath(World.world, cast.Order.WorldScope, cast.WorldAbility, terrain, surface, foot)) continue;
            context.Emit(new SpellEvent(SpellEventKind.Actor, new Vector3(foot.x, foot.y, height), actor.id,
                direction: (foot - (Vector2)surface).normalized, ground: context.Result.Ground));
        }
    }

    private sealed class MeteorShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            Art(cast.Visuals, part.Step.Index).Part = part;

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Part = part;
            var terrain = ConstructedAbilityService.BodyTerrain;
            Vector3 aim = part.Step.Aim;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtLaunch)
            {
                Vector3 launch = ReadLaunch(cast.Caster.current_position, cast.Caster.flip, aim, terrain,
                    out Vector3 landing, out Vector2 direction);
                part.MoveOrigin(launch, direction,
                    part.Recipe.Trajectory == (TrajectoryRule)Descend ? landing : aim);
            }
            else if (part.Recipe.Trajectory == (TrajectoryRule)Descend)
            {
                aim.z = GroundAt(terrain, aim) + BodyRadius;
                part.MoveOrigin(part.Step.Origin, part.Step.Forward, aim);
            }
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            SpellFrame previous = part.Frame;
            Vector3 from = previous.Position, to = next.Position;
            Vector3 rear = Tail(part, next.Age, next.Size.y);
            var first = new AbilityCapsule(0, from, from + Tail(part, previous.Age, previous.Size.y),
                BodyRadius * previous.Size.x, null);
            var last = new AbilityCapsule(0, to, to + rear, BodyRadius * next.Size.x, null);
            Contact hit = FirstContact(World.world, cast.Order.WorldScope, cast.WorldAbility,
                ConstructedAbilityService.BodyTerrain, rear, first, last);
            if (hit.Fraction > 1f) return SpellEventKind.None;
            SpellEventKind kind = hit.Kind switch
            {
                Surface.Ground => SpellEventKind.Ground,
                Surface.Loose => SpellEventKind.TileContact,
                _ => SpellEventKind.Obstacle,
            };
            MeteorArt art = Art(cast.Visuals, part.Step.Index);
            float radius = Reach(next.Size);
            var area = SpellGroundFootprint.Circle(hit.Point, radius, next.Forward);
            contacts.Add(new SpellContact(hit.Fraction,
                new SpellEvent(kind, hit.Point, amount: kind == SpellEventKind.Ground ? radius : 0f,
                    direction: next.Forward, ground: kind == SpellEventKind.Ground ? GroundCoverageV4.Resolve(cast, area,
                        part.Step.FollowPermission, GroundCoverageV4.Surface.Ground,
                        point => OpenPath(World.world, cast.Order.WorldScope, cast.WorldAbility, ConstructedAbilityService.BodyTerrain, hit.Point, point)) : null), () => art.Impact = hit));
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(BodyRadius, BodyLength * .5f, BodyRadius), frame.Size),
                frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(world.Cast, frame, FallAt * frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(world.Cast, frame, FallAt + frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & Stops) == 0) return;
            MeteorArt art = Art(world, frame.Seed);
            SpellFrame ended = frame;
            float clock = FallAt + frame.Age;
            world.KeepArt(frame.Seed, ScatterFor, age => art.Draw(world.Cast, ended, clock + age, clock));
        }

        private static MeteorArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new MeteorArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class MeteorArt(Transform root, int seed) : IDisposable
    {
        internal SpellInstance Part;
        internal Contact Impact;
        private SandMeteorDrawing drawing;
        private float visual;

        private float ProgressAt(float clock) => Part.Recipe.Swarm is not { Path.Length: > 0 } &&
            Part.Recipe.FlightRoute == SpellFlightRoute.Native && Part.Recipe.Trajectory == (TrajectoryRule)Descend
            ? TravelAt(clock) : Mathf.Clamp01((clock - FallAt) / Part.Duration);

        private Vector3 FrontAt(float clock) =>
            Part.PlannedAt(Mathf.Clamp(clock - FallAt, 0f, Part.Duration));

        internal void Draw(WorldSpellCast cast, in SpellFrame frame, float clock, float contact = -1f)
        {
            float scale = frame.DetailScale;
            if (drawing == null || Mathf.Abs(scale - visual) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new SandMeteorDrawing(root, seed, new SpellAppearance(scale, 0f), FrontAt, ProgressAt);
            }
            drawing.Draw(clock, Part.Step.Aim, Tail(Part, frame.Age, frame.ContactSize.y), frame.Forward,
                ConstructedAbilityService.BodyTerrain, cast.Order.WorldScope, cast.WorldAbility, Impact, contact,
                Reach(frame.ContactSize), frame.ContactSize.x);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
