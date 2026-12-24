using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.HangingBladeCast;
using static Cultiway.Content.Combat.BasicSpells.HangingBladeContact;

namespace Cultiway.Content.Combat.SkillV4;

internal static class HangingBladeV4
{
    private const SpellEventKind Stops = SpellEventKind.Ground | SpellEventKind.Obstacle;

    internal static SpellRecipe Recipe { get; } = new(new BladeShape())
    {
        Origin = AboveSlot,
        Gesture = SpellGesture.Falling,
        Trajectory = Fall,
        Windup = FallAt,
        Duration = FallFor,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents =
        [
            new(SpellEventKind.Ground, WorldSpellEffects.RadialImpact, emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private static Vector3 AboveSlot(in CastAim aim, Vector3 slot)
    {
        float wall = aim.World is WorldSpellCast { Local: { } scene }
            ? scene.Wall(Vector2Int.FloorToInt(slot)) ? 1.35f : 0f
            : Surface(World.world, slot, out _).z - GroundAt(slot);
        return new Vector3(slot.x, slot.y, Mathf.Max(DropHeight, wall + .65f));
    }

    private static Vector3 Fall(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / FallFor);
        return Vector3.Lerp(step.Origin, step.Aim, progress * progress);
    }

    private sealed class BladeShape : SpellShape, ISpellShadowArt, IWorldSpellContactFollow, IWorldSpellPlacement, ISceneContacts,
        IRadialLanding, ISpellSweepWarning
    {
        public float Radius => ImpactRadius;

        public bool TryRead(WorldSpellCast cast, SpellInstance part, Vector2 foot, out Vector3 from,
            out Vector3 to, out float lead, out float width)
        {
            from = to = part.Step.Aim;
            lead = part.Step.Start + part.PausedSeconds + part.Duration - cast.Visuals.Clock;
            width = part.Frame.ImpactRadius(Radius);
            return ((Vector2)to - foot).sqrMagnitude <= width * width && GroundCoverageV4.Clear(cast, to, foot);
        }

        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            Allows(World.world, step.Aim, cast.Order.WorldScope, volume.Half.x, volume.Half.y);

        public override SpellVolume Measure(in SpellFrame frame)
        {
            Vector3 half = Vector3.Scale(frame.Size, new Vector3(HalfSpan, HalfWidth, BladeHeight * .5f));
            return new SpellVolume(frame.Position + Vector3.forward * half.z, half, Vector2.up, false);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Vector3 from = part.Frame.Position, to = next.Position;
            float groundFrom = cast.Local == null ? GroundAt(from) : 0f;
            float groundTo = cast.Local == null ? GroundAt(to) : 0f;
            Vector3 surface = Surface(World.world, to, out bool wall, HalfSpan * next.Size.x, HalfWidth * next.Size.y, cast.Local);
            float fromZ = groundFrom + from.z, toZ = groundTo + to.z;
            bool reaches = toZ <= surface.z && toZ <= fromZ;
            float limit = reaches ? Mathf.InverseLerp(fromZ, toZ, surface.z) : 1f;
            Vector3 end = Vector3.Lerp(from, to, limit);
            AbilityCapsule startBlade = Blade(from, fromZ, part.Frame.Size);
            AbilityCapsule endBlade = Blade(end, Mathf.Lerp(fromZ, toZ, limit), next.Size);
            float fraction = 1f;
            Vector3 hit = default;
            Action<float> confirm = null;
            bool blocked = cast.Local == null && ActionSimulation.ReadHangingBladeBarrier(startBlade, endBlade,
                cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id, out fraction, out hit, out confirm);
            if (cast.FindScreen(from, end, HalfWidth * next.Size.y, out var screen) && (!blocked || screen.Fraction < fraction))
            {
                blocked = true;
                fraction = screen.Fraction;
                hit = screen.Point;
                confirm = screen.Confirm;
            }
            if (blocked)
            {
                var impact = cast.PrepareHit(part, BaseDamage, ElementComposition.Static.Iron);
                contacts.Add(new SpellContact(limit * fraction,
                    new SpellEvent(SpellEventKind.Obstacle, hit, direction: Vector2.right), () => confirm(impact.Damage)));
                return SpellEventKind.None;
            }
            if (!reaches) return SpellEventKind.None;
            if (cast.Local == null) surface.z -= GroundAt(surface);
            bool ground = !wall && cast.Allows(surface) && (cast.Local == null ? IsOpenGround(World.world, surface) : cast.DryFoot(surface, true));
            contacts.Add(new SpellContact(limit, new SpellEvent(ground ? SpellEventKind.Ground : SpellEventKind.Obstacle,
                surface, direction: next.Forward,
                ground: ground ? WorldSpellEffects.LandingFootprint(part, surface, next.Forward) : null)));
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Draw(frame, frame.Progress * FallAt, -1f, default, false);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Draw(frame, FallAt + frame.Progress * FallFor, -1f, default, false);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & Stops) == 0) return;
            BladeArt art = Art(world, frame);
            SpellFrame stopped = frame;
            Vector3 contact = result.Point;
            bool blocked = result.Kind == SpellEventKind.Obstacle;
            float stopAt = FallAt + frame.Progress * FallFor;
            float duration = HangingBladeDrawing.RecoverFor;
            world.KeepArt(frame.Seed, duration, age => art.Draw(stopped, stopAt + age, age, contact, blocked));
        }

        private static BladeArt Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int part = frame.Seed;
            int detail = frame.Size.z >= 2f ? 3 : 1;
            int seed = unchecked(world.Seed - part);
            return world.UseArt(part, root => new BladeArt(root, seed, detail, world.Cast));
        }
    }

    private sealed class BladeArt(Transform root, int seed, int detail, WorldSpellCast cast) : IDisposable
    {
        private readonly HangingBladeDrawing blade = new(root, seed, detail);
        private SpellGroundFootprint? warning;

        internal void Draw(in SpellFrame frame, float time, float age, Vector3 contact, bool blocked)
        {
            float radius = frame.ImpactRadius(ImpactRadius);
            if (age < 0f && (warning is not { } area || (area.Source - (Vector2)frame.Aim).sqrMagnitude > .0001f ||
                !Mathf.Approximately(radius, area.Volume.Half.x)))
                warning = WorldSpellEffects.RadialArea(cast, frame.Aim, radius, frame.Forward);
            blade.Draw(frame.Position, frame.Size, radius, warning,
                frame.Forward.x < 0f ? -1f : 1f, time, -frame.Velocity.z, age,
                contact, blocked);
        }

        public void Dispose() => blade.Dispose();
    }
}
