using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>补铆把原来的铜帽送到实际墙格，确认修回耐久后才压钉和接招。</summary>
internal static class CopperRivetV4
{
    internal static SpellRecipe Recipe { get; } = TileWorkV4.Build(
        CopperRivetCast.GatherTime, SpellEventKind.Repaired,
        static (world, tile) => CopperRivetCast.CanPickWall(world.Caster, TileWorkV4.TileOrder(world, tile)),
        static (world, tile) =>
        {
            int before = tile.health;
            if (before >= CopperRivetCast.FullHealth) return 0f;
            int amount = Mathf.Max(0, Mathf.RoundToInt(CopperRivetCast.MaxRepair * world.EffectScale));
            tile.health = Mathf.Min(CopperRivetCast.FullHealth, before + amount);
            return tile.health - before;
        },
        new RivetShape(), AtHand, Fly, CopperRivetCast.FlightTime, useActualPoint: true);

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .46f;

    private static Vector3 Fly(in CastStep step, float age)
    {
        float time = Mathf.Clamp01(age / CopperRivetCast.FlightTime);
        return Vector3.Lerp(step.Origin, step.Aim, time * (.58f + .42f * time)) +
               Vector3.forward * (.32f * Mathf.Sin(time * Mathf.PI));
    }

    private sealed class RivetShape : SpellShape, IWorldSpellLaunch
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtHand) return;
            Vector2 aim = part.Step.Aim;
            Vector2 centre = new(Mathf.Floor(aim.x) + .5f, Mathf.Floor(aim.y) + .5f);
            var (face, _, direction) = CopperRivetCast.Face(
                centre, aim, world.Caster.current_position, part.Step.Forward);
            part.MoveOrigin(SpatialActorPose.Hand(world.Caster, direction, .32f), direction, face);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * (.15f * WorldSpellEffects.GroundScale(frame.Size)), frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Flight(frame.Position, Axis(frame), frame.Progress, 0f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Flight(frame.Position, Axis(frame), 1f, frame.Progress);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind is not (SpellEventKind.Expired or SpellEventKind.Repaired) || brush is not WorldSpellBrush world)
                return;
            CopperRivetDrawing art = Art(world, frame);
            Vector2 axis = Axis(frame);
            if (result.Kind == SpellEventKind.Repaired)
            {
                Vector3 point = frame.Position;
                Vector2 centre = new(Mathf.Floor(point.x) + .5f, Mathf.Floor(point.y) + .5f);
                Vector2 outward = (Vector2)point - centre;
                if (outward.sqrMagnitude < .01f) outward = -frame.Forward;
                outward = Mathf.Abs(outward.x) >= Mathf.Abs(outward.y)
                    ? new Vector2(Mathf.Sign(outward.x), 0f) : new Vector2(0f, Mathf.Sign(outward.y));
                world.KeepArt(frame.Seed, CopperRivetCast.SettleTime, age => art.Seat(point, outward, axis, age));
            }
            else
            {
                Vector3 point = result.Point;
                world.KeepArt(frame.Seed, CopperRivetCast.EmptyTime,
                    age => art.Withdraw(point, axis, age / CopperRivetCast.EmptyTime));
            }
        }

        private static Vector2 Axis(in SpellFrame frame)
        {
            Vector2 heading = new(frame.Velocity.x, -frame.Velocity.y - frame.Velocity.z);
            return heading.sqrMagnitude > 1e-6f ? heading.normalized : new Vector2(frame.Forward.x, -frame.Forward.y);
        }

        private static CopperRivetDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            var art = world.UseArt(frame.Seed, root => new CopperRivetDrawing(root, seed));
            art.SetSize(frame.Size);
            return art;
        }
    }
}
