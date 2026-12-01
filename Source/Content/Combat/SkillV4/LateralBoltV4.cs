using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>横弧用原来的蓄电和触点光，身体和挡面按雷头实际走过的范围决定。</summary>
internal static class LateralBoltV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle;
    private static readonly ConditionalWeakTable<SpellInstance, Bodies> bodies = new();
    private static readonly HashSet<long> excluded = new();

    internal static SpellRecipe Recipe { get; } = new(new BoltShape())
    {
        Windup = LateralBoltCast.Windup,
        Origin = AtShoulder,
        Trajectory = Fly,
        Duration = .26f,
        DurationByStep = Duration,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents = [new(SpellEventKind.Expired, Arrive, SpellRepeat.OncePerPart, emits: SpellEventKind.Arrived)],
        Effects = [WorldSpellEffects.Damage(LateralBoltCast.BaseDamage, ElementComposition.Static.Lightning)],
    };

    private static void Arrive(SpellEffectContext context) =>
        context.Emit(new SpellEvent(SpellEventKind.Arrived, context.Result.Point, direction: context.Part.Frame.Forward));

    private static Vector3 AtShoulder(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .58f;

    private static float Duration(CastStep step) =>
        Mathf.Max(.001f, Vector3.Distance(step.Origin, step.Aim) / LateralBoltCast.Speed);

    private static Vector3 Fly(in CastStep step, float age) =>
        Vector3.MoveTowards(step.Origin, step.Aim, age * LateralBoltCast.Speed);

    private sealed class Bodies(ConstructionWorldScope scope)
    {
        internal readonly List<CombatTargeting.TargetBody> Current = new();
        internal readonly Dictionary<long, AbilityCapsule> Previous = new();
        internal ConstructionWorldScope Scope { get; } = scope;
    }

    private sealed class BoltShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellPose
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtShoulder) return;
            var step = part.Step;
            var launch = LateralBoltCast.ReadLine(world.Caster, step.Aim, step.Forward);
            part.MoveOrigin(launch.Start, launch.Direction, part.Recipe.Trajectory == (TrajectoryRule)Fly ? launch.End : step.Aim);
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            LateralBoltCast.PaintSend(caster, renderer, forward, elapsed, elapsed >= LateralBoltCast.Windup);

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Vector3 start = part.Frame.Position, end = next.Position;
            float size = LateralBoltCast.Radius * WorldSpellEffects.GroundScale(next.Size);
            var shapeBefore = new AbilityCapsule(0, start, start, size, null);
            var shapeAfter = new AbilityCapsule(0, end, end, size, null);
            Bodies tracked = BodyTrack(part, world);
            Kingdom kingdom = world.AttackKingdom ?? world.Caster.kingdom;
            var block = WallSparkContact.First(World.world, start, end, size, null, tracked.Scope, kingdom, world.Caster.id);
            if (block.Fraction <= 1f)
                contacts.Add(new SpellContact(block.Fraction, new SpellEvent(SpellEventKind.Obstacle, block.Point,
                    block.Tile?.tile_id ?? 0, direction: next.Forward)));

            var enemies = new CombatTargeting.CastEnemies(world.Caster.id, kingdom, part.Step.TargetId);
            CombatTargeting.CaptureBodies((start + end) * .5f, Vector2.Distance(start, end) * .5f + 1.5f,
                enemies, excluded, tracked.Current);
            foreach (var body in tracked.Current)
            {
                if (!tracked.Previous.TryGetValue(body.Id, out var before)) before = body.Boundary;
                if (AbilityPairSweep.FindWithin(shapeBefore, shapeAfter, before, body.Boundary, 0f, 1f, block.Fraction,
                        out float fraction, out Vector3 point, out _) && world.Allows(point))
                    contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Actor, point, body.Id,
                        direction: next.Forward)));
            }
            tracked.Previous.Clear();
            foreach (var body in tracked.Current) tracked.Previous[body.Id] = body.Boundary;
            return SpellEventKind.None;
        }

        private static Bodies BodyTrack(SpellInstance part, WorldSpellCast world) =>
            bodies.GetValue(part, _ => new Bodies(world.Order.WorldScope is { } scope
                ? new ConstructionWorldScope(scope.IsValid, (_, tile) => scope.Allows(world.WorldAbility, tile))
                : null));

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * LateralBoltCast.Radius, frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            BoltArt art = Art(world, frame);
            art.Launch = frame.Position;
            art.Drawing.Gather(frame.Position, frame.Forward, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            BoltArt art = Art(world, frame);
            art.Drawing.Travel(art.Launch, frame.Position, frame.Forward, frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Released)
            {
                Art(world, frame).Launch = result.Point;
                return;
            }
            if ((result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            BoltArt art = Art(world, frame);
            Vector3 point = result.Point;
            Vector2 forward = result.DirectionOr(frame.Forward);
            float clock = frame.Age;
            var ending = result.Kind == SpellEventKind.Actor ? LateralBoltCast.Ending.Contact :
                result.Kind == SpellEventKind.Obstacle ? LateralBoltCast.Ending.Blocked : LateralBoltCast.Ending.Empty;
            world.KeepArt(frame.Seed, LateralBoltCast.Fade,
                age => art.Drawing.Finish(art.Launch, point, forward, clock, age, ending));
        }

        private static BoltArt Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            BoltArt art = world.UseArt(frame.Seed, root => new BoltArt(new LateralBoltDrawing(root, seed)));
            art.Drawing.SetSize(frame.Size);
            return art;
        }
    }

    private sealed class BoltArt(LateralBoltDrawing drawing) : IDisposable
    {
        internal LateralBoltDrawing Drawing { get; } = drawing;
        internal Vector3 Launch { get; set; }
        public void Dispose() => Drawing.Dispose();
    }
}
