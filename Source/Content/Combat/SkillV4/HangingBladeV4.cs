using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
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
        Trajectory = Fall,
        Windup = FallAt,
        Duration = FallFor,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents =
        [
            new(SpellEventKind.Ground, TouchEdge, emits: SpellEventKind.Actor),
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

    private static void TouchEdge(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        Vector2 center = frame.Position;
        float span = HalfSpan * frame.Size.x, width = HalfWidth * frame.Size.y;
        Rect area = Footprint(center, span, width);
        var ground = new SpellGroundFootprint(new SpellVolume(center, new Vector3(width, span, .04f), Vector2.right, false), center);
        if (cast.Local != null)
        {
            foreach (var target in cast.LocalTargets(center, Mathf.Sqrt(span * span + width * width)))
                if (area.Contains(target.Foot) && target.Foot.z <= FootHeight * frame.Size.z)
                    context.Emit(new SpellEvent(SpellEventKind.Actor, target.Foot, target.Id, direction: Vector2.right, ground: ground));
            return;
        }
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
        foreach (Actor actor in CombatTargeting.EnemiesAround(center, Mathf.Sqrt(span * span + width * width), enemies))
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            if (!area.Contains(foot) || foot.z > FootHeight * frame.Size.z || actor.isInAir() ||
                actor.isAffectedByLiquid() || actor.asset.is_boat || actor.isInsideSomething() ||
                !IsOpenGround(World.world, foot) || !cast.Allows(foot)) continue;
            context.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id, direction: Vector2.right, ground: ground));
        }
    }

    private sealed class BladeShape : SpellShape, IWorldSpellContactFollow, IWorldSpellPlacement, IWorldSpellContacts
    {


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
            float groundFrom = GroundAt(from), groundTo = GroundAt(to);
            Vector3 surface = Surface(World.world, to, out bool wall, HalfSpan * next.Size.x, HalfWidth * next.Size.y);
            float fromZ = groundFrom + from.z, toZ = groundTo + to.z;
            bool reaches = toZ <= surface.z && toZ <= fromZ;
            float limit = reaches ? Mathf.InverseLerp(fromZ, toZ, surface.z) : 1f;
            Vector3 end = Vector3.Lerp(from, to, limit);
            AbilityCapsule startBlade = Blade(from, fromZ, part.Frame.Size);
            AbilityCapsule endBlade = Blade(end, Mathf.Lerp(fromZ, toZ, limit), next.Size);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            bool blocked = ConstructedAbilityService.ReadHangingBladeBarrier(startBlade, endBlade, kingdom,
                cast.Caster.id, out float fraction, out Vector3 hit, out Action<float> confirm);
            if (WorldSpellCast.FindBarrier(cast.Caster, cast.Caster.id, kingdom, from, end,
                HalfWidth * next.Size.y, out var screen) && (!blocked || screen.Fraction < fraction))
            {
                blocked = true;
                fraction = screen.Fraction;
                hit = screen.Point;
                confirm = screen.Confirm;
            }
            if (blocked)
            {
                var impact = CombatDamageEffects.PrepareDamage(cast.Caster, BaseDamage * cast.EffectScale,
                    ElementComposition.Static.Iron, damageOrigin: cast.OriginFor(part));
                contacts.Add(new SpellContact(limit * fraction,
                    new SpellEvent(SpellEventKind.Obstacle, hit, direction: Vector2.right), () => confirm(impact.Damage)));
                return SpellEventKind.None;
            }
            if (!reaches) return SpellEventKind.None;
            surface.z -= GroundAt(surface);
            bool ground = !wall && cast.Allows(surface) && IsOpenGround(World.world, surface);
            contacts.Add(new SpellContact(limit, new SpellEvent(ground ? SpellEventKind.Ground : SpellEventKind.Obstacle,
                surface, direction: Vector2.right)));
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame, frame.Progress * FallAt, -1f, default, false);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame, FallAt + frame.Progress * FallFor, -1f, default, false);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & Stops) == 0) return;
            BladeArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            Vector3 contact = result.Point;
            bool blocked = result.Kind == SpellEventKind.Obstacle;
            if (!blocked && world.Cast.Local == null)
                GroundImpactDrawing.Play(result, new Vector2(HalfSpan * frame.ContactSize.x, HalfWidth * frame.ContactSize.y),
                    GroundImpactMarks.BladeCut | GroundImpactMarks.Dust | GroundImpactMarks.Sparks,
                    unchecked((int)world.Cast.Id - frame.Seed), world.Cast.Allows);
            float stopAt = FallAt + frame.Progress * FallFor;
            float duration = BladeArt.Scale(frame) > 1f ? HangingBladeGrandDrawing.RecoverFor : HangingBladeDrawing.RecoverFor;
            world.KeepArt(frame.Seed, duration, age => art.Draw(stopped, stopAt + age, age, contact, blocked));
        }

        private static BladeArt Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked(world.Seed - part);
            return world.UseArt(part, root => new BladeArt(root, seed));
        }
    }

    private sealed class BladeArt(Transform root, int seed) : IDisposable
    {
        private readonly HangingBladeDrawing blade = new(root, seed);
        private HangingBladeGrandDrawing grand;

        internal static float Scale(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Draw(in SpellFrame frame, float time, float age, Vector3 contact, bool blocked)
        {
            blade.Draw(frame.Position, frame.Size, frame.Forward.x < 0f ? -1f : 1f, time, -frame.Velocity.z, age,
                contact, blocked);
            float size = Scale(frame);
            if (size > 1f)
                (grand ??= new HangingBladeGrandDrawing(root, Vector2.zero, 0, default, seed))
                    .Draw(time, frame.Position.z, age, contact, blocked, frame.Position, size);
            else
            {
                grand?.Dispose();
                grand = null;
            }
        }

        public void Dispose()
        {
            blade.Dispose();
            grand?.Dispose();
        }
    }
}
