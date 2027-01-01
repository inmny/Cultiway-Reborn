using System;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Patch;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BarkScaleCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class BarkScaleV4
{
    private static readonly ConditionalWeakTable<SpellInstance, BarkArt> aims = new();

    internal static SpellRecipe Recipe { get; } = new(new ScaleShape())
    {
        Duration = .01f,
        AfterTravel = Lifetime,
        Contact = new ContactRule(SpellEventKind.None, SpellEventKind.Intercepted, barrier: 1f),
    };

    private static bool CanPlant(WorldSpellCast world, Vector2 point) => world.Allows(point) &&
        (world.Local == null
            ? BarkScaleCast.CanPlace(world.Caster, new ActiveAbilityTarget(null, point, worldScope: world.Order.WorldScope))
            : BarkScaleCast.InRange(point - (Vector2)world.Foot) && world.DryFoot(point, false));

    private sealed class ScaleShape : SpellShape, ISpellShadowArt, IScenePlacement, IWorldSpellLaunch, IWorldSpellProjectileBarrier
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) => CanPlant(cast, step.Aim);

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            BarkArt art = Art(world.Visuals, part.Step.Index, part.Step.Forward);
            aims.GetValue(part, _ => art);
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            Vector3 half = Vector3.Scale(new Vector3(1.10f, .37f, .79f), frame.Size);
            return new SpellVolume(frame.Position + Vector3.forward * half.z, half, frame.Forward, false);
        }

        public bool Crosses(Projectile projectile, SpellInstance part, Vector3 from, Vector3 to, out float fraction)
        {
            fraction = 0f;
            SpellFrame frame = part.Frame;
            if (projectile?.asset?.id != "arrow" || frame.LandedAge < Rise || frame.LandedAge >= Lifetime ||
                frame.Position.z > .03f || !aims.TryGetValue(part, out BarkArt art) ||
                !OnDryPlot(art.Cast, frame.Position)) return false;
            var shape = new BarkScaleShape(frame.Position, part.Step.Forward);
            return shape.Crosses(from, to, BarkArt.Size(frame.Size), out fraction);
        }

        public void OnProjectileHit(Projectile projectile, SpellInstance part, Vector3 travel)
        {
            if (aims.TryGetValue(part, out BarkArt art)) art.Incoming = travel.normalized;
            PatchBarkScaleProjectile.MarkStopped(projectile);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                frame.LandedAge >= 0f && (frame.Position.z > .03f || !OnDryPlot(world.Cast, frame.Position))) return;
            Art(world, frame.Seed, frame.Forward).Draw(frame, null, -1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Intercepted or SpellEventKind.Expired) ||
                frame.LandedAge < 0f || frame.Position.z > .03f) return;
            BarkArt art = Art(world, frame.Seed, frame.Forward);
            if (!OnDryPlot(world.Cast, frame.Position)) return;
            Vector3? hit = result.Kind == SpellEventKind.Intercepted ? result.Point : null;
            SpellFrame stopped = frame;
            float life = hit.HasValue ? Break : Fold;
            art.Fit(stopped);
            if (hit is { } actual) art.Crack(actual, BarkArt.Size(stopped.Size));
            world.KeepArt(frame.Seed, life, age => art.Draw(stopped, hit, age / life));
        }

        private static BarkArt Art(WorldSpellBrush world, int part, Vector2 forward)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new BarkArt(root, world.Cast, forward, seed));
        }

        private static bool OnDryPlot(WorldSpellCast world, Vector2 point) =>
            world.Allows(point) && IsDryPlot(point, world.Order.WorldScope);
    }

    private sealed class BarkArt(Transform root, WorldSpellCast cast, Vector2 forward, int seed) : IDisposable
    {
        internal WorldSpellCast Cast { get; } = cast;
        internal Vector3 Incoming;
        private BarkScaleDrawing drawing;
        private float lastSize;

        internal static float Size(Vector3 dimensions) => Mathf.Max(WorldSpellEffects.GroundScale(dimensions), dimensions.z);

        internal void Fit(in SpellFrame frame)
        {
            float size = Size(frame.Size);
            var shape = new BarkScaleShape(frame.Position, forward);
            if (drawing == null || Mathf.Abs(lastSize - size) > .025f)
            {
                drawing?.Dispose();
                lastSize = size;
                drawing = new BarkScaleDrawing(root, shape, seed, size);
            }
            drawing.Place(shape, frame.LandedAge < 0f ? frame.Position.z : 0f);
        }

        internal void Crack(Vector3 point, float scale) => drawing.Crack(point, scale);

        internal void Draw(in SpellFrame frame, Vector3? hit, float after)
        {
            Fit(frame);
            float age = Mathf.Max(0f, frame.LandedAge);
            float open = frame.LandedAge < 0f ? .15f : Mathf.SmoothStep(0f, 1f, age / Rise);
            drawing.Draw(open, after, hit, Incoming, Size(frame.Size), age);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
