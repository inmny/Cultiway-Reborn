using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV4;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal enum TileCoverage { Point, Volume, Circle, Ring, Strip, Swept, Edge }

internal sealed class TileOperationV4(string name, SpellEventKind result, Func<WorldSpellCast, WorldTile, bool> accepts,
    Func<WorldTile, bool> change)
{
    internal readonly string Name = name;
    internal readonly SpellEventKind Result = result;
    internal readonly Func<WorldSpellCast, WorldTile, bool> Accepts = accepts;
    internal readonly Func<WorldTile, bool> Change = change;

    internal static readonly TileOperationV4 Clean = new("clean", SpellEventKind.TileChanged,
        (world, tile) => CleanEarthCast.CanCleanTile(tile, world.Order.WorldScope), tile =>
        {
            tile.removeBurn();
            return tile.burned_stages == 0;
        });
    internal static readonly TileOperationV4 Extinguish = new("extinguish", SpellEventKind.Extinguished,
        (world, tile) => SmotherTileCast.CanExtinguishTile(tile, world.Order.WorldScope), tile =>
        {
            int originalScorch = tile.burned_stages;
            tile.stopFire();
            if (tile.burned_stages != originalScorch) tile.setBurnedStage(originalScorch);
            return !tile.isOnFire() && tile.burned_stages == originalScorch;
        });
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
        tile => tile.startFire(pForce: false) && tile.isOnFire());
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
        });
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
        (_, tile) => DistrictSpellCast.OpenGround(tile), tile => WetSurface.Mark(World.world, tile));

    private static readonly Dictionary<string, TileOperationV4> All = new(StringComparer.Ordinal)
    {
        [Clean.Name] = Clean, [Extinguish.Name] = Extinguish, [Loam.Name] = Loam, [Grass.Name] = Grass,
        [Ignite.Name] = Ignite, [Frost.Name] = Frost, [Thaw.Name] = Thaw, [CoolLava.Name] = CoolLava,
        [Level.Name] = Level, [Dry.Name] = Dry, [Wet.Name] = Wet,
    };

    internal static TileOperationV4 Get(string name) => name != null && All.TryGetValue(name, out TileOperationV4 value)
        ? value : throw new ArgumentException($"未找到地块操作「{name}」");

    internal bool TryApply(WorldSpellCast world, WorldTile tile, out SpellTileChange changed)
    {
        changed = default;
        if (tile == null || !world.Allows(GroundCoverageV4.Centre(tile)) || !Accepts(world, tile)) return false;
        string before = Name == "wet" ? "dry" : Snapshot(tile);
        if (!Change(tile)) return false;
        string after = Name == "wet" ? "wet" : Snapshot(tile);
        if (before == after) return false;
        changed = new SpellTileChange(tile.tile_id, GroundCoverageV4.Centre(tile), Name, before, after);
        if (Name == "wet") world.Visuals.PaintWetSurface(changed.Point, WetSurface.Duration);
        return true;
    }

    private static string Snapshot(WorldTile tile) =>
        $"{tile.main_type?.id}/{tile.top_type?.id}/{tile.Type?.id}/{tile.isOnFire()}/{tile.burned_stages}/{tile.isFrozen()}";
}

internal sealed class TileEffectV4
{
    public string Operation { get; set; }
    public SpellEventKind On { get; set; }
    public TileCoverage Coverage { get; set; }
    public float Radius { get; set; } = 2f;
    public float Length { get; set; } = 5f;
    public bool Clip { get; set; }
    public SpellRepeat Repeat { get; set; } = SpellRepeat.EveryEvent;
    public int CellsPerBeat { get; set; }
    public float BeatInterval { get; set; } = .12f;

    internal SpellAffix Build()
    {
        TileOperationV4 operation = TileOperationV4.Get(Operation);
        if (!(Radius > 0f && Radius < float.PositiveInfinity && Length > 0f && Length < float.PositiveInfinity))
            throw new ArgumentException("地块范围尺寸无效");
        if (CellsPerBeat < 0 || !(BeatInterval > 0f && BeatInterval < float.PositiveInfinity))
            throw new ArgumentException("地块分拍数量或间隔无效");
        if (Coverage == TileCoverage.Swept && On != SpellEventKind.Travelled)
            throw new ArgumentException("沿路选格需要实际行进事件");
        return new SpellAffix { AddEffects = [new(On, effect => Apply(effect, operation), Repeat,
            emits: operation.Result | SpellEventKind.TileBatch)] };
    }

    private void Apply(SpellEffectContext effect, TileOperationV4 operation)
    {
        var world = (WorldSpellCast)effect.World;
        Vector2 direction = effect.Result.DirectionOr(effect.Part.Frame.Forward);
        IEnumerable<WorldTile> selected = Select(world, effect, direction);
        if (CellsPerBeat == 0)
        {
            ApplyBeat(effect, operation, direction, selected);
            return;
        }

        WorldTile[] cells = selected.Where(tile => tile != null)
            .OrderBy(tile => Vector2.Dot(GroundCoverageV4.Centre(tile), direction)).ToArray();
        int next = 0;
        Beat(effect);

        void Beat(SpellEffectContext current)
        {
            int count = Math.Min(CellsPerBeat, cells.Length - next);
            ApplyBeat(current, operation, direction, new ArraySegment<WorldTile>(cells, next, count));
            next += count;
            if (next < cells.Length) current.Delay(BeatInterval, Beat);
        }
    }

    private static void ApplyBeat(SpellEffectContext effect, TileOperationV4 operation, Vector2 direction,
        IEnumerable<WorldTile> selected)
    {
        var world = (WorldSpellCast)effect.World;
        var changed = new List<SpellTileChange>();
        Vector3 leading = default;
        float farthest = float.NegativeInfinity;
        foreach (WorldTile tile in selected)
        {
            if (!operation.TryApply(world, tile, out SpellTileChange result)) continue;
            changed.Add(result);
            effect.Emit(new SpellEvent(operation.Result, result.Point, result.TileId, 1f,
                direction, SpellSubject.Tile, tiles: new[] { result }));
            float ahead = Vector2.Dot(result.Point, direction);
            if (ahead <= farthest) continue;
            farthest = ahead;
            leading = result.Point;
        }
        if (changed.Count != 0)
            effect.Emit(new SpellEvent(SpellEventKind.TileBatch, leading, amount: changed.Count,
                direction: direction, tiles: changed.AsReadOnly()));
    }

    private IEnumerable<WorldTile> Select(WorldSpellCast world, SpellEffectContext effect, Vector2 direction)
    {
        Vector3 point = (Vector2)effect.Result.Point;
        if (Coverage == TileCoverage.Point)
        {
            yield return GroundCoverageV4.At(point);
            yield break;
        }
        if (Coverage == TileCoverage.Swept)
        {
            if (effect.Result.From is not { } from || Mathf.Min(from.z, effect.Result.Point.z) > .25f) yield break;
            var seen = new HashSet<long>();
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, point) * 3f));
            for (int index = 0; index <= steps; index++)
            {
                WorldTile tile = GroundCoverageV4.At(Vector2.Lerp(from, point, index / (float)steps));
                if (tile != null && seen.Add(tile.tile_id)) yield return tile;
            }
            yield break;
        }
        float radius = Radius * WorldSpellEffects.GroundScale(effect.Part.Frame.Size);
        var volume = Coverage == TileCoverage.Volume ? effect.Part.Volume :
            new SpellVolume(point, new Vector3(radius,
                    Coverage == TileCoverage.Strip ? Length * .5f * effect.Part.Frame.Size.y : radius, .04f),
                direction, Coverage != TileCoverage.Strip);
        float inner = Coverage == TileCoverage.Ring ? radius * .55f : 0f;
        foreach (WorldTile tile in GroundCoverageV4.Cells(world, volume, inner, Clip))
        {
            if (Coverage == TileCoverage.Edge && Inside(Vector2.left) && Inside(Vector2.right) &&
                Inside(Vector2.up) && Inside(Vector2.down)) continue;
            yield return tile;

            bool Inside(Vector2 offset) => GroundCoverageV4.Contains(volume, GroundCoverageV4.Centre(tile) + (Vector3)offset, inner);
        }
    }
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
            surface.Until.Remove(surface.Expirations.Dequeue().Id);
        if (surface.Until.ContainsKey(tile.tile_id)) return false;
        double expires = now + Duration;
        surface.Until.Add(tile.tile_id, expires);
        surface.Expirations.Enqueue((tile.tile_id, expires));
        return true;
    }

    internal static bool Contains(MapBox map, WorldTile tile) => tile != null &&
        surfaces.TryGetValue(map, out MapSurface surface) && surface.Until.TryGetValue(tile.tile_id, out double until) &&
        until > map.getCurWorldTime();
}
