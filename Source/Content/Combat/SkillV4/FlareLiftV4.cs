using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlareLiftCast;
using FlareTouch = Cultiway.Content.Combat.BasicSpells.FlareLiftCast.Touch;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FlareLiftV4
{
    private const float Plant = .01f;
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;
    private static readonly ConditionalWeakTable<SpellInstance, FlareSweep> paths = new();

    internal static SpellRecipe Recipe { get; } = new(new FlareShape())
    {
        Windup = Windup,
        Duration = Plant,
        AfterTravel = Rise,
        Contact = new ContactRule(Stops | SpellEventKind.Ground, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private static AbilityHeightField Terrain => ConstructedAbilityService.BodyTerrain;
    private static Vector2 Across(Vector2 forward) => new(-forward.y, forward.x);

    private sealed class FlareSweep
    {
        internal readonly HashSet<long> Excluded = new();
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Previous = new();
        internal readonly List<int> Faces = new();
        internal Func<WorldTile, bool> Allows;
    }

    private sealed class FlareShape : SpellShape, IWorldSpellPlacement, IWorldSpellContacts, IWorldSpellLaunch
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            CanRaiseAt(cast.Caster, step.Aim, cast.Order) && cast.Allows(step.Aim);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index, part.Step.Forward).PhysicalShape = part.Frame.Size.z;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.48f * frame.Size.x, .42f * frame.Size.y, .38f * frame.Size.z),
                frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.Age <= part.Frame.Age) return SpellEventKind.None;
            var sweep = paths.GetValue(part, static _ => new());
            sweep.Allows ??= tile => tile != null && cast.Allows(tile.posV3);
            Vector3 root = next.Position;
            Vector2 forward = part.Step.Forward;
            float scale = next.Size.z;
            AbilityHeightField terrain = Terrain;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            bool settling = next.LandedAge >= 0f;
            if (part.Frame.LandedAge < 0f)
            {
                var first = new AbilityCapsule(0, part.Frame.Position, part.Frame.Position, .045f, null);
                var last = new AbilityCapsule(0, root, root, .045f, null);
                var blocked = new FlareTouch(float.PositiveInfinity, default, EndKind.Flying, 0);
                FindBlock(World.world, terrain, kingdom, cast.Caster.id, sweep.Faces, sweep.Allows, first, last, ref blocked);
                if (blocked.Fraction <= 1f)
                {
                    contacts.Add(new SpellContact(blocked.Fraction,
                        new SpellEvent(SpellEventKind.Obstacle, blocked.Point, blocked.Id, direction: forward)));
                    return SpellEventKind.None;
                }
                if (settling && ValidRoot(cast, root, terrain))
                    contacts.Add(new SpellContact(Mathf.InverseLerp(part.Frame.Age, next.Age, part.Duration),
                        new SpellEvent(SpellEventKind.Ground,
                            new Vector3(root.x, root.y, Floor(terrain, root)), direction: forward)));
            }
            if (!settling || !ValidRoot(cast, root, terrain)) return SpellEventKind.None;
            Art(cast.Visuals, part.Step.Index, forward).PhysicalShape = scale;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies(root, Mathf.Max(1.5f, .93f / scale + .57f), enemies, sweep.Excluded, sweep.Bodies);
            float startAge = Mathf.Max(part.Duration, part.Frame.Age);
            AbilityCapsule before = Tip(terrain, root, forward, scale, (startAge - part.Duration) / Rise);
            for (float start = startAge; start < next.Age;)
            {
                float end = Mathf.Min(next.Age, start + SweepStep);
                AbilityCapsule after = Tip(terrain, root, forward, scale, (end - part.Duration) / Rise);
                var hit = new FlareTouch(float.PositiveInfinity, default, EndKind.Flying, 0);
                FindBlock(World.world, terrain, kingdom, cast.Caster.id, sweep.Faces, sweep.Allows, before, after, ref hit);
                if (WorldSpellCast.FindBarrier(cast.Caster, cast.Caster.id, kingdom, before.A, after.A, after.Radius,
                    out var ward) && ward.Fraction < hit.Fraction)
                    hit = new FlareTouch(ward.Fraction, ward.Point, EndKind.Block, 0);
                float from = Mathf.InverseLerp(part.Frame.Age, next.Age, start);
                float to = Mathf.InverseLerp(part.Frame.Age, next.Age, end);
                FindEnemy(World.world, terrain, sweep.Bodies, sweep.Previous, sweep.Allows, null,
                    before, after, from, to, ref hit);
                if (hit.Kind != EndKind.Flying)
                {
                    SpellEventKind kind = hit.Kind == EndKind.Hit ? SpellEventKind.Actor : SpellEventKind.Obstacle;
                    contacts.Add(new SpellContact(Mathf.Lerp(from, to, hit.Fraction),
                        new SpellEvent(kind, hit.Point, hit.Id, hit.Foot.z, forward)));
                    break;
                }
                before = after;
                start = end;
            }
            sweep.Previous.Clear();
            foreach (var target in sweep.Bodies) sweep.Previous[target.Id] = target.Boundary;
            return SpellEventKind.None;
        }

        private static bool ValidRoot(WorldSpellCast cast, Vector3 root, AbilityHeightField terrain) =>
            root.z - Floor(terrain, root) <= .03f && cast.Allows(root) && DryGround(World.world, root, cast.Order);

        private static AbilityCapsule Tip(AbilityHeightField terrain, Vector2 root, Vector2 forward, float scale, float progress)
        {
            Vector3 point = FlareLiftCast.Path(root, forward, Across(forward), progress, scale);
            point.z += Floor(terrain, point);
            return new AbilityCapsule(0, point, point, Mathf.Lerp(.045f, TipRadius, progress), null);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed, frame.Forward).Prepare(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            FlareArt picture = Art(world, frame.Seed, frame.Forward);
            if (frame.LandedAge < 0f) picture.Prepare(frame, 1f);
            else if (ValidRoot(world.Cast, frame.Position, Terrain))
                picture.Draw(frame, EndKind.Flying, default, 0f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            FlareArt picture = Art(world, frame.Seed, frame.Forward);
            EndKind reason = result.Kind == SpellEventKind.Actor ? EndKind.Hit :
                result.Kind == SpellEventKind.Expired ? EndKind.Miss : EndKind.Block;
            Vector3 point = result.Point;
            point.z -= Floor(Terrain, point);
            SpellFrame stopped = frame;
            float duration = FlareArt.Size(frame.Size) > 1f ? FlareLiftGrandDrawing.RetreatTime : Fade;
            world.KeepArt(frame.Seed, duration, age => picture.Draw(stopped, reason, point, age));
        }

        private static FlareArt Art(WorldSpellBrush world, int part, Vector2 forward)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new FlareArt(root, forward, seed));
        }
    }

    private sealed class FlareArt(Transform root, Vector2 forward, int seed) : IDisposable
    {
        internal float PhysicalShape = 1f;
        private FlareLiftDrawing drawing;
        private FlareLiftGrandDrawing grand;
        private float shape, size;

        internal static float Size(Vector3 dimensions) => Mathf.Max(WorldSpellEffects.GroundScale(dimensions), dimensions.z);

        internal void Prepare(in SpellFrame frame, float progress)
        {
            Fit(frame);
            float lift = Mathf.Max(0f, frame.Position.z - Floor(Terrain, frame.Position));
            drawing.Place(frame.Position, lift);
            drawing.Gather(progress);
            grand?.Place(frame.Position, lift);
            grand?.Gather(progress);
        }

        internal void Draw(in SpellFrame frame, EndKind ending, Vector3 impact, float after)
        {
            Fit(frame);
            drawing.Place(frame.Position);
            grand?.Place(frame.Position);
            float age = Mathf.Max(0f, frame.LandedAge);
            float reach = Mathf.Clamp01(age / Rise);
            drawing.Draw(reach, age + after, ending, impact, after);
            grand?.Draw(reach, age + after, after);
        }

        private void Fit(in SpellFrame frame)
        {
            float visual = Size(frame.Size);
            if (drawing != null && Mathf.Abs(size - visual) <= .025f && Mathf.Abs(shape - PhysicalShape) <= .025f) return;
            Dispose();
            shape = PhysicalShape;
            size = visual;
            drawing = new FlareLiftDrawing(root, frame.Position, forward, Across(forward), shape, seed);
            grand = size > 1f ? new FlareLiftGrandDrawing(root, frame.Position, forward, Across(forward), shape,
                new SpellAppearance(size, 0f)) : null;
        }

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
