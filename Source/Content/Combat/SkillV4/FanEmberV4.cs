using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FanEmberCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FanEmberV4
{
    internal static SpellRecipe Recipe { get; } = new(new FanShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = Windup,
        Duration = Unfold,
        ContactEvents =
        [
            new(SpellEventKind.Expired, SpellOperations.Bind(TouchFan, SpellOperations.Touch), SpellRepeat.OncePerPart,
                emits: SpellEventKind.Actor | SpellEventKind.Ground),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private static bool Dry(WorldSpellCast cast, Vector2 point) => cast.Allows(point) &&
        FanEmberFootprint.Open(WallSparkContact.TileAt(World.world, point), cast.Order.WorldScope);

    private static void TouchFan(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        if (frame.Position.z > .03f || !Dry(cast, frame.Position)) return;

        float reach = FanEmberCast.Range * WorldSpellEffects.GroundScale(frame.Size);
        var fan = new FanEmberFootprint(frame.Position, frame.Forward, reach, false);
        fan.ReadGround(World.world, cast.Order.WorldScope);
        Vector2 edge = fan.Forward * fan.Edge(0f);
        bool Covers(Vector2 point)
        {
            Vector2 offset = point - fan.Origin;
            float length = offset.magnitude, lane = fan.Lane(offset);
            return length >= FanEmberFootprint.Inner && Mathf.Abs(lane) <= 1f && length <= fan.Edge(lane) &&
                Dry(cast, point) && fan.FirstStop(offset) > 1f;
        }
        var sector = SpellGroundFootprint.Sector(fan.Origin, reach, fan.Forward, 2f * FanEmberFootprint.HalfAngle * Mathf.Rad2Deg);
        var ground = GroundCoverageV4.Resolve(cast, sector, context.Part.Step.FollowPermission,
            GroundCoverageV4.Surface.Ground, Covers);
        if (ground.Cells.Count == 0) return;
        var tip = fan.Origin + edge;
        if (Covers(tip)) context.Emit(new SpellEvent(SpellEventKind.Ground, tip, direction: fan.Forward, ground: ground));
        else WorldInfluence.Contact(context, ground);

        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
            context.Part.Step.TargetId);
        foreach (Actor actor in CombatTargeting.EnemiesAround(fan.Origin, reach, enemies))
        {
            Vector2 foot = actor.current_position;
            Vector2 offset = foot - fan.Origin;
            if (!WallSparkContact.IsGrounded(World.world, actor) || !Covers(foot) ||
                !WorldSpellEffects.IncludesGround(ground, foot)) continue;
            context.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id, direction: offset.normalized, ground: ground));
        }
    }

    private sealed class FanShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            Dry(cast, step.Origin) && (step.Origin.z > .03f || step.Origin != cast.Foot ||
                WallSparkContact.IsGrounded(World.world, cast.Caster));

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Foot, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, FanEmberCast.Range);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress, 0f);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, 1f, frame.Progress);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Damage)
                world.FindArt<FanArt>(frame.Seed)?.MarkHit(result.Point);
            if (result.Kind != SpellEventKind.Expired) return;
            FanArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            float duration = frame.Size.z > 1f ? .95f : Cool;
            world.KeepArt(frame.Seed, duration, age => art.Draw(stopped, 1f, 1f, age / duration));
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float load, float travel)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, load, travel, 0f);
        }

        private static FanArt Art(WorldSpellBrush world, int part) =>
            world.UseArt(part, root => new FanArt(root, world.Cast, unchecked((int)world.Cast.Id - part)));
    }

    private sealed class FanArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        private FanEmberFootprint footprint;
        private FanEmberDrawing small;
        private FanEmberGrandDrawing large;
        private bool grand;

        internal void MarkHit(Vector2 point) => large?.MarkImpact(point);

        internal void Draw(in SpellFrame frame, float load, float travel, float cooling)
        {
            float reach = FanEmberCast.Range * WorldSpellEffects.GroundScale(frame.ContactSize);
            bool nextGrand = frame.Size.z > 1f;
            if (footprint == null || Mathf.Abs(footprint.Reach - reach) > .025f || grand != nextGrand)
            {
                Dispose();
                grand = nextGrand;
                footprint = new FanEmberFootprint(frame.Position, frame.Forward, reach, false);
                if (grand) large = new FanEmberGrandDrawing(root, footprint, seed);
                else small = new FanEmberDrawing(root, footprint, seed);
            }
            footprint.Place(frame.Position, frame.Forward);
            footprint.ReadGround(World.world, cast.Order.WorldScope);
            small?.Place(frame.Position.z);
            large?.Place(frame.Position.z);
            small?.Draw(load, travel, cooling);
            large?.Draw(load, travel, cooling, frame.Size.z);
        }

        public void Dispose()
        {
            small?.Dispose();
            large?.Dispose();
            small = null;
            large = null;
        }
    }
}
