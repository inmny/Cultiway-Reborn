using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlareCrackCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FlareCrackV4
{
    internal static SpellRecipe Recipe { get; } = new(new CrackShape())
    {
        Windup = WarningTime,
        Duration = RiseTime,
        ContactEvents =
        [
            new(SpellEventKind.Expired, SpellOperations.Bind(LandOnDryGround, SpellOperations.AtGround), SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, SpellOperations.Bind(TouchAlongBand, SpellOperations.Touch), emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private static bool Dry(WorldSpellCast world, Vector2 point) =>
        world.Allows(point) && FlareCrackBand.IsDry(World.world, point, world.Order.WorldScope);

    private static void LandOnDryGround(SpellEffectContext context)
    {
        Vector3 point = context.Result.Point;
        if (point.z > .01f || !Dry((WorldSpellCast)context.World, point)) return;
        point.z = 0f;
        var frame = context.Part.Frame;
        var band = MakeBand((WorldSpellCast)context.World, point, frame.Forward, frame.Size);
        float half = (band.PositiveEnd - band.NegativeEnd) * .5f;
        if (half <= 0f) return;
        Vector2 centre = band.Centre + band.Axis * (band.NegativeEnd + half);
        var volume = new SpellVolume(centre, new Vector3(half, band.Width, .04f), frame.Forward, false);
        context.Emit(new SpellEvent(SpellEventKind.Ground, point, direction: frame.Forward,
            ground: new SpellGroundFootprint(volume, point)));
    }

    private static void TouchAlongBand(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        if (context.Result.Ground is not { } area) return;
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
        foreach (Actor actor in CombatTargeting.EnemiesAround(area.Volume.Centre, area.Volume.Reach, enemies))
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            if (Grounded(actor) && GroundCoverageV4.Contains(area.Volume, foot, 0f) &&
                WorldSpellEffects.IncludesGround(area, foot) && Dry(cast, foot))
                context.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id, direction: frame.Side, ground: area));
        }
    }

    private static FlareCrackBand MakeBand(WorldSpellCast cast, Vector3 point, Vector2 facing, Vector3 size)
    {
        var band = new FlareCrackBand(World.world, point, facing, cast.Caster, cast.Order.WorldScope,
            WorldSpellEffects.GroundScale(size));
        band.Clip();
        return band;
    }

    private sealed class CrackShape : SpellShape, IWorldSpellPlacement
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) => Dry(cast, step.Aim);

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float scale = WorldSpellEffects.GroundScale(frame.Size);
            float length = scale > 1f ? FlareCrackBand.HalfLength + 8f * (scale - 1f) : FlareCrackBand.HalfLength * scale;
            return new SpellVolume(frame.Position, new Vector3(length, FlareCrackBand.HalfWidth * scale, .22f),
                frame.Forward, false);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress, 0f);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, 1f, frame.Progress);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ground || brush is not WorldSpellBrush world) return;
            FlareCrackDrawing drawing = Art(world, frame);
            FlareCrackBand band = MakeBand(world.Cast, result.Point, frame.Forward, frame.Size);
            SpellAppearance look = Look(frame);
            float closing = look.NeedsScaleDrawing ? .62f : CloseTime;
            drawing.Place(result.Point);
            world.KeepArt(frame.Seed, closing, age => drawing.Draw(band, 1f, 1f, age, closing, look));
        }

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float warning, float rise)
        {
            if (brush is not WorldSpellBrush world) return;
            FlareCrackDrawing drawing = Art(world, frame);
            drawing.Place(frame.Position);
            drawing.Draw(MakeBand(world.Cast, frame.Position, frame.Forward, frame.Size), warning, rise, 0f,
                look: Look(frame));
        }

        private static SpellAppearance Look(in SpellFrame frame) => new(frame.Size.z, 0f);

        private static FlareCrackDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            float size = WorldSpellEffects.GroundScale(frame.Size);
            return world.UseArt(frame.Seed, root => new FlareCrackDrawing(root, Vector2.zero, seed, size, default));
        }
    }
}
