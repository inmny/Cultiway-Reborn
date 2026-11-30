using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SunbeamCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SunbeamV4
{
    internal static SpellRecipe Recipe { get; } = new(new BeamShape())
    {
        Origin = AtShoulder,
        Windup = WarningTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, TouchBand, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, new ElementComposition(pos: 1f))],
    };

    private static Vector3 AtShoulder(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .55f;

    private static void TouchBand(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        float width = WorldSpellEffects.GroundScale(frame.Size);
        float reach = Reach(width), half = HalfWidth * width;
        Vector2 side = new(-frame.Forward.y, frame.Forward.x);
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
            context.Part.Step.TargetId);
        foreach (Actor actor in CombatTargeting.EnemiesAround(frame.Position, reach + half, enemies))
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            Vector2 offset = foot - frame.Position;
            float along = Vector2.Dot(offset, frame.Forward);
            if (along < StartAt || along > reach || Mathf.Abs(Vector2.Dot(offset, side)) > half ||
                frame.Position.z < foot.z || frame.Position.z > foot.z + SpatialActorPose.Height(actor) ||
                !cast.Allows(foot)) continue;
            context.Emit(new SpellEvent(SpellEventKind.Actor, new Vector3(foot.x, foot.y, frame.Position.z),
                actor.id, direction: frame.Forward));
        }
    }

    private sealed class BeamShape : SpellShape, IWorldSpellLaunch, IWorldSpellPose
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtShoulder) return;
            Actor caster = cast.Caster;
            Vector2 foot = caster.current_position;
            part.MoveOrigin(new Vector3(foot.x, foot.y, AnchorHeight(caster)), part.Step.Forward);
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            SunbeamDrawing.PaintPose(caster, renderer, forward, elapsed,
                elapsed < WarningTime ? -1f : elapsed - WarningTime);

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float width = WorldSpellEffects.GroundScale(frame.Size);
            float reachX = DistanceToEdge(frame.Position.x, frame.Forward.x, MapBox.width);
            float reachY = DistanceToEdge(frame.Position.y, frame.Forward.y, MapBox.height);
            float reach = Mathf.Min(Reach(width), Mathf.Min(reachX, reachY));
            float start = Mathf.Min(StartAt, reach);
            Vector3 middle = frame.Position + (Vector3)(frame.Forward * ((start + reach) * .5f));
            return new SpellVolume(middle, new Vector3(HalfWidth * width, (reach - start) * .5f, .03f),
                frame.Forward, false);
        }

        private static float DistanceToEdge(float position, float forward, float edge)
        {
            if (Mathf.Abs(forward) <= 1e-6f) return float.PositiveInfinity;
            float limit = forward > 0f ? edge - .001f : 0f;
            return Mathf.Max(0f, (limit - position) / forward);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, 1f);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Actor)
                world.FindArt<BeamArt>(frame.Seed)?.Contacts.Add(result.Point);
            if (result.Kind != SpellEventKind.Expired) return;
            BeamArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            float duration = frame.Size.z > 1f ? SunbeamDrawing.GrandAfter : BeamTime;
            world.KeepArt(frame.Seed, duration, age => art.Draw(stopped, 1f, age));
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float warning)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, warning, -1f);
        }

        private static BeamArt Art(WorldSpellBrush world, int part) =>
            world.UseArt(part, root => new BeamArt(root, world.Cast, unchecked((int)world.Cast.Id - part)));
    }

    private sealed class BeamArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal List<Vector2> Contacts { get; } = new();
        private SunbeamDrawing drawing;
        private float height;

        internal void Draw(in SpellFrame frame, float warning, float age)
        {
            if (drawing == null || Mathf.Abs(frame.Size.z - height) > .025f)
            {
                drawing?.Dispose();
                height = frame.Size.z;
                drawing = new SunbeamDrawing(root, new SpellAppearance(height, 0f), seed, cast.Allows);
            }
            float width = WorldSpellEffects.GroundScale(frame.ContactSize);
            drawing.Draw(frame.Position, frame.Forward, width, warning, age, Contacts);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
