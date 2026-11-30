using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ScourGritCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ScourGritV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;
    private static readonly ConditionalWeakTable<SpellInstance, GritPass> states = new();

    internal static SpellRecipe Recipe { get; } = new(new GritShape())
    {
        Origin = AtFoot,
        Trajectory = Skim,
        Windup = Windup,
        Duration = ScourGritCast.Range / Speed,
        DurationByStep = DurationAt,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents =
        [
            new(SpellEventKind.Released, RememberPower, SpellRepeat.OncePerPart),
            new(SpellEventKind.Expired, SettleGround, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, BreakArmor, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied),
        ],
    };

    private static Vector3 AtFoot(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * Height;

    private static Vector3 Skim(in CastStep step, float age) =>
        Vector3.MoveTowards(step.Origin, new Vector3(step.Aim.x, step.Aim.y, step.Origin.z), age * Speed);

    private static float DurationAt(CastStep step) => Mathf.Max(.01f, Vector2.Distance(step.Origin, step.Aim) / Speed);

    private static GritPass State(SpellInstance part) => states.GetValue(part, static _ => new());

    private static void RememberPower(SpellEffectContext context) =>
        State(context.Part).Power = ((WorldSpellCast)context.World).Caster.GetExtend().GetPowerLevel();

    private static void SettleGround(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellInstance part = context.Part;
        Vector3 point = context.Result.Point;
        bool skims = part.Recipe.Trajectory == (TrajectoryRule)Skim;
        if (skims) point += (Vector3)part.Frame.Forward * State(part).Radius;
        if (point.z > Height + .01f || !cast.Allows(point) ||
            !DistrictSpellCast.OpenGround(WallSparkContact.TileAt(World.world, point))) return;
        context.Emit(new SpellEvent(SpellEventKind.Ground, (Vector2)point, direction: part.Frame.Forward));
    }

    private static void BreakArmor(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !actor.isAlive() || !WallSparkContact.IsGrounded(World.world, actor) ||
            !cast.Allows(touch.Point)) return;
        float duration = ApplyBreak(actor, cast.Caster, State(context.Part).Power);
        if (duration > 0f)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, touch.Point, actor.id, duration, touch.Direction));
    }

    private sealed class GritPass
    {
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Prior = new();
        internal readonly HashSet<long> Excluded = new();
        internal float Radius = ScourGritCast.Radius;
        internal float Limit = float.PositiveInfinity;
        internal float Power;
    }

    private sealed class GritShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellPose
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            CanAimAt(cast.Caster, step.Aim, cast.Order.WorldScope);

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            GritArt art = Art(world.Visuals, part.Step.Index);
            if (!art.HasLaunch) art.Aim = part.Step.Aim;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtFoot)
            {
                Vector2 foot = world.Caster.current_position;
                Vector2 offset = art.Aim - foot;
                float distance = offset.magnitude;
                Vector2 forward = distance > .0001f ? offset / distance : part.Step.Forward;
                float lead = Mathf.Min(.24f, distance * .5f);
                float radius = Mathf.Min(Radius * WorldSpellEffects.GroundScale(part.Frame.Size), distance - lead);
                State(part).Limit = Mathf.Max(.01f, distance - lead);
                Vector3 origin = (Vector3)(foot + forward * lead) + Vector3.forward * Height;
                Vector3? aim = part.Recipe.Trajectory == (TrajectoryRule)Skim
                    ? (Vector3)(art.Aim - forward * radius) : null;
                part.MoveOrigin(origin, forward, aim);
            }
            art.Start = part.Step.Origin;
            art.HasLaunch = true;
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 direction, float age) =>
            DrawCastingPose(caster, renderer, direction, age, age >= Windup);

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position, Radius * frame.Size, frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            GritPass state = State(part);
            Vector3 start = part.Frame.Position, end = next.Position;
            float radius = state.Radius = Mathf.Min(state.Limit, Radius * WorldSpellEffects.GroundScale(next.Size));
            var firstBody = new AbilityCapsule(0, start, start, radius, null);
            var lastBody = new AbilityCapsule(0, end, end, radius, null);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var wall = WallSparkContact.First(World.world, start, end, radius, null, cast.Order.WorldScope, kingdom,
                cast.Caster.id, cast.WorldAbility, useWallHeight: part.Recipe.Trajectory != (TrajectoryRule)Skim);
            if (wall.Fraction <= 1f)
                contacts.Add(new SpellContact(wall.Fraction,
                    new SpellEvent(SpellEventKind.Obstacle, wall.Point, direction: next.Forward)));
            float stop = wall.Fraction;
            if (WorldSpellCast.FindBarrier(cast.Caster, cast.Caster.id, kingdom, start, end, radius, out var ward) &&
                ward.Fraction < stop)
            {
                stop = ward.Fraction;
                contacts.Add(new SpellContact(stop, new SpellEvent(SpellEventKind.Blocked, ward.Point, direction: next.Forward)));
            }
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies((start + end) * .5f, Vector2.Distance(start, end) * .5f + radius + 1.6f,
                enemies, state.Excluded, state.Bodies);
            foreach (var body in state.Bodies)
            {
                Actor actor = World.world.units.get(body.Id);
                if (actor?.data == null || !WallSparkContact.IsGrounded(World.world, actor)) continue;
                AbilityCapsule last = body.Boundary;
                if (!state.Prior.TryGetValue(body.Id, out AbilityCapsule first)) first = last;
                if (AbilityPairSweep.FindWithin(firstBody, lastBody, first, last, 0f, 1f, stop,
                        out float at, out Vector3 point, out _) && cast.Allows(point))
                    contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, body.Id,
                        direction: next.Forward)));
            }
            state.Prior.Clear();
            foreach (var body in state.Bodies) state.Prior[body.Id] = body.Boundary;
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Fit(frame.Size).Gather(frame.Position, frame.Forward, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            GritArt art = Art(world, frame.Seed);
            Vector3 tip = frame.Position + (Vector3)frame.Forward * Radius * WorldSpellEffects.GroundScale(frame.Size);
            art.Fit(frame.Size).Flight(art.Start, tip, frame.Forward, frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            GritArt art = Art(world, frame.Seed);
            Vector2 direction = result.DirectionOr(frame.Forward);
            bool hit = (result.Kind & Stops) != 0;
            Vector3 point = hit ? result.Point : result.Point + (Vector3)direction * Radius;
            float time = frame.Age;
            float duration = GritArt.HeightScale(frame.Size) > 1f ? .57f : SettleTime;
            ScourGritDrawing drawing = art.Fit(frame.Size);
            world.KeepArt(frame.Seed, duration, age => drawing.Finish(art.Start, point, direction, time, age, duration, hit));
        }

        private static GritArt Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new GritArt(root, seed));
        }
    }

    private sealed class GritArt(Transform root, int seed) : IDisposable
    {
        internal Vector3 Start;
        internal Vector2 Aim;
        internal bool HasLaunch;
        private ScourGritDrawing drawing;
        private Vector3 size;

        internal static float HeightScale(Vector3 size) => Mathf.Max(WorldSpellEffects.GroundScale(size), size.z);

        internal ScourGritDrawing Fit(Vector3 nextSize)
        {
            if (drawing != null && (nextSize - size).sqrMagnitude < .000625f) return drawing;
            drawing?.Dispose();
            size = nextSize;
            return drawing = new ScourGritDrawing(root, seed, WorldSpellEffects.GroundScale(size),
                new SpellAppearance(HeightScale(size), 0f));
        }

        public void Dispose() => drawing?.Dispose();
    }
}
