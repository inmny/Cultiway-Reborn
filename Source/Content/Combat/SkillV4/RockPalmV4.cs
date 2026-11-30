using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RockPalmCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RockPalmV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new PalmShape())
    {
        Origin = PalmOrigin,
        Trajectory = Push,
        Windup = Windup,
        Duration = FullTravel,
        DurationByStep = Travel,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth)],
    };

    private static float HalfLength(float distance) => Mathf.Min(.51f, distance * .48f);
    private static float Launch(float distance) => Mathf.Min(.64f, distance - HalfLength(distance));

    private static Vector3 PalmOrigin(in CastAim aim, Vector3 slot) =>
        (Vector2)aim.Source + aim.Forward * Launch(Vector2.Distance(aim.Source, slot));

    private static float Depth(in CastStep step) => Mathf.Max(0f, Vector2.Distance(step.Origin, step.Aim) - .51f);
    private static float Travel(CastStep step) => Mathf.Lerp(.12f, FullTravel, Depth(step) / 2.85f);

    private static Vector3 Push(in CastStep step, float age)
    {
        Vector3 target = step.Origin + (Vector3)(step.Forward * Depth(step));
        target.z = step.Aim.z;
        return Vector3.Lerp(step.Origin, target, Mathf.Clamp01(age / Travel(step)));
    }

    private sealed class PalmShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor caster = cast.Caster;
            Vector2 foot = caster.current_position;
            BodyControlLease stance = null;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)PalmOrigin && part.Recipe.Count == 1)
            {
                stance = BodyControlState.TryAcquire(caster.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                caster.stopMovement();
            }
            return new PalmControl(cast, part, Art(cast.Visuals, part.Step.Index), stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            PalmArt art = Art(cast.Visuals, part.Step.Index);
            Vector2 foot = cast.Caster.current_position;
            Vector2 delta = (Vector2)part.Step.Aim - foot;
            art.Half = HalfLength(delta.magnitude);
            art.Lead = Launch(delta.magnitude);
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)PalmOrigin && delta.sqrMagnitude > .000001f)
                part.MoveOrigin(foot + delta.normalized * art.Lead, delta.normalized);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position + Vector3.forward * .26f,
                Vector3.Scale(new Vector3(.76f, .51f, .26f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            PalmArt art = Art(world, frame.Seed);
            art.Draw(frame, art.Form(frame, Mathf.SmoothStep(0f, 1f, frame.Progress)), frame.Progress * Windup);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            PalmArt art = Art(world, frame.Seed);
            art.Draw(frame, art.Form(frame, 1f), Windup + frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not
                (SpellEventKind.Actor or SpellEventKind.Obstacle or SpellEventKind.Expired)) return;
            PalmArt art = Art(world, frame.Seed);
            AbilityCapsule shape = art.End.Prism == null ? art.Form(frame, 1f) : art.End;
            bool chips = result.Kind == SpellEventKind.Actor || art.Hard;
            SpellFrame stopped = frame;
            Vector3 point = result.Point;
            float clock = Windup + frame.Age;
            world.KeepArt(frame.Seed, Fade, age => art.Draw(stopped, shape, clock + age, clock, age, point, chips));
        }

        private static PalmArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new PalmArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class PalmControl(WorldSpellCast cast, SpellInstance part, PalmArt art, BodyControlLease stance,
        Vector2 foot) : IWorldSpellControl
    {
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> before = new();
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private bool Stable => stance == null || stance.IsHeld && Steady(cast.Caster) &&
            (cast.Caster.current_position - foot).sqrMagnitude <= .12f * .12f;

        public bool CanRelease() => Stable && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed) =>
            actor == cast.Caster && stance?.IsHeld == true && RockPalmDrawing.PaintCaster(renderer, part.Step.Forward,
                elapsed - (part.Step.Start - part.Recipe.Windup), -1f);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            MapBox map = World.world;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            SpellFrame previous = part.Frame;
            AbilityCapsule from = art.Form(previous, 1f), to = art.Form(next, 1f);
            bool airborne = previous.Position.z > .035f || next.Position.z > .035f;
            if (previous.Age == 0f)
            {
                AbilityCapsule forming = art.Form(previous, 0f);
                float blocked = FirstWall(map, scope, kingdom, cast.Caster.id, forming, from,
                    AbilityContactIndex.Swept(forming, from), airborne, out Vector3 hitAt, out WorldTile tile, out bool hard);
                if (blocked <= 1f)
                {
                    Stop(forming.At(from, blocked), hitAt, next.Forward, 0f, tile, hard, contacts);
                    return;
                }
            }
            Bounds bounds = AbilityContactIndex.Swept(from, to);
            float first = FirstWall(map, scope, kingdom, cast.Caster.id, from, to, bounds, airborne,
                out Vector3 point, out WorldTile wall, out bool chips);
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies(bounds.center, bounds.extents.magnitude + 2f, enemies, noExclusions, bodies);
            long victim = 0;
            foreach (var body in bodies)
            {
                if (!before.TryGetValue(body.Id, out AbilityCapsule prior)) prior = body.Boundary;
                if (!FindBody(map, scope, from, to, bounds, prior, body.Boundary, out float at, out Vector3 hit) ||
                    at > first || at == first && (victim == 0 || body.Id >= victim)) continue;
                first = at;
                victim = body.Id;
                point = hit;
            }
            if (victim != 0)
            {
                art.End = from.At(to, first);
                contacts.Add(new SpellContact(first, new SpellEvent(SpellEventKind.Actor, point, victim,
                    direction: next.Forward)));
            }
            else if (first <= 1f) Stop(from.At(to, first), point, next.Forward, first, wall, chips, contacts);
            before.Clear();
            foreach (var body in bodies) before[body.Id] = body.Boundary;
            if (next.Age >= Recover) stance?.Dispose();
        }

        private void Stop(AbilityCapsule shape, Vector3 point, Vector2 direction, float at, WorldTile wall, bool hard,
            List<SpellContact> contacts)
        {
            art.End = shape;
            art.Hard = hard;
            contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, point, wall?.tile_id ?? 0,
                direction: direction)));
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class PalmArt(Transform root, int seed) : IDisposable
    {
        internal float Half = .51f, Lead = .64f;
        internal AbilityCapsule End;
        internal bool Hard;
        private RockPalmDrawing drawing;

        internal AbilityCapsule Form(in SpellFrame frame, float form)
        {
            Vector2 slip = (frame.Forward * (Lead * .48f) + frame.Side * .29f) * (1f - form);
            return ShapeAt(frame.Position - (Vector3)slip, frame.Forward, Half * frame.ContactSize.y,
                frame.ContactSize.x, form);
        }

        internal void Draw(in SpellFrame frame, in AbilityCapsule shape, float clock, float stopped = -1f,
            float after = -1f, Vector3 point = default, bool chipped = false)
        {
            drawing ??= new RockPalmDrawing(root, seed, new SpellAppearance(frame.Size.z / frame.ContactSize.z, 0f));
            Vector2 centre = (Vector2)shape.A + Vector2.up * (shape.A.z - .26f);
            drawing.Draw(centre, frame.Forward, shape, point, clock, stopped, after, chipped);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
