using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SkySpearCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SkySpearV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;
    internal static SpellRecipe Recipe { get; } = new(new SpearShape())
    {
        Origin = AtHand,
        Trajectory = Fly,
        Windup = Windup,
        Duration = .40f,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wind)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * .55f + Vector3.forward * .45f;

    private static Vector3 Fly(in CastStep step, float age) =>
        step.Origin + (step.Aim - step.Origin).normalized * (age * Speed);

    private sealed class SpearShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor caster = cast.Caster;
            bool byHand = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;
            BodyControlLease stance = null;
            if (byHand && part.Recipe.Count == 1)
            {
                stance = BodyControlState.TryAcquire(caster.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                caster.stopMovement();
            }
            Actor target = WorldSpellEffects.ActorAtSlot(part.Step, actor =>
                SkillTargetRelationResolver.IsHostile(caster, actor, cast.AttackKingdom));
            Vector3 aim = target == null ? part.Step.Aim :
                SpatialActorPose.Foot(target) + Vector3.forward * (SpatialActorPose.Height(target) * .62f);
            Vector2 delta = (Vector2)aim - caster.current_position;
            Vector2 facing = delta.sqrMagnitude > .0001f ? delta.normalized : part.Step.Forward;
            part.MoveOrigin(part.Step.Origin, facing, aim);
            var art = cast.Visuals.UseArt(part.Step.Index, root => new SpearArt(root, cast, part, byHand));
            return new SpearControl(cast, part, art, stance);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (cast.Visuals.ContinueArt<SpearArt>(part.Step.Index) is not { } art) return;
            if (art.ByHand)
            {
                Vector3 hand = Hand(cast.Caster, part.Step.Forward, 0f, 1f);
                AimFrom(hand, part.Step.Aim, part.Step.Forward, out _, out Vector3 tip);
                part.MoveOrigin(tip, part.Step.Forward);
            }
            if (part.Recipe.Trajectory == (TrajectoryRule)Fly)
            {
                float overrun = Mathf.Clamp(SkySpearCast.Range - Vector2.Distance(cast.Caster.current_position,
                    part.Step.Aim), 0f, .48f);
                part.Duration = Mathf.Max(.01f, (Vector3.Distance(part.Step.Origin, part.Step.Aim) + overrun) / Speed);
            }
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position - (Vector3)frame.Forward * (BladeLength * .5f), new Vector3(BladeRadius,
                BladeLength * .5f, BladeRadius) * WorldSpellEffects.GroundScale(frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<SpearArt>(frame.Seed) is { } art)
                art.Draw(frame, true);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<SpearArt>(frame.Seed) is { } art)
                art.Draw(frame, false);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & (Stops | SpellEventKind.Expired)) == 0 || brush is not WorldSpellBrush world ||
                world.FindArt<SpearArt>(frame.Seed) is not { } art) return;
            SpellFrame last = frame;
            Vector3 point = result.Point;
            SkySpearDrawing.End end = result.Kind switch
            {
                SpellEventKind.Actor => SkySpearDrawing.End.Body,
                SpellEventKind.Blocked => SkySpearDrawing.End.Barrier,
                SpellEventKind.Obstacle => SkySpearDrawing.End.Wall,
                _ => SkySpearDrawing.End.Open,
            };
            world.KeepArt(frame.Seed, Fade, age => art.Settle(last, point, end, age));
        }
    }

    private sealed class SpearControl(WorldSpellCast cast, SpellInstance part, SpearArt art, BodyControlLease stance)
        : IWorldSpellControl
    {
        public bool CanRelease() => stance?.IsHeld != false && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.Age >= Recovery) stance?.Dispose();
            art.Sweep(part.Frame, next, contacts);
        }

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed)
        {
            if (actor != cast.Caster || stance?.IsHeld != true) return false;
            float age = elapsed - part.Step.Start;
            float progress = Mathf.Clamp01(1f + age / Windup);
            return PaintPose(actor, renderer, part.Step.Forward, age < 0f ? Mathf.Sin(progress * Mathf.PI) : 0f,
                age < 0f ? progress * progress : 1f - Mathf.SmoothStep(0f, 1f, age / Recovery));
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class SpearArt(Transform root, WorldSpellCast cast, SpellInstance part, bool byHand) : IDisposable
    {
        internal bool ByHand => byHand;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> excluded = new();
        private readonly SkySpearDrawing drawing = new(root, new SpellAppearance(part.Recipe.VisualScale,
            part.Recipe.GrowthSeconds));

        private Vector3 Axis(in SpellFrame frame) => frame.Velocity.sqrMagnitude > .0001f ? frame.Velocity.normalized :
            frame.Aim != frame.Position ? (frame.Aim - frame.Position).normalized : (Vector3)frame.Forward;

        internal void Draw(in SpellFrame frame, bool gather)
        {
            Vector3 tip = frame.Position, axis = Axis(frame);
            if (gather)
            {
                if (byHand)
                {
                    float progress = frame.Progress;
                    Vector3 hand = Hand(cast.Caster, part.Step.Forward, Mathf.Sin(progress * Mathf.PI), progress * progress);
                    AimFrom(hand, part.Step.Aim, part.Step.Forward, out axis, out tip);
                }
                drawing.Gather(tip, axis, frame.Progress, frame.Forward.y > .16f, Windup * frame.Progress);
            }
            else drawing.Flight(tip, axis, frame.Age, frame.Forward.y > .16f && frame.Age <= .075f, Windup + frame.Age);
        }

        internal void Sweep(in SpellFrame first, in SpellFrame next, List<SpellContact> contacts)
        {
            var before = Blade(first.Position, Axis(first), WorldSpellEffects.GroundScale(first.ContactSize));
            var after = Blade(next.Position, Axis(next), WorldSpellEffects.GroundScale(next.ContactSize));
            float at = float.PositiveInfinity;
            Vector3 point = default;
            SpellEventKind kind = SpellEventKind.None;
            if (ClipWall(World.world, before, after, out at, out point)) kind = SpellEventKind.Obstacle;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            if (ConstructedAbilityService.TryClipSkySpear(before, after, kingdom, cast.Caster.id,
                out float shieldAt, out Vector3 shield) && shieldAt < at)
            {
                at = shieldAt;
                point = shield;
                kind = SpellEventKind.Blocked;
            }
            long target = 0;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom, part.Step.TargetId);
            CombatTargeting.CaptureBodies(next.Position, 2.5f, enemies, excluded, bodies);
            foreach (var body in bodies)
            {
                AbilityCapsule prior = previous.TryGetValue(body.Id, out AbilityCapsule earlier) ? earlier : body.Boundary;
                if (!TryAirContact(before, after, prior, body.Boundary, out float contact, out Vector3 touch, out Vector3 foot) ||
                    contact > at || contact == at && (target == 0 || body.Id >= target) ||
                    !cast.Allows(foot) || !cast.Allows(touch)) continue;
                at = contact;
                point = touch;
                target = body.Id;
                kind = SpellEventKind.Actor;
            }
            if (kind != SpellEventKind.None)
                contacts.Add(new SpellContact(at, new SpellEvent(kind, point, target, direction: next.Forward)));
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
        }

        internal void Settle(in SpellFrame frame, Vector3 point, SkySpearDrawing.End end, float age) =>
            drawing.Settle(frame.Position, point, Axis(frame), end, age, Windup + frame.Age);

        public void Dispose() => drawing.Dispose();
    }
}
