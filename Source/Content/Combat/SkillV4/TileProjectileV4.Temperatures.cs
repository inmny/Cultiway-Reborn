using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class TileProjectileV4
{
    /// <summary>结霜吹出原冰息，只冻结实际碰到的原版土格。</summary>
    internal static SpellRecipe FrostSoil { get; } = TileWorkV4.Build(
        FrostSoilCast.GatherTime, TileOperationV4.Frost,
        new FrostShape(), AtHand, FlyFrost, FrostSoilCast.TravelTime);

    /// <summary>淬岩用原水团低飞和蒸汽，实际碰到熔面时才尝试原版冷却。</summary>
    internal static SpellRecipe ChillLava { get; } = TileWorkV4.Build(
        ChillLavaCast.GatherTime, TileOperationV4.CoolLava,
        new LavaShape(), AtHand, FlyWater, ChillLavaCast.TravelTime);

    /// <summary>原冰息末段压落在格心靠施术者的一侧。</summary>
    private static Vector3 FlyFrost(in CastStep step, float age)
    {
        float travel = Mathf.Clamp01(age / FrostSoilCast.TravelTime);
        Vector3 target = GridPoint(step.Aim);
        float distance = Vector2.Distance(step.Origin, target);
        target -= (Vector3)(step.Forward * Mathf.Min(.18f, distance * .20f));
        Vector3 point = Vector3.Lerp(step.Origin, target, travel * (.78f + .22f * travel));
        point.z = Mathf.Lerp(step.Origin.z, target.z, travel * travel);
        return point;
    }

    /// <summary>原水团前段低飞，末段压下。</summary>
    private static Vector3 FlyWater(in CastStep step, float age)
    {
        float travel = Mathf.Clamp01(age / ChillLavaCast.TravelTime);
        Vector3 point = Vector3.Lerp(step.Origin, GridPoint(step.Aim), travel * (1.2f - .2f * travel));
        point.z = Mathf.Lerp(step.Origin.z, step.Aim.z, travel * travel);
        return point;
    }

    /// <summary>重用原本在嘴边合拢的冰气、沿路贴下的冰息与格内霜晶。</summary>
    private sealed class FrostShape : HandShape<FrostSoilDrawing>
    {
        protected override Vector3 Hand(Actor caster, in CastStep step, Vector2 forward, float distance) =>
            SpatialActorPose.Foot(caster) + (Vector3)(forward * Mathf.Min(.24f, distance * .30f)) +
            Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(caster) * .73f, .20f, 1.25f);

        protected override FrostSoilDrawing Create(Transform root, int seed, in SpellFrame frame) =>
            new(root, GridPoint(frame.Aim), default);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
            {
                var art = Art(world, frame);
                art.SetBreathSize(frame.Size);
                art.Gather(frame.Position, frame.Forward, frame.Progress);
            }
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            var art = Art(world, frame);
            art.SetBreathSize(frame.Size);
            Vector3 tail = frame.Position - frame.Velocity * Mathf.Min(frame.Age, .45f * FrostSoilCast.TravelTime);
            art.Breath(tail, frame.Position, frame.Forward, frame.Progress);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.TileChanged || brush is not WorldSpellBrush world) return;
            var art = Art(world, frame);
            Vector2 contact = frame.Position, forward = frame.Forward;
            art.PlaceGround(result.Point);
            world.KeepArt(frame.Seed, FrostSoilCast.SettleTime, age =>
                art.Settle(contact, forward, age, FrostSoilCast.SettleTime));
        }
    }

    /// <summary>沿用原淬岩水团和暗壳，冷却后的地色取自实际格子。</summary>
    private sealed class LavaShape : HandShape<ChillLavaDrawing>
    {
        protected override Vector3 Hand(Actor caster, in CastStep step, Vector2 forward, float distance)
        {
            Vector2 point = caster.current_position + forward * Mathf.Min(.34f, distance * .55f);
            return new Vector3(point.x, point.y, .30f);
        }

        protected override ChillLavaDrawing Create(Transform root, int seed, in SpellFrame frame) =>
            new(root, GridPoint(frame.Aim), seed, default);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
            {
                var art = Art(world, frame);
                art.SetWaterSize(frame.Size);
                art.Gather(frame.Position, frame.Forward, frame.Progress);
            }
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
            {
                var art = Art(world, frame);
                art.SetWaterSize(frame.Size);
                art.Approach(frame.Position, frame.Forward, frame.Progress);
            }
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.TileChanged || brush is not WorldSpellBrush world) return;
            Vector2 point = result.Point, forward = frame.Forward;
            if (world.Cast.Local != null)
            {
                var cooled = Art(world, frame);
                cooled.PlaceGround(point);
                cooled.ReadSurface(new Color32(104, 69, 52, 255));
                world.KeepArt(frame.Seed, ChillLavaCast.SettleTime, age => cooled.Settle(forward, age, true));
                return;
            }
            WorldTile tile = World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            var art = Art(world, frame);
            TileTypeBase surface = tile.Type;
            art.PlaceGround(point);
            art.ReadSurface(tile.getColor());
            world.KeepArt(frame.Seed, ChillLavaCast.SettleTime, age => art.Settle(forward, age, tile.Type == surface));
        }
    }
}
