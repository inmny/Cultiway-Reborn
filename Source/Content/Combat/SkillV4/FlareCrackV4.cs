using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Content.Visuals.PixelFx;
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
            new(SpellEventKind.Expired, LandOnDryGround, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, TouchAlongBand, emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private static bool Dry(WorldSpellCast world, Vector2 point) =>
        world.Local != null ? world.DryFoot(point, true) : world.Allows(point) && FlareCrackBand.IsDry(World.world, point, world.Order.WorldScope);

    private static void LandOnDryGround(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Vector3 point = context.Result.Point;
        if (point.z > .01f || !Dry(cast, point)) return;
        point.z = 0f;
        var frame = context.Part.Frame;
        var band = MakeBand(cast, point, frame.Forward, frame.Size);
        float half = (band.PositiveEnd - band.NegativeEnd) * .5f;
        if (half <= 0f) return;
        Vector2 centre = band.Centre + band.Axis * (band.NegativeEnd + half);
        var volume = new SpellVolume(centre, new Vector3(half, band.Width, .04f), frame.Forward, false);
        context.Emit(new SpellEvent(SpellEventKind.Ground, point, direction: frame.Forward,
            ground: new SpellGroundFootprint(volume, point)));
        // 触地事件会在下一次提交时分发。这一拍已量出截面，收焰须接在起裂之后，不能空一帧。
        CrackShape.Paint(frame, cast.Visuals, 1f, 0f, band);
    }

    private static void TouchAlongBand(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        if (context.Result.Ground is not { } area) return;
        foreach (var target in cast.Opponents(area.Volume.Centre, area.Volume.Reach))
        {
            Vector3 foot = target.Foot;
            if ((cast.Local == null ? Grounded(target.Person) : foot.z <= .0001f) && GroundCoverageV4.Contains(area.Volume, foot, 0f) &&
                WorldSpellEffects.IncludesGround(area, foot) && Dry(cast, foot))
                context.Emit(new SpellEvent(SpellEventKind.Actor, foot, target.Id, direction: frame.Side, ground: area));
        }
    }

    private static FlareCrackBand MakeBand(WorldSpellCast cast, Vector3 point, Vector2 facing, Vector3 size)
    {
        var band = new FlareCrackBand(cast, point, facing,
            WorldSpellEffects.GroundScale(size));
        band.Clip();
        return band;
    }

    private sealed class CrackShape : SpellShape, IScenePlacement
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) => Dry(cast, step.Aim);

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float scale = WorldSpellEffects.GroundScale(frame.Size);
            float length = FlareCrackBand.Extent(scale);
            return new SpellVolume(frame.Position, new Vector3(length, FlareCrackBand.HalfWidth * scale, FlareCrackBand.LipHeight),
                frame.Forward, false);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress, 0f);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, 1f, frame.Progress);

        internal static void Paint(in SpellFrame frame, ISpellBrush brush, float warning, float rise,
            FlareCrackBand settled = null)
        {
            if (brush is not WorldSpellBrush world) return;
            var band = settled ?? MakeBand(world.Cast, frame.Position, frame.Forward, frame.Size);
            if (band.PositiveEnd <= band.NegativeEnd) return;
            float strength = Mathf.Sqrt(frame.DetailScale);
            var ends = new Vector2(band.NegativeEnd, band.PositiveEnd);
            var pose = new InkPose(settled == null ? InkPose.Project(frame.Position) : band.Centre,
                band.Axis, band.Facing * band.Width, settled == null ? frame.Age : 0, rise, strength,
                world.Seed + frame.Seed, ground: band.Centre.y, actionAge: settled == null ? -1f : 0f,
                working: warning, section: ends);
            float margin = Mathf.Max(-ends.x, ends.y) + strength * 3.5f;
            if (settled == null) world.Paint(Brushwork.FireFault, pose, Pigment.Flame, margin);
            else world.After(Brushwork.FireFault, pose, Pigment.Flame, Mathf.Clamp(.37f * strength, CloseTime, .68f), margin);
        }
    }
}
