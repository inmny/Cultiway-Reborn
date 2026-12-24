using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>把射向地块的光片及暖束接到四代轨迹，落地后才核对实际格子。</summary>
internal static partial class TileProjectileV4
{
    private const float WashFlight = ClearCorruptionCast.ContactAt - ClearCorruptionCast.ReleaseAt;

    /// <summary>洗蚀沿原来靠近草皮的短弧送出光片，只清触及的一格腐化地表。</summary>
    internal static SpellRecipe ClearCorruption { get; } = TileWorkV4.Build(
        ClearCorruptionCast.ReleaseAt, SpellEventKind.TileChanged,
        static (world, tile) => ClearCorruptionCast.CanTarget(world.Caster, TileWorkV4.TileOrder(world, tile)),
        static tile =>
        {
            MapAction.terraformTile(tile, null, TopTileLibrary.grass_low, TerraformLibrary.nothing);
            return tile.main_type == TileLibrary.soil_low && tile.top_type == TopTileLibrary.grass_low &&
                   tile.Type == TopTileLibrary.grass_low;
        },
        new WashShape(), AtHand, FlyWash, WashFlight, new EffectMeaning("Purify"));

    /// <summary>融冰沿原来的暖光行程，只对真正接触且仍冻结的可解冻格子作用。</summary>
    internal static SpellRecipe ThawTile { get; } = TileWorkV4.Build(
        ThawTileCast.GatherTime, TileOperationV4.Thaw,
        new ThawShape(), AtHand, FlyThaw, ThawTileCast.TravelTime);

    /// <summary>排阵时先估算掌高，聚光时再读取原版人物姿势。</summary>
    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .52f;

    /// <summary>从安排的瞄点取实际格心，保留该阵位的高度。</summary>
    private static Vector3 GridPoint(Vector3 point) =>
        new(Mathf.Floor(point.x) + .5f, Mathf.Floor(point.y) + .5f, point.z);

    /// <summary>洗蚀先触及来向这一侧的地表。</summary>
    private static Vector3 NearEdge(in CastStep step)
    {
        Vector2 forward = step.Forward;
        float edge = .43f / Mathf.Max(Mathf.Abs(forward.x), Mathf.Abs(forward.y));
        return GridPoint(step.Aim) - (Vector3)(forward * edge);
    }

    /// <summary>保留原浅光前缘的微抬轨迹。</summary>
    private static Vector3 FlyWash(in CastStep step, float age)
    {
        float travel = Mathf.Clamp01(age / WashFlight);
        return Vector3.Lerp(step.Origin, NearEdge(step), travel) +
               Vector3.forward * (.11f * Mathf.Sin(travel * Mathf.PI));
    }

    /// <summary>保留原暖束先展开再下沉的飞行时序。</summary>
    private static Vector3 FlyThaw(in CastStep step, float age)
    {
        float travel = Mathf.Clamp01(age / ThawTileCast.TravelTime);
        float glide = travel * (2f - travel);
        Vector3 point = Vector3.Lerp(step.Origin, GridPoint(step.Aim), travel * (.65f + .35f * travel));
        point.z = Mathf.Lerp(step.Origin.z, step.Aim.z, glide) +
                  .2f * Mathf.Sin(travel * Mathf.PI) * (1f - travel);
        return point;
    }

    /// <summary>共用只处理单格的形状和实际掌边起点，画法各自提供。</summary>
    private abstract class HandShape<T> : SpellShape, IWorldSpellLaunch where T : class, IDisposable
    {
        /// <summary>更换为其他起点时尊重词条，不再用原掌边位置覆盖它。</summary>
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtHand) return;
            Vector2 delta = (Vector2)GridPoint(part.Step.Aim) - world.Caster.current_position;
            Vector2 forward = delta.sqrMagnitude > 1e-8f ? delta.normalized : part.Step.Forward;
            part.MoveOrigin(Hand(world.Caster, part.Step, forward, delta.magnitude), forward);
        }

        /// <summary>落点每份只作用一格，尺寸词条同时可以独立放大光束。</summary>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.5f, .5f, .025f), frame.Forward, false);

        protected abstract Vector3 Hand(Actor caster, in CastStep step, Vector2 forward, float distance);
        protected abstract T Create(Transform root, int seed, in SpellFrame frame);

        /// <summary>同一份施放全程复用原来的一套画法。</summary>
        protected T Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int castSeed = unchecked((int)world.Cast.Id - frame.Seed);
            SpellFrame pose = frame;
            return world.UseArt(frame.Seed, root => Create(root, castSeed, pose));
        }
    }

    /// <summary>画洗蚀原光片、触地的碎亮边和原根纹。</summary>
    private sealed class WashShape : HandShape<ClearCorruptionDrawing>
    {
        protected override Vector3 Hand(Actor caster, in CastStep step, Vector2 forward, float distance)
        {
            Vector3 hand = SpatialActorPose.Hand(caster, forward, .20f);
            Vector3 edge = NearEdge(step);
            return Vector2.Dot((Vector2)(edge - hand), forward) > 0f ? hand : new Vector3(edge.x, edge.y, hand.z);
        }

        protected override ClearCorruptionDrawing Create(Transform root, int seed, in SpellFrame frame) =>
            new(root, frame.Aim, frame.Aim, frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float gather = Mathf.InverseLerp(.018f, ClearCorruptionCast.ReleaseAt,
                frame.Progress * ClearCorruptionCast.ReleaseAt);
            Art(world, frame).Sliver(frame.Position, (.22f + .24f * gather) * frame.Size.y,
                (.08f + .07f * gather) * frame.Size.x, gather);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Sliver(frame.Position, (.46f + .27f * frame.Progress) * frame.Size.y,
                    (.15f + .08f * frame.Progress) * frame.Size.x, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.TileChanged || brush is not WorldSpellBrush world) return;
            var art = Art(world, frame);
            Vector3 touch = frame.Position;
            art.PlaceTarget(result.Point, touch);
            world.KeepArt(frame.Seed, ClearCorruptionCast.ClearFor, age => art.Wash(touch, age));
        }
    }

    /// <summary>接回原暖光、薄霜和只在实冻解除时画出的湿边。</summary>
    private sealed class ThawShape : HandShape<ThawTileDrawing>
    {
        protected override Vector3 Hand(Actor caster, in CastStep step, Vector2 forward, float distance) =>
            SpatialActorPose.Hand(caster, forward, Mathf.Min(.34f, distance * .55f));

        protected override ThawTileDrawing Create(Transform root, int seed, in SpellFrame frame) =>
            new(root, GridPoint(frame.Aim), seed);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            ThawTileDrawing art = Art(world, frame);
            art.SetLightSize(frame.Size);
            art.Gather(frame.Position, frame.Forward, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (world.Cast.Local != null)
            {
                var ice = Art(world, frame);
                ice.SetLightSize(frame.Size);
                ice.Approach(frame.Position, frame.Forward, frame.Progress, new Color32(149, 211, 233, 255));
                return;
            }
            WorldTile target = Tile(frame.Aim);
            if (target == null) return;
            ThawTileDrawing art = Art(world, frame);
            art.SetLightSize(frame.Size);
            art.Approach(frame.Position, frame.Forward, frame.Progress, target.getColor());
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (world.Cast.Local != null)
            {
                if (result.Kind == SpellEventKind.TileContact) Art(world, frame).RememberFrost(new Color32(149, 211, 233, 255));
                if (result.Kind != SpellEventKind.TileChanged) return;
                var earth = Art(world, frame);
                earth.PlaceGround(result.Point);
                earth.RestoreSurface(new Color32(152, 111, 67, 255));
                Vector2 axis = frame.Forward;
                world.KeepArt(frame.Seed, ThawTileCast.SettleTime, age => earth.Settle(axis, age));
                return;
            }
            if (result.Kind == SpellEventKind.TileContact && Tile(result.Point) is { } ice)
                Art(world, frame).RememberFrost(ice.getColor());
            if (result.Kind != SpellEventKind.TileChanged || Tile(result.Point) is not { } land) return;
            var art = Art(world, frame);
            Vector2 forward = frame.Forward;
            art.PlaceGround(result.Point);
            art.RestoreSurface(land.getColor());
            world.KeepArt(frame.Seed, ThawTileCast.SettleTime, age => art.Settle(forward, age));
        }

        private static WorldTile Tile(Vector2 point) => World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
    }
}
