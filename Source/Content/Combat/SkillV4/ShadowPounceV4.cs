using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ShadowPounceCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ShadowPounceV4
{
    internal static SpellRecipe Recipe { get; } = new(new PounceShape())
    {
        Windup = RiseAt,
        Duration = CloseAt - RiseAt,
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, SpellOperations.Bind(TouchAround, SpellOperations.Touch), emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Neg)],
    };

    private static void TouchAround(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Vector2 point = context.Result.Point;
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
            context.Part.Step.TargetId);
        foreach (Actor actor in CombatTargeting.EnemiesAround(point, context.Part.Volume.Half.x, enemies))
        {
            Vector2 foot = actor.current_position;
            if (!cast.Allows(foot)) continue;
            Vector2 inward = (point - foot).normalized;
            context.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id, direction: inward));
        }
    }

    private sealed class PounceShape : SpellShape
    {
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress * RiseAt);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, Mathf.Lerp(RiseAt, CloseAt, frame.Progress));

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind is not (SpellEventKind.Ground or SpellEventKind.Expired) || brush is not WorldSpellBrush world)
                return;
            if (result.Kind == SpellEventKind.Expired && frame.Position.z <= .01f && world.Cast.Allows(frame.Position))
                return;
            PounceArt drawing = Art(world, frame.Seed);
            SpellFrame finished = frame;
            world.KeepArt(frame.Seed, FadeAfter, age => drawing.Draw(finished, CloseAt + age, age));
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float time)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, time, -1f);
        }

        private static PounceArt Art(WorldSpellBrush world, int part) =>
            world.UseArt(part, root => new PounceArt(root, unchecked((int)world.Cast.Id - part)));
    }

    private sealed class PounceArt(Transform root, int seed) : IDisposable
    {
        private ShadowPounceDrawing small;
        private ShadowPounceGrandDrawing large;
        private float scale, lift;

        internal void Draw(in SpellFrame frame, float time, float age)
        {
            float radius = Radius * WorldSpellEffects.GroundScale(frame.ContactSize);
            float height = frame.Size.z;
            if (Mathf.Abs(radius - scale) > .025f || Mathf.Abs(height - lift) > .025f)
            {
                Dispose();
                scale = radius;
                lift = height;
                if (height > 1f)
                    large = new ShadowPounceGrandDrawing(root, frame.Position, radius, new SpellAppearance(height, 0f));
                else
                    small = new ShadowPounceDrawing(root, frame.Position, seed, radius);
            }
            small?.Place(frame.Position);
            small?.Draw(time, age);
            large?.Place(frame.Position);
            large?.Draw(time, age);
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
