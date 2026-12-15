using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class TileOperationV4(string name, SpellEventKind result, Func<WorldSpellCast, WorldTile, bool> accepts,
    Func<WorldTile, bool> change)
{
    internal readonly string Name = name;
    internal readonly SpellEventKind Result = result;
    internal readonly Func<WorldSpellCast, WorldTile, bool> Accepts = accepts;
    internal readonly Func<WorldTile, bool> Change = change;

    /// <summary>只报告本操作能消除的危险，火焰和焦痕在同一格也分别计算。</summary>
    internal Func<WorldTile, float> Relief { get; private set; }

    /// <summary>工程要求能完整预估作用区。混合后招、额外作用和多落点需另有足迹预估才可受理。</summary>
    internal static TileOperationV4 ProjectFor(string id)
    {
        var recipe = SpellV4Catalog.RecipeFor(id);
        if (recipe?.TerrainOperation == null || recipe.Count != 1 || recipe.Arrangement != null ||
            recipe.Source != null || recipe.Effects.Count != 1 || recipe.PublicDecorations.Count != 0 ||
            !string.IsNullOrEmpty(SpellV4Creations.DesignOf(id)?.Follow)) return null;
        return TryProjectOperation(recipe.TerrainOperation, out var operation) ? operation : null;
    }

    /// <summary>规划和存档恢复共用相同的地块操作资格。</summary>
    internal static bool TryProjectOperation(string id, out TileOperationV4 operation) =>
        All.TryGetValue(id, out operation) && operation.Relief != null;

    internal static readonly TileOperationV4 Restore = new("restore", SpellEventKind.TileChanged,
        (world, tile) => WorldInfluence.CanRepair(tile), WorldInfluence.Repair)
        { Relief = static tile => WorldInfluence.CanRepair(tile) ? 6f : 0f };
    internal static readonly TileOperationV4 Clean = new("clean", SpellEventKind.TileChanged,
        (world, tile) => CleanEarthCast.CanCleanTile(tile, world.Order.WorldScope), tile =>
        {
            tile.removeBurn();
            return tile.burned_stages == 0;
        }) { Relief = static tile => CleanEarthCast.CanCleanTile(tile, null) ? 3f : 0f };
    internal static readonly TileOperationV4 Extinguish = new("extinguish", SpellEventKind.Extinguished,
        (world, tile) => SmotherTileCast.CanExtinguishTile(tile, world.Order.WorldScope), tile =>
        {
            int originalScorch = tile.burned_stages;
            WorldInfluence.Quench(tile);
            tile.stopFire();
            if (tile.burned_stages != originalScorch) tile.setBurnedStage(originalScorch);
            return !tile.isOnFire() && tile.burned_stages == originalScorch;
        }) { Relief = static tile => SmotherTileCast.CanExtinguishTile(tile, null) ? 8f : 0f };
    internal static readonly TileOperationV4 Loam = new("loam", SpellEventKind.TileChanged,
        (world, tile) => LoamPressCast.CanPress(tile, world.Order.WorldScope), tile =>
        {
            MapAction.terraformMain(tile, TileLibrary.soil_low, TerraformLibrary.nothing);
            return tile.main_type == TileLibrary.soil_low && tile.top_type == null && tile.Type == TileLibrary.soil_low;
        });
    internal static readonly TileOperationV4 Grass = new("grass", SpellEventKind.TileChanged,
        (world, tile) => LeafCoverCast.CanCover(tile, world.Order.WorldScope), tile =>
        {
            MapAction.terraformTile(tile, null, TopTileLibrary.grass_low, TerraformLibrary.nothing);
            return tile.main_type == TileLibrary.soil_low && tile.top_type == TopTileLibrary.grass_low &&
                tile.Type == TopTileLibrary.grass_low;
        });
    internal static readonly TileOperationV4 Ignite = new("ignite", SpellEventKind.Ignited,
        (world, tile) => KindleSparkCast.CanReceiveSpark(tile, world.Order.WorldScope),
        tile => WorldInfluence.Ignite(tile, World.world.getCurWorldTime()));
    internal static readonly TileOperationV4 Frost = new("frost", SpellEventKind.TileChanged,
        (world, tile) => FrostSoilCast.CanFreezeTile(tile, world.Order.WorldScope), tile =>
        {
            TileType main = tile.main_type;
            TopTileType top = tile.top_type, expected = FrostSoilCast.FreezeSurface(tile);
            return expected != null && tile.freeze() && tile.main_type == main && tile.top_type == top &&
                tile.isTemporaryFrozen() && tile.Type == expected;
        });
    internal static readonly TileOperationV4 Thaw = new("thaw", SpellEventKind.TileChanged,
        (world, tile) => ThawTileCast.CanThawTile(tile, world.Order.WorldScope), tile =>
        {
            TileType main = tile.main_type;
            TopTileType top = tile.top_type;
            tile.unfreeze(tile.health);
            return !tile.isFrozen() && tile.main_type == main && tile.top_type == top &&
                tile.Type == (top ?? (TileTypeBase)main);
        }) { Relief = static tile => ThawTileCast.CanThawTile(tile, null) && tile.isTemporaryFrozen() ? 2f : 0f };
    internal static readonly TileOperationV4 CoolLava = new("cool_lava", SpellEventKind.TileChanged,
        (world, tile) => ChillLavaCast.CanCoolTile(tile, world.Order.WorldScope), tile =>
        {
            TileTypeBase before = tile.Type;
            TileType expected = string.IsNullOrEmpty(before.lava_decrease) ? before.increase_to :
                AssetManager.tiles.get(before.lava_decrease);
            LavaHelper.coolDownLava(tile);
            return tile.Type != before && tile.Type == expected;
        });
    internal static readonly TileOperationV4 Level = new("level", SpellEventKind.TileChanged,
        (world, tile) => PlaneSlopeCast.CanLower(tile, world.Order.WorldScope), tile =>
        {
            MapAction.decreaseTile(tile, pDamage: true, TerraformLibrary.nothing);
            return tile.main_type == TileLibrary.hills && tile.Type == TileLibrary.hills && tile.top_type == null;
        });
    internal static readonly TileOperationV4 Dry = new("dry_shore", SpellEventKind.TileChanged,
        (world, tile) => DryShoreCast.CanTarget(world.Caster, TileWorkV4.TileOrder(world, tile)), tile =>
        {
            MapAction.increaseTile(tile, true, "nothing");
            return DryShoreCast.IsBareSand(tile);
        });
    private static readonly TileOperationV4 Wet = new("wet", SpellEventKind.TileChanged,
        (_, tile) => GroundCoverageV4.OpenGround(tile), tile => WetSurface.Mark(World.world, tile));

    private static readonly Dictionary<string, TileOperationV4> All = new(StringComparer.Ordinal)
    {
        [Restore.Name] = Restore, [Clean.Name] = Clean, [Extinguish.Name] = Extinguish, [Loam.Name] = Loam, [Grass.Name] = Grass,
        [Ignite.Name] = Ignite, [Frost.Name] = Frost, [Thaw.Name] = Thaw, [CoolLava.Name] = CoolLava,
        [Level.Name] = Level, [Dry.Name] = Dry, [Wet.Name] = Wet,
    };

    internal static TileOperationV4 Get(string name) => name != null && All.TryGetValue(name, out TileOperationV4 value)
        ? value : throw new ArgumentException($"未找到地块操作「{name}」");

    internal bool TryApply(WorldSpellCast world, WorldTile tile, out SpellTileChange changed)
    {
        changed = default;
        if (tile == null || !world.Allows(GroundCoverageV4.Centre(tile)) || !Accepts(world, tile)) return false;
        if (world.Order.WorldScope?.AllowsChange?.Invoke(Name, tile) == false) return false;
        string before = Name == "wet" ? "dry" : Snapshot(tile);
        if (!Change(tile)) return false;
        string after = Name == "wet" ? "wet" : Snapshot(tile);
        if (before == after) return false;
        changed = new SpellTileChange(tile.tile_id, GroundCoverageV4.Centre(tile), Name, before, after);
        if (Name == "wet") world.Visuals.PaintWetSurface(changed.Point, WetSurface.Duration);
        return true;
    }

    private static string Snapshot(WorldTile tile) =>
        $"{tile.main_type?.id}/{tile.top_type?.id}/{tile.Type?.id}/{tile.isOnFire() || WorldInfluence.Burning(tile)}/{tile.burned_stages}/{tile.isFrozen()}";
}

internal static class WetSurface
{
    internal const float Duration = 4f;
    private sealed class MapSurface
    {
        internal readonly Dictionary<long, double> Until = new();
        internal readonly Queue<(long Id, double At)> Expirations = new();
    }

    private static ConditionalWeakTable<MapBox, MapSurface> surfaces = new();

    internal static void Clear() => surfaces = new();

    internal static bool Mark(MapBox map, WorldTile tile)
    {
        var surface = surfaces.GetOrCreateValue(map);
        double now = map.getCurWorldTime();
        while (surface.Expirations.Count > 0 && surface.Expirations.Peek().At <= now)
        {
            var expired = surface.Expirations.Dequeue();
            if (surface.Until.TryGetValue(expired.Id, out double time) && time == expired.At) surface.Until.Remove(expired.Id);
        }
        if (surface.Until.ContainsKey(tile.tile_id)) return false;
        double expires = now + Duration;
        surface.Until.Add(tile.tile_id, expires);
        surface.Expirations.Enqueue((tile.tile_id, expires));
        return true;
    }

    internal static bool Remove(MapBox map, WorldTile tile) => surfaces.TryGetValue(map, out var surface) && surface.Until.Remove(tile.tile_id);

    internal static bool Contains(MapBox map, WorldTile tile) => tile != null &&
        surfaces.TryGetValue(map, out MapSurface surface) && surface.Until.TryGetValue(tile.tile_id, out double until) &&
        until > map.getCurWorldTime();
}
