using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.PrismBurstCast;
using PrismRay = Cultiway.Content.Combat.BasicSpells.PrismBurstCast.Ray;

namespace Cultiway.Content.Combat.SkillV4;

internal static class PrismBurstV4
{
    private const SpellEventKind Stops = SpellEventKind.Interrupted | SpellEventKind.Expired;
    internal static SpellRecipe Recipe { get; } = new(new PrismShape())
    {
        Windup = BurstAt,
        Duration = .01f,
        AfterTravel = .015f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, new ElementComposition(pos: 1f))],
    };

    private sealed class PrismShape : SpellShape, IWorldSpellPlacement, IWorldSpellContacts, IWorldSpellPose
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume)
        {
            ActiveAbilityTarget order = Remap(world);
            return CanFormAt(World.world, step.Aim, order);
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            PrismBurstCast.PaintCaster(caster, renderer, forward, elapsed, elapsed < BurstAt ? -1f : elapsed - BurstAt);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            PrismArt art = Art(cast.Visuals, part.Step.Index);
            if (next.Position.z > .035f || !CanFormAt(World.world, next.Position, art.Order))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            else art.Burst(next.Position, part.Step.Forward, next.Size, contacts);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.29f, .29f, .14f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Prepare(frame, frame.Progress * BurstAt);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Prepare(frame, BurstAt);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Expired || brush is not WorldSpellBrush world) return;
            PrismArt art = Art(world, frame.Seed);
            art.Place(result.Point, frame);
            float duration = frame.Size.z > frame.ContactSize.z ? PrismBurstGrandDrawing.FadeFor : FadeFor;
            world.KeepArt(frame.Seed, duration, art.ShowBurst);
        }

        private static PrismArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new PrismArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private static ActiveAbilityTarget Remap(WorldSpellCast cast)
    {
        var original = cast.Order.WorldScope;
        var scope = original == null ? null :
            new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile));
        return new ActiveAbilityTarget(null, cast.Order.Position, worldScope: scope);
    }

    private sealed class PrismArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal readonly ActiveAbilityTarget Order = Remap(cast);
        private readonly PrismRay[] rays = new PrismRay[4];
        private readonly List<Glint> glints = new();
        private PrismBurstDrawing drawing;
        private PrismBurstGrandDrawing grand;
        private bool flying;

        private static float RayLength(Vector3 size) => Length * size.y / size.x;
        private static float Width(Vector3 size) => HalfWidth * size.x;
        private bool Open(Vector2 point) => flying || IsOpen(TileAt(World.world, point), Order);

        private void Read(Vector2 point, Vector2 axis, Vector3 size)
        {
            float length = RayLength(size), width = Width(size);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            for (int index = 0; index < rays.Length; index++)
            {
                rays[index] = flying ? new PrismRay(axis, length, width, default, null) :
                    Trace(World.world, Order, kingdom, cast.Caster.id, point, axis, length, width);
                axis = rays[index].Side;
            }
        }

        internal void Burst(Vector2 centre, Vector2 axis, Vector3 size, List<SpellContact> contacts)
        {
            flying = false;
            Read(centre, axis, size);
            for (int index = 0; index < rays.Length; index++)
            {
                PrismRay ray = rays[index];
                if (ray.Block == null) continue;
                glints.Add(new Glint(index, (Vector2)ray.Stop - centre));
                contacts.Add(new SpellContact(1f,
                    new SpellEvent(SpellEventKind.Obstacle, ray.Stop, direction: ray.Direction)));
            }
            float radius = new Vector2(RayLength(size), Width(size)).magnitude;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies))
            {
                Vector2 foot = actor.current_position;
                if (actor.position_height > RayHeight || !Open(foot)) continue;
                int index = FindRay(rays, foot - centre);
                if (index < 0) continue;
                glints.Add(new Glint(index, foot - centre));
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, SpatialActorPose.Foot(actor),
                    actor.id, direction: rays[index].Direction)));
            }
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, centre, direction: axis)));
        }

        internal void Prepare(in SpellFrame frame, float age)
        {
            flying = frame.Position.z > .035f;
            Read(frame.Position, frame.Forward, frame.ContactSize);
            Place(frame.Position, frame);
            drawing.Draw(age, -1f, rays, glints);
            grand?.Draw(age, -1f, rays, glints);
        }

        internal void Place(Vector3 position, in SpellFrame frame)
        {
            Vector2 anchor = (Vector2)position + Vector2.up * position.z;
            drawing ??= new PrismBurstDrawing(root, anchor, seed, Open, RayLength(frame.ContactSize));
            drawing.Place(anchor);
            float scale = frame.Size.z / frame.ContactSize.z;
            if (scale > 1f) grand ??= new PrismBurstGrandDrawing(root, anchor, new SpellAppearance(scale, 0f));
            grand?.Place(anchor);
        }

        internal void ShowBurst(float age)
        {
            drawing.Draw(BurstAt + age, age, rays, glints);
            grand?.Draw(BurstAt + age, age, rays, glints);
        }

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
