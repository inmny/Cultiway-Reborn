using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>烘滩保留原来的掌前热气和岸边水汽，只有实际触到合格水格才变成沙地。</summary>
internal static class DryShoreV4
{
    internal static SpellRecipe Recipe { get; } = TileWorkV4.Build(
        DryShoreCast.GatherTime, TileOperationV4.Dry,
        new ShoreShape(), AtPalm, Fly, DryShoreCast.TravelTime);

    private static Vector3 AtPalm(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(((Vector2)(slot - aim.Source)).normalized * .25f) + Vector3.forward * .43f;

    private static Vector3 Fly(in CastStep step, float age)
    {
        float travel = Mathf.Clamp01(age / DryShoreCast.TravelTime);
        Vector2 centre = new(Mathf.Floor(step.Aim.x) + .5f, Mathf.Floor(step.Aim.y) + .5f);
        Vector2 inward = (centre - (Vector2)step.Aim).normalized;
        if (inward == Vector2.zero) inward = step.Forward;
        Vector2 lead = (Vector2)step.Aim - inward * .76f;
        Vector2 start = Vector2.Lerp(step.Origin, lead, travel);
        Vector2 end = Vector2.Lerp(lead, step.Aim, travel);
        Vector2 point = Vector2.Lerp(start, end, travel);
        return new Vector3(point.x, point.y, step.Origin.z * (1f - travel) * (1f - travel));
    }

    private sealed class ShoreShape : SpellShape, IWorldSpellLaunch, IWorldSpellPose
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtPalm) return;
            var order = new ActiveAbilityTarget(null, part.Step.Aim, worldScope: world.Order.WorldScope);
            if (!DryShoreCast.TryFindShore(world.Caster, order, out WorldTile water, out WorldTile sand)) return;
            Vector2 inward = water.pos - sand.pos;
            Vector2 centre = (Vector2)water.posV3;
            Vector2 edge = centre - inward * .5f;
            Vector2 foot = world.Caster.current_position;
            Vector2 facing = (edge - foot).normalized;
            if (facing == Vector2.zero) facing = inward;
            Vector2 palm = foot + facing * .25f;
            part.MoveOrigin(new Vector3(palm.x, palm.y, .43f + Mathf.Max(0f, world.Caster.position_height)),
                facing, edge + inward * .11f);
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            DryShoreCast.PaintSending(caster, renderer, forward, elapsed);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.5f, .5f, .025f), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            DryShoreDrawing art = Art(world, frame);
            art.SizeBy(frame.Size);
            art.Gather(frame.Position, frame.Forward, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            DryShoreDrawing art = Art(world, frame);
            art.SizeBy(frame.Size);
            art.Flight(frame.Position, frame.Forward, frame.Progress);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.TileChanged || brush is not WorldSpellBrush world) return;
            DryShoreDrawing art = Art(world, frame);
            Vector2 centre = result.Point;
            Vector2 inward = (centre - (Vector2)frame.Aim).normalized;
            if (inward == Vector2.zero)
            {
                float closest = float.PositiveInfinity;
                WorldTile tile = World.world.GetTile(Mathf.FloorToInt(centre.x), Mathf.FloorToInt(centre.y));
                foreach (WorldTile neighbor in tile.neighbours)
                {
                    if (!DryShoreCast.IsBareSand(neighbor)) continue;
                    float distance = ((Vector2)neighbor.posV3 - world.Cast.Caster.current_position).sqrMagnitude;
                    if (distance >= closest) continue;
                    inward = tile.pos - neighbor.pos;
                    closest = distance;
                }
            }
            if (inward == Vector2.zero) inward = result.DirectionOr(frame.Forward);
            Vector2 edge = centre - inward * .5f;
            art.SizeBy(frame.Size);
            world.KeepArt(frame.Seed, DryShoreCast.SteamTime, age => art.Steam(edge, inward, age));
        }

        private static DryShoreDrawing Art(WorldSpellBrush world, in SpellFrame frame) =>
            world.UseArt(frame.Seed, static root => new DryShoreDrawing(root));
    }
}
