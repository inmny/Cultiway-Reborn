using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.IceMalletCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class IceMalletV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new MalletShape())
    {
        Origin = AtShoulder,
        Trajectory = PushHead,
        Windup = ReleaseAt,
        Duration = TravelTime,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Ice)],
    };

    private static Vector3 AtShoulder(in CastAim aim, Vector3 slot) => (Vector2)aim.Source + aim.Forward * StartDepth;

    private static Vector3 PushHead(in CastStep step, float age) =>
        step.Origin + (Vector3)(step.Forward * ((EndDepth - StartDepth) * age / TravelTime));

    private static AbilityCapsule Head(in SpellFrame frame, float form, float width)
    {
        float gather = 1f - form;
        Vector3 centre = frame.Position - (Vector3)((frame.Forward * (StartDepth - .40f) + frame.Side * .40f) * gather) +
            Vector3.forward * (.47f + .30f * gather);
        return ShapeAt(centre, frame.Forward, form, width);
    }

    private sealed class MalletShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor caster = cast.Caster;
            Vector2 foot = caster.current_position;
            BodyControlLease stance = null;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtShoulder && part.Recipe.Count == 1)
            {
                stance = BodyControlState.TryAcquire(caster.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                caster.stopMovement();
            }
            MalletArt art = Art(cast.Visuals, part.Step.Index);
            art.Part = part;
            return new MalletControl(cast, part, art, stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtShoulder) return;
            Vector2 foot = cast.Caster.current_position;
            Vector2 forward = ((Vector2)part.Step.Aim - foot).normalized;
            part.MoveOrigin(foot + forward * StartDepth, forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position + Vector3.forward * .47f, Vector3.Scale(new Vector3(.50f, .47f, .33f), frame.Size),
                frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float form = Mathf.SmoothStep(0f, 1f, frame.Progress);
            Art(world, frame.Seed).Draw(frame, Head(frame, form, frame.ContactSize.x), frame.Progress * ReleaseAt);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame, Head(frame, 1f, frame.ContactSize.x), ReleaseAt + frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0 ||
                result.Kind == SpellEventKind.Interrupted) return;
            MalletArt art = Art(world, frame.Seed);
            AbilityCapsule shape = art.EndShape.Prism == null ? Head(frame, 1f, frame.ContactSize.x) : art.EndShape;
            SpellFrame stopped = frame;
            Vector3 hit = result.Point;
            bool broken = result.Kind == SpellEventKind.Actor || art.HardStop;
            float clock = ReleaseAt + frame.Age;
            float fade = frame.Size.z > frame.ContactSize.z ? .68f : FinishAfter;
            world.KeepArt(frame.Seed, fade, age => art.Draw(stopped, shape, clock + age, age, clock, hit, broken));
        }

        private static MalletArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new MalletArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class MalletControl(WorldSpellCast cast, SpellInstance part, MalletArt art, BodyControlLease stance,
        Vector2 start) : IWorldSpellControl
    {
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> before = new();
        private bool BodyReady => stance == null || stance.IsHeld && IsGrounded(cast.Caster) &&
            ((Vector2)cast.Caster.current_position - start).sqrMagnitude <= .0225f;

        public bool CanRelease() => BodyReady && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed) =>
            actor == cast.Caster && stance?.IsHeld == true &&
            IceMalletDrawing.PaintCaster(renderer, part.Step.Forward, elapsed - (part.Step.Start - ReleaseAt), 0f);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            SpellFrame previous = part.Frame;
            if (!BodyReady)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, previous.Position)));
                return;
            }
            MapBox map = World.world;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            AbilityCapsule first = Head(previous, 1f, previous.Size.x), last = Head(next, 1f, next.Size.x);
            if (previous.Age == 0f)
            {
                AbilityCapsule starting = Head(previous, 0f, previous.Size.x);
                Obstruction forming = FirstObstruction(map, art.Scope, kingdom, cast.Caster.id, starting, first,
                    AbilityContactIndex.Swept(starting, first));
                if (forming.Fraction <= 1f)
                {
                    Stop(starting.At(first, forming.Fraction), forming, 0f, previous.Forward, contacts);
                    return;
                }
            }

            Bounds bounds = AbilityContactIndex.Swept(first, last);
            Obstruction wall = FirstObstruction(map, art.Scope, kingdom, cast.Caster.id, first, last, bounds);
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies(bounds.center, bounds.extents.magnitude + 2f, enemies,
                noExclusions, bodies);
            long actor = FirstGroundedBody(map, art.Scope, art.BodyOrigin, next.Forward, first, last, bounds,
                bodies, before, 0f, 1f, wall.Fraction, out float at, out Vector3 point);
            if (actor != 0)
            {
                art.EndShape = first.At(last, at);
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, actor,
                    direction: next.Forward)));
            }
            else if (wall.Fraction <= 1f) Stop(first.At(last, wall.Fraction), wall, wall.Fraction, next.Forward, contacts);
            before.Clear();
            foreach (var body in bodies) before[body.Id] = body.Boundary;
        }

        private void Stop(in AbilityCapsule shape, in Obstruction obstruction, float at, Vector2 forward,
            List<SpellContact> contacts)
        {
            art.EndShape = shape;
            art.HardStop = obstruction.Hard;
            contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, obstruction.Point,
                obstruction.Tile, direction: forward)));
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class MalletArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal SpellInstance Part;
        internal AbilityCapsule EndShape;
        internal bool HardStop;
        internal Vector2 BodyOrigin => (Vector2)Part.Step.Origin - Part.Step.Forward * StartDepth;
        internal readonly ConstructionWorldScope Scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private IceMalletDrawing drawing;
        private float visual;

        internal void Draw(in SpellFrame frame, in AbilityCapsule shape, float clock, float age = -1f, float stop = -1f,
            Vector3 point = default, bool broken = false)
        {
            float scale = frame.Size.z / frame.ContactSize.z;
            if (drawing == null || Mathf.Abs(visual - scale) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new IceMalletDrawing(root, seed, new SpellAppearance(scale, 0f));
            }
            Vector2 origin = Part.Recipe.Trajectory == (TrajectoryRule)PushHead ? BodyOrigin : frame.Position;
            drawing.Draw(origin, frame.Forward, frame.ContactSize.x, shape, clock, age, stop, point, broken,
                Part.Duration, visual > 1f ? .68f : FinishAfter, Mathf.Max(0f, frame.Position.z - 1.45f));
        }

        public void Dispose() => drawing?.Dispose();
    }
}
