using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SandSprayCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SandSprayV4
{
    internal static SpellRecipe Recipe { get; } = new(new SandFan())
    {
        Origin = SpellOrigins.AtSource,
        Windup = Windup,
        Duration = Travel,
        ContactEvents =
        [
            new(SpellEventKind.Expired, TouchFan, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth)],
    };

    private static void TouchFan(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        Vector2 origin = frame.Position;
        if (frame.Position.z > .03f || !cast.Allows(origin)) return;
        float reach = SandSprayCast.Range * frame.Size.y;
        float cosine = Mathf.Cos(HalfAngle * frame.Size.x * Mathf.Deg2Rad);
        var walls = new List<Vector2Int>();
        ReadWalls(World.world, origin, reach, cast.Order.WorldScope, walls);
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
            context.Part.Step.TargetId);
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, reach, enemies))
        {
            Vector2 foot = actor.current_position;
            Vector2 offset = foot - origin;
            float distance = offset.magnitude;
            if (distance < InnerRange || Vector2.Dot(offset, frame.Forward) < distance * cosine ||
                !cast.Allows(foot) || FirstObstruction(origin, foot, walls) <= 1f) continue;
            context.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id, direction: frame.Forward));
        }
    }

    private sealed class SandFan : SpellShape, IWorldSpellLaunch, IWorldSpellPose
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            elapsed < Windup + Travel + RecoverAfter && PaintPose(caster, renderer, forward, elapsed,
                elapsed < Windup ? -1f : elapsed - Windup, Travel);

        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, SandSprayCast.Range);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, -1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Expired || brush is not WorldSpellBrush world) return;
            SandArt drawing = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            float duration = frame.Size.z > 1f ? .48f : FinishAfter;
            world.KeepArt(frame.Seed, duration, age => drawing.Draw(stopped, age));
        }

        private static SandArt Art(WorldSpellBrush world, int part) =>
            world.UseArt(part, root => new SandArt(root, world.Cast, unchecked((int)world.Cast.Id - part)));
    }

    private sealed class SandArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        private readonly List<Vector2Int> walls = new();
        private SandSprayDrawing drawing;
        private Vector3 size, origin;

        internal void Draw(in SpellFrame frame, float after)
        {
            Vector3 next = new(frame.ContactSize.x, frame.ContactSize.y, frame.Size.z);
            bool rebuild = drawing == null || (next - size).sqrMagnitude > .000625f;
            if (rebuild)
            {
                drawing?.Dispose();
                size = next;
                drawing = new SandSprayDrawing(root, frame.Position, frame.Forward, seed, size.x, size.y,
                    new SpellAppearance(size.z, 0f));
            }
            bool readWalls = rebuild || origin != frame.Position || after <= .001f;
            origin = frame.Position;
            if (readWalls) ReadWalls(World.world, origin, SandSprayCast.Range * size.y, cast.Order.WorldScope, walls);
            drawing.Place(origin, frame.Forward);
            drawing.Draw(after >= 0f ? 1f : frame.Progress, after, walls, Exposed);
        }

        private bool Exposed(Vector2 point) => cast.Allows(point) && FirstObstruction(origin, point, walls) > 1f;

        public void Dispose() => drawing?.Dispose();
    }
}
