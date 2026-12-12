using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SproutPulseV4
{
    internal static SpellRecipe Recipe { get; } = new(new SproutShape())
    {
        Duration = SproutPulseCast.PulseTime,
        Contact = new ContactRule(SpellEventKind.Ground, SpellEventKind.Ground),
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, SpellOperations.Bind(ContactCrops, SpellOperations.TouchObject), SpellRepeat.OncePerPart, emits: SpellEventKind.ObjectContact),
        ],
        Effects = [new(SpellEventKind.ObjectContact, SpellOperations.Bind(GrowCrop, SpellOperations.Structure(SpellEventKind.Grown, 1)), SpellRepeat.OncePerTarget, emits: SpellEventKind.Grown)],
    };

    private static bool CanGrow(WorldTile tile) =>
        CropGrowthPacing.CanApply(tile) && tile.building.asset.id == "wheat";

    private static void ContactCrops(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Vector2 center = context.Result.Point;
        float radius = context.Part.Volume.Half.x;
        for (int row = Mathf.FloorToInt(center.y - radius); row <= Mathf.FloorToInt(center.y + radius); row++)
        for (int column = Mathf.FloorToInt(center.x - radius); column <= Mathf.FloorToInt(center.x + radius); column++)
        {
            Vector2 point = new(column + .5f, row + .5f);
            WorldTile tile = World.world.GetTile(column, row);
            if ((point - center).sqrMagnitude > radius * radius || !world.Allows(point) || !CanGrow(tile)) continue;
            context.Emit(new SpellEvent(SpellEventKind.ObjectContact, point, tile.building.id,
                direction: context.Part.Frame.Forward));
        }
    }

    private static void GrowCrop(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        WorldTile tile = World.world.GetTile(Mathf.FloorToInt(hit.Point.x), Mathf.FloorToInt(hit.Point.y));
        if (!World.world_era.flag_crops_grow || !world.Allows(hit.Point) || !CanGrow(tile) ||
            tile.building.id != hit.Target || !SproutPulseCast.ApplyGrowth(tile.building, SproutPulseCast.GrowthFraction,
                out float added)) return;
        context.Emit(new SpellEvent(SpellEventKind.Grown, hit.Point, hit.Target, added, hit.Direction));
    }

    private sealed class SproutShape : SpellShape
    {
        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, SproutPulseCast.Radius);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if ((frame.Position - frame.Aim).sqrMagnitude <= .0001f || brush is not WorldSpellBrush world) return;
            Art(world, frame.Seed, frame.Aim).Drawing.DrawMoving(frame.Position, frame.Forward, frame.Size, frame.Progress);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Grown || brush is not WorldSpellBrush world) return;
            SproutArt art = Art(world, frame.Seed, frame.Position);
            if (art.Crops.Count == 0)
            {
                Vector3 size = frame.Size;
                world.KeepArt(frame.Seed, SproutPulseDrawing.Duration, age => art.Drawing.Draw(age, size));
            }
            art.Crops.Add(result.Point);
        }

        private static SproutArt Art(WorldSpellBrush world, int seed, Vector2 around) =>
            world.UseArt(seed, root => new SproutArt(root, around));
    }

    private sealed class SproutArt : IDisposable
    {
        internal readonly List<Vector2> Crops = new();
        internal SproutPulseDrawing Drawing { get; }

        internal SproutArt(Transform root, Vector2 center) => Drawing = new SproutPulseDrawing(root, center, Crops, default);

        public void Dispose() => Drawing.Dispose();
    }
}
