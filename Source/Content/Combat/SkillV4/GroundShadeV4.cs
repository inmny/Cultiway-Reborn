using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.GroundShadeCast;
using Ending = Cultiway.Content.Combat.BasicSpells.GroundShadeDrawing.Ending;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GroundShadeV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;
    private static readonly ConditionalWeakTable<SpellInstance, ShadeContact> states = new();

    internal static SpellRecipe Recipe { get; } = new(new ShadeShape())
    {
        Origin = SpellOrigins.AtSource,
        Trajectory = Glide,
        Windup = ReleaseAt,
        Duration = (GroundShadeCast.Range - EdgeRadius) / Speed,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Neg)],
    };

    private static Vector3 Glide(in CastStep step, float time) =>
        step.Origin + (Vector3)step.Forward * (Speed * time);

    private static bool Open(WorldSpellCast cast, WorldTile tile) => HasGround(tile) && cast.Allows(tile.posV3);
    private static bool Open(WorldSpellCast cast, Vector2 point) => Open(cast, WallSparkContact.TileAt(World.world, point));

    private sealed class ShadeContact
    {
        internal readonly HashSet<long> Excluded = new();
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Before = new();
        internal Func<WorldTile, bool> Ground;
    }

    private sealed class ShadeShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            Vector3 origin = part.Step.Origin;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                origin = SpatialActorPose.Foot(world.Caster);
            Vector2 offset = (Vector2)part.Step.Aim - (Vector2)origin;
            Vector2 forward = offset.sqrMagnitude > .0001f ? offset.normalized : part.Step.Forward;
            part.MoveOrigin(origin, forward);
            Art(world.Visuals, part.Frame.Seed, forward).Start = origin;
        }

        private static float Radius(in SpellFrame frame) => EdgeRadius * ReleaseForm(frame.Age) * frame.Size.z;
        private static float Span(in SpellFrame frame) => ((EdgeSpan + EdgeRadius) * WorldSpellEffects.GroundScale(frame.Size) -
            EdgeRadius) * ReleaseForm(frame.Age);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position + Vector3.forward * Radius(frame),
                new Vector3(Mathf.Max(0f, Span(frame)) + Radius(frame), Radius(frame), Radius(frame)),
                frame.Forward, false);

        private static AbilityCapsule Face(in SpellFrame frame)
        {
            float radius = Radius(frame);
            Vector3 centre = frame.Position + Vector3.forward * radius;
            Vector2 direction = frame.Forward;
            Vector3 side = new Vector3(-direction.y, direction.x) * Mathf.Max(0f, Span(frame));
            return new AbilityCapsule(0, centre - side, centre + side, radius, null);
        }

        private static AbilityCapsule OnFloor(Vector2 point) => new(0, point, point, 0f, null);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            ShadeContact state = states.GetValue(part, static _ => new());
            state.Ground ??= tile => Open(cast, tile);
            AbilityCapsule from = Face(part.Frame), to = Face(next);
            float blocked = FirstBlock(World.world, state.Ground, from, to, out Vector3 wall, out _);
            if (blocked <= 1f)
                contacts.Add(new SpellContact(blocked, new SpellEvent(SpellEventKind.Obstacle, wall, direction: next.Forward)));
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            if (WorldSpellCast.FindBarrier(cast.Caster, cast.Caster.id, kingdom, part.Frame.Position,
                    next.Position, to.Radius, out var ward) && ward.Fraction < blocked)
            {
                blocked = ward.Fraction;
                contacts.Add(new SpellContact(blocked, new SpellEvent(SpellEventKind.Blocked, ward.Point, direction: next.Forward)));
            }
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            Vector2 centre = (part.Frame.Position + next.Position) * .5f;
            float reach = Vector2.Distance(part.Frame.Position, next.Position) * .5f + Mathf.Abs(Span(next)) + 1.65f;
            CombatTargeting.CaptureBodies(centre, reach, enemies, state.Excluded, state.Bodies);
            foreach (var body in state.Bodies)
            {
                AbilityCapsule last = body.Boundary;
                if (!state.Before.TryGetValue(body.Id, out AbilityCapsule first)) first = last;
                if (!AbilityPairSweep.FindWithin(from, to, first, last, 0f, 1f, blocked, out float at, out Vector3 point, out _)) continue;
                Vector3 foot = Vector3.Lerp(first.A, last.A, at);
                if (Open(cast, point) && Open(cast, foot) &&
                    FirstBlock(World.world, state.Ground, OnFloor(point), OnFloor(foot), out _, out _) > 1f)
                    contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, body.Id, direction: next.Forward)));
            }
            state.Before.Clear();
            foreach (var body in state.Bodies) state.Before[body.Id] = body.Boundary;
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Paint(Art(world, frame.Seed, frame.Forward), frame, Ending.Gliding, default,
                    (frame.Progress - 1f) * ReleaseAt, 0f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Paint(Art(world, frame.Seed, frame.Forward), frame, Ending.Gliding, default, frame.Age, 0f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            ShadeArt art = Art(world, frame.Seed, frame.Forward);
            Ending ending = result.Kind == SpellEventKind.Actor ? Ending.Contact :
                result.Kind == SpellEventKind.Expired ? Ending.Spent : Ending.Blocked;
            float duration = ShadeArt.Size(frame.Size) > 1f ? GroundShadeGrandDrawing.Fade : GroundShadeDrawing.Life(ending);
            Vector3 point = result.Point;
            SpellFrame stopped = frame;
            world.KeepArt(frame.Seed, duration, age => Paint(art, stopped, ending, point, stopped.Age + age, age));
        }

        private static void Paint(ShadeArt art, in SpellFrame frame, Ending ending, Vector3 impact, float time, float settle)
        {
            float radius = Radius(frame);
            float span = Mathf.Max(0f, Span(frame));
            Vector2 face = (Vector2)frame.Position + frame.Forward * radius;
            float lift = Mathf.Max(0f, frame.Position.z);
            art.Draw(ending, face, span + radius, time, impact, settle, lift, ShadeArt.Size(frame.Size));
        }

        private static ShadeArt Art(WorldSpellBrush world, int part, Vector2 forward) =>
            world.UseArt(part, root => new ShadeArt(root, forward, point => Open(world.Cast, point)));
    }

    private sealed class ShadeArt(Transform root, Vector2 forward, Func<Vector2, bool> opens) : IDisposable
    {
        private readonly GroundShadeDrawing drawing = new(root, forward, opens);
        private GroundShadeGrandDrawing grand;
        private float lastSize;
        internal Vector2 Start;

        internal static float Size(Vector3 size) => Mathf.Max(WorldSpellEffects.GroundScale(size), size.z);

        internal void Draw(Ending ending, Vector2 face, float width, float time, Vector3 impact, float settle,
            float lift, float size)
        {
            drawing.Draw(ending, Start, face, width, time, impact, settle, lift);
            if (size <= 1f) return;
            if (grand == null || Mathf.Abs(lastSize - size) > .025f)
            {
                grand?.Dispose();
                lastSize = size;
                grand = new GroundShadeGrandDrawing(root, forward, opens, new SpellAppearance(size, 0f));
            }
            grand.Draw(ending, Start, face, width, time - settle, settle, lift);
        }

        public void Dispose()
        {
            drawing.Dispose();
            grand?.Dispose();
        }
    }
}
