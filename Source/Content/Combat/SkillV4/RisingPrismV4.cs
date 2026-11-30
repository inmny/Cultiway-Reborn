using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RisingPrismCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RisingPrismV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle;
    internal static SpellRecipe Recipe { get; } = new(new PrismShape())
    {
        Origin = AtHand,
        Trajectory = Rise,
        Windup = Windup,
        Duration = .58f,
        DurationByStep = static step => TravelTime(step),
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Ice)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * .28f + Vector3.forward * .45f;

    private static float TravelTime(in CastStep step) =>
        Mathf.Lerp(.26f, .58f, Vector2.Distance(step.Origin, step.Aim) / RisingPrismCast.Range);

    private static Vector3 Rise(in CastStep step, float time)
    {
        float progress = Mathf.Clamp01(time / TravelTime(step));
        Vector3 position = Vector3.Lerp(step.Origin, step.Aim, progress);
        position.z = Mathf.Lerp(step.Origin.z, step.Aim.z, progress * (.28f + .72f * progress));
        return position;
    }

    private static float Floor(Vector2 point) => ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;

    private sealed class PrismShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            BodyControlLease stance = null;
            if (UsesHand(part) && part.Recipe.Count == 1)
            {
                stance = BodyControlState.TryAcquire(cast.Caster.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                cast.Caster.stopMovement();
            }
            var art = cast.Visuals.UseArt(part.Step.Index, root => new PrismArt(root, cast, part));
            return new PrismControl(cast, part, art, stance);
        }

        private static bool UsesHand(SpellInstance part) =>
            !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            float height = SpatialActorPose.Height(cast.Caster);
            Vector3 origin = UsesHand(part)
                ? Hand(cast.Caster, part.Step.Forward, part.Step.Aim, Mathf.Clamp(height, .55f, 1.15f), 1f)
                : part.Step.Origin;
            Vector3 aim = part.Step.Aim;
            if (part.Recipe.Trajectory == (TrajectoryRule)Rise)
                aim.z = Mathf.Max(origin.z + Floor(origin) - Floor(aim) + .65f * height, 1.65f * height);
            part.MoveOrigin(origin, part.Step.Forward, aim);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.24f, .53f, .30f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<PrismArt>(frame.Seed) is { } art)
                art.Draw(frame, true);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<PrismArt>(frame.Seed) is { } art)
                art.Draw(frame, false);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0 ||
                world.FindArt<PrismArt>(frame.Seed) is not { } art) return;
            SpellFrame last = frame;
            Vector3 point = result.Point;
            bool shattered = result.Kind != SpellEventKind.Expired;
            world.KeepArt(frame.Seed, art.FadeTime, age => art.End(last, point, age, shattered));
        }
    }

    private sealed class PrismControl(WorldSpellCast cast, SpellInstance part, PrismArt art, BodyControlLease stance)
        : IWorldSpellControl
    {
        public bool CanRelease() => (stance?.IsHeld != false) && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.Age >= Recovery) stance?.Dispose();
            art.Sweep(part.Frame, next, contacts);
        }

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed)
        {
            if (stance?.IsHeld != true || actor != cast.Caster) return false;
            float time = elapsed - part.Step.Start;
            float reach = time < 0f ? Mathf.Clamp01(1f + time / Windup) : 1f - Mathf.Clamp01(time / Recovery);
            return PaintPose(actor, renderer, part.Step.Forward, reach);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class PrismArt(Transform root, WorldSpellCast cast, SpellInstance part) : IDisposable
    {
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> excluded = new();
        private readonly List<int> faces = new();
        private readonly RisingPrismDrawing picture = new(root, unchecked((int)cast.Id + part.Step.Index),
            part.Recipe.VisualScale > 1f);
        private readonly float bodyScale = Mathf.Clamp(SpatialActorPose.Height(cast.Caster), .55f, 1.15f);
        private Vector3 rebound;
        internal float FadeTime => part.Recipe.VisualScale > 1f ? GrandFade : Fade;

        private AbilityCapsule Form(in SpellFrame frame, Vector3 position, float scale)
        {
            position.z += Floor(position);
            Vector3 axis = frame.Velocity.sqrMagnitude > .0001f ? frame.Velocity :
                (Vector3)part.Step.Forward + Vector3.forward * .20f;
            return Prism(position, axis, bodyScale * WorldSpellEffects.GroundScale(frame.ContactSize) * scale,
                frame.ContactSize.x);
        }

        private float DrawScale(float age)
        {
            if (part.Recipe.VisualScale <= 1f) return 1f;
            float growth = part.Recipe.GrowthSeconds > 0f ? part.Recipe.GrowthSeconds : part.Duration;
            return Mathf.Min(GrandLimit, new SpellAppearance(part.Recipe.VisualScale, growth).At(age, growth));
        }

        internal void Draw(in SpellFrame frame, bool gathering)
        {
            Vector3 anchor = frame.Position;
            if (gathering && !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand)
                anchor = Hand(cast.Caster, part.Step.Forward, part.Step.Aim, bodyScale, frame.Progress);
            AbilityCapsule form = Form(frame, anchor, gathering ? .26f + .74f * frame.Progress : DrawScale(frame.Age));
            picture.Flight(form, Floor(anchor), frame.Forward, frame.Forward.y > .2f && (gathering || frame.Age < .08f),
                part.Step.Origin, gathering ? part.Step.Aim : anchor, gathering ? Mathf.Clamp01(frame.Progress * 1.7f) : 1f);
        }

        internal void Sweep(in SpellFrame first, in SpellFrame next, List<SpellContact> contacts)
        {
            AbilityCapsule from = Form(first, first.Position, 1f), to = Form(next, next.Position, 1f);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies(next.Position, 3f, enemies, excluded, bodies);
            var touch = new RisingPrismCast.Touch(float.PositiveInfinity, default, default, null);
            FindObstruction(from, to, kingdom, cast.Caster.id, ConstructedAbilityService.BodyTerrain, faces, ref touch);
            FindAirBody(from, to, 0f, 1f, bodies, previous, Floor, cast.Allows, ref touch);
            if (touch.Phase != null)
            {
                Vector3 point = touch.Point;
                point.z -= Floor(point);
                rebound = touch.Target == 0 ? Vector3.Reflect(next.Velocity.normalized, touch.Normal) : next.Velocity.normalized;
                contacts.Add(new SpellContact(touch.Fraction, new SpellEvent(
                    touch.Target == 0 ? SpellEventKind.Obstacle : SpellEventKind.Actor, point, touch.Target,
                    direction: next.Forward)));
            }
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
        }

        internal void End(in SpellFrame frame, Vector3 point, float age, bool shattered)
        {
            AbilityCapsule form = Form(frame, frame.Position, DrawScale(frame.Age));
            float floor = Floor(point);
            point.z += floor;
            Vector3 scatter = rebound.sqrMagnitude > .0001f ? rebound : frame.Velocity.normalized;
            picture.End(form, point, floor, Floor(frame.Position), frame.Forward, scatter, part.Step.Origin,
                age / FadeTime, shattered);
        }

        public void Dispose() => picture.Dispose();
    }
}
