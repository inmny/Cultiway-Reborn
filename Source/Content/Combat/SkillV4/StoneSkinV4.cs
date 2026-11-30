using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV4;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.StoneSkinCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class StoneSkinV4
{
    private const float Radius = .52f;

    internal static SpellRecipe Recipe { get; } = new(new SkinShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = GatherTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchCasterAndGround, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Actor | SpellEventKind.Ground),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, GuardCaster, SpellRepeat.OncePerTarget, emits: SpellEventKind.StatusApplied),
        ],
    };

    private static void GuardCaster(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Actor person = cast.Caster;
        if (person?.data == null || person.id != context.Result.Target || !CanStart(person) ||
            !GiveArmor(person, person, Duration, ArmorBonus * cast.EffectScale)) return;
        float duration = CombatStatusEffects.GetStatusRemaining(person, StatusEffects.GuardBlessing);
        if (duration > 0f)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, context.Result.Point, person.id, duration,
                context.Result.Direction));
    }

    private sealed class SkinShape : SpellShape, IWorldSpellLaunch
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(SpatialActorPose.Foot(world.Caster), part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float reach = Radius * WorldSpellEffects.GroundScale(frame.Size);
            return new SpellVolume(frame.Position, new Vector3(reach, reach, Radius * frame.Size.z), frame.Forward, true);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Draw(Art(world, frame), world.Cast, frame, frame.Progress, 0f, false, false);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Draw(Art(world, frame), world.Cast, frame, 1f, 0f, false, false);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Expired or SpellEventKind.StatusApplied)) return;
            bool applied = result.Kind == SpellEventKind.StatusApplied;
            SpellFrame stopped = frame;
            StoneSkinDrawing drawing = Art(world, frame);
            float size = Scale(frame);
            float duration = applied
                ? size > 5f ? MantleFinish : size > 1f ? GrandFinish : FinishTime
                : size > 1f ? GrandDrop : DropTime;
            world.KeepArt(frame.Seed, duration, age => Draw(drawing, world.Cast, stopped, 1f, age, true, applied));
        }

        private static float Scale(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        private static StoneSkinDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            Actor person = world.Cast.Caster;
            Vector2 origin = frame.Position;
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            return world.UseArt(frame.Seed, root =>
                new StoneSkinDrawing(root, origin, SpatialActorPose.Height(person), person.flip, seed));
        }

        private static void Draw(StoneSkinDrawing drawing, WorldSpellCast cast, in SpellFrame frame, float gather,
            float after, bool settled, bool applied)
        {
            float size = Scale(frame);
            float gatherFor = size > 1f ? GrandGather : GatherTime;
            Vector3 foot = applied ? SpatialActorPose.Foot(cast.Caster) : frame.Position;
            Vector2 display = applied ? cast.Caster.move_jump_offset + cast.Caster.shake_offset : Vector2.zero;
            drawing.Draw(foot, display, gather * gatherFor + after, after, gatherFor, settled, applied, false);
            if (size <= 1f) return;
            Vector2 debris = (Vector2)foot + frame.Forward * 1.65f;
            float debrisAt = size > 5f ? 1.12f : 1.04f;
            bool landed = after >= debrisAt && cast.Allows(debris) && DistrictSpellCast.OpenGround(
                World.world.GetTile(Mathf.FloorToInt(debris.x), Mathf.FloorToInt(debris.y)));
            drawing.DrawGrand(foot, frame.Forward, debris, gather * gatherFor + after, after, settled, applied,
                landed, size > 5f, debrisAt, cast.EffectScale, default, size);
        }
    }
}
