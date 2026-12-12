using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>削坡的岩刃沿真实山缘出手，降低哪一格仍按改动前的原版地表判定。</summary>
internal static class PlaneSlopeV4
{
    private const float TravelTime = PlaneSlopeCast.ContactTime - PlaneSlopeCast.ReleaseTime;

    internal static SpellRecipe Recipe { get; } = TileWorkV4.Build(
        PlaneSlopeCast.ReleaseTime, TileOperationV4.Level,
        new SlopeShape(), AtRidge, Fly, TravelTime);

    private static Vector3 AtRidge(in CastAim aim, Vector3 slot) => slot;

    private static Vector3 Fly(in CastStep step, float age)
    {
        float travel = Mathf.Clamp01(age / TravelTime);
        return Vector3.LerpUnclamped(step.Origin, step.Aim, travel * travel);
    }

    private static WorldTile Tile(Vector3 point) =>
        World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    private sealed class SlopeShape : SpellShape, IWorldSpellLaunch
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtRidge ||
                Tile(part.Step.Aim) is not { } mountain) return;
            var face = PlaneSlopeCast.ReadFace(World.world, mountain, world.Caster.current_position, false);
            Vector2 touch = face.Touch - face.Outward * .001f;
            Vector2 blade = touch - face.Direction * 1.02f;
            part.MoveOrigin(new Vector3(blade.x, blade.y, .28f), face.Direction, touch);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.5f, .5f, .025f), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            RidgeArt art = Art(world, frame);
            art.Picture.Place(frame.Position, art.Height, frame.Size);
            float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.015f, PlaneSlopeCast.ReleaseTime,
                frame.Progress * PlaneSlopeCast.ReleaseTime));
            art.Picture.PaintApproach(gather, 0f, Vector2.zero, 0f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            RidgeArt art = Art(world, frame);
            art.Picture.Place(frame.Position, art.Height, frame.Size);
            art.Picture.PaintApproach(1f, frame.Progress * frame.Progress, Vector2.zero, 0f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.TileChanged || brush is not WorldSpellBrush world ||
                world.FindArt<RidgeArt>(frame.Seed) is not { } art) return;
            art.Picture.Place(frame.Position, art.Height, frame.Size);
            world.KeepArt(frame.Seed, PlaneSlopeCast.SettleTime, art.Picture.Settle);
        }

        private static RidgeArt Art(WorldSpellBrush world, in SpellFrame frame)
        {
            WorldTile mountain = world.Cast.Local == null ? Tile(frame.Aim) : null;
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            Vector2 forward = frame.Forward;
            return world.UseArt(frame.Seed, root =>
            {
                if (mountain == null)
                    return new RidgeArt(new PlaneSlopeDrawing(root, Vector2.zero, new Vector2(-forward.y, forward.x),
                        -forward, forward, 0f, seed, default), 0f);
                var face = PlaneSlopeCast.ReadFace(World.world, mountain, (Vector2)world.Cast.Foot, false);
                float height = mountain.Type.block_height;
                return new RidgeArt(new PlaneSlopeDrawing(root, face.Touch, face.Along, face.Outward,
                    face.Direction, height, seed, default), height);
            });
        }
    }

    private sealed class RidgeArt(PlaneSlopeDrawing picture, float height) : System.IDisposable
    {
        internal PlaneSlopeDrawing Picture { get; } = picture;
        internal float Height { get; } = height;
        public void Dispose() => Picture.Dispose();
    }
}
