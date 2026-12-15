using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.VineSnapCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class VineSnapV4
{
    internal static SpellRecipe Recipe { get; } = new(new VineShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = WarningTime,
        Duration = LashTime,
        ContactEvents =
        [
            new(SpellEventKind.Expired, SpellOperations.Bind(SweepStrip, SpellOperations.Touch), SpellRepeat.OncePerPart,
                emits: SpellEventKind.Actor | SpellEventKind.Ground),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wood)],
    };

    private static float Reach(Vector3 size) => RootAt + (VineSnapCast.Range - RootAt) * size.y;

    private static void SweepStrip(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        Vector3 origin = frame.Position;
        if (!cast.Allows((Vector2)origin + frame.Forward * RootAt)) return;
        float reach = Reach(frame.Size), width = HalfWidth * frame.Size.x;
        Vector3 tip = origin + (Vector3)(frame.Forward * reach);
        var strip = SpellGroundFootprint.Strip((Vector2)origin + frame.Forward * RootAt, tip, width);
        var ground = GroundCoverageV4.Resolve(cast, strip, context.Part.Step.FollowPermission);
        if (tip.z <= .01f && ground.Cells.Count > 0)
            context.Emit(new SpellEvent(SpellEventKind.Ground, (Vector2)tip, direction: frame.Forward, ground: ground));
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, Mathf.Sqrt(reach * reach + width * width), enemies))
        {
            Vector3 point = SpatialActorPose.Foot(actor);
            Vector2 offset = point - origin;
            float along = Vector2.Dot(offset, frame.Forward);
            if (along < RootAt || along > reach || Mathf.Abs(Vector2.Dot(offset, frame.Side)) > width ||
                Mathf.Abs(point.z - origin.z) > ReachHeight * frame.Size.z || !WorldSpellEffects.IncludesGround(ground, point)) continue;
            context.Emit(new SpellEvent(SpellEventKind.Actor, point, actor.id, direction: frame.Forward, ground: ground));
        }
    }

    private sealed class VineShape : SpellShape, IWorldSpellPlacement
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            cast.Allows((Vector2)step.Origin + step.Forward * RootAt);

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float reach = Reach(frame.Size), height = ReachHeight * frame.Size.z;
            return new SpellVolume(frame.Position + (Vector3)(frame.Forward * ((reach + RootAt) * .5f)),
                new Vector3(HalfWidth * frame.Size.x, (reach - RootAt) * .5f, height), frame.Forward, false);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Drawing.Draw(frame.Progress, 0f, -1f, 0f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Drawing.Draw(1f, frame.Progress, -1f, frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Expired)
            {
                Picture art = Art(world, frame);
                art.Struck = world.Clock;
                float raised = frame.Age;
                world.KeepArt(frame.Seed, Finish(frame.Size), age => art.Drawing.Draw(1f, 1f, age, raised));
            }
            if (result.Kind == SpellEventKind.Damage && world.FindArt<Picture>(frame.Seed) is { } hitArt)
                hitArt.Drawing.NoteHit(result.Point, result.Point.z, world.Clock - hitArt.Struck);
        }

        private static bool Large(Vector3 size) => Mathf.Max(WorldSpellEffects.GroundScale(size), size.z) > 1f;
        private static float Finish(Vector3 size) => Large(size) ? .75f : FinishAfter;

        private static Picture Art(WorldSpellBrush world, in SpellFrame frame)
        {
            float reach = Reach(frame.Size), width = HalfWidth * frame.Size.x;
            Picture art = world.UseArt(frame.Seed, root => new Picture(new VineSnapDrawing(root, Vector2.zero,
                Vector2.right, Vector2.up, VineSnapCast.Range, HalfWidth, RecoilAfter, FinishAfter, default,
                world.Cast.Order.WorldScope == null ? null : world.Cast.Allows)));
            art.Drawing.Fit(frame.Position, frame.Forward, frame.Side, reach, width, frame.Size.z,
                Large(frame.Size) ? .26f : RecoilAfter, Finish(frame.Size));
            return art;
        }
    }

    private sealed class Picture(VineSnapDrawing drawing) : IDisposable
    {
        internal VineSnapDrawing Drawing { get; } = drawing;
        internal float Struck;
        public void Dispose() => Drawing.Dispose();
    }
}
