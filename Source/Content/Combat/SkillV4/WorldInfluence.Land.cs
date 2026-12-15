using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Persistence;
using Friflo.Engine.ECS.Systems;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>按模拟时钟推进，最后一招收势后仍能自然散去。</summary>
internal sealed class SurfaceSystem : BaseSystem
{
    protected override void OnUpdateGroup() => WorldInfluence.Advance(World.world.getCurWorldTime());
}

public static partial class WorldInfluence
{
    /// <summary>按格记录战前与最后一次破坏后的地貌，人工干预后丢弃旧目标。</summary>
    private sealed class Scar
    {
        public int X, Y, Depth;
        public string Main, Top, Damaged, Cover;
        public double Time;
        public bool Matches(WorldTile tile) => tile?.main_type?.id == Damaged && tile?.top_type?.id == Cover;
    }

    private sealed class Archive
    {
        public WorldImpactRules Rules;
        public List<Scar> Land = new();
    }

    private static readonly Dictionary<WorldTile, Scar> land = new();
    private static readonly Queue<WorldTile> survey = new();
    private static readonly Dictionary<WorldTile, double> burning = new();
    private static readonly List<WorldTile> cold = new();
    private static double next;
    private static bool restored;
    public static int Pending => land.Count;
    public static int Flames => burning.Count;
    public static bool Burning(WorldTile tile) => tile != null && burning.ContainsKey(tile);
    internal static bool Quench(WorldTile tile) => burning.Remove(tile);

    private static Archive Capture(MapBox map)
    {
        var result = new Archive { Rules = Rules };
        foreach (var pair in land)
            if (pair.Value.Matches(pair.Key) && !pair.Key.hasBuilding()) result.Land.Add(pair.Value);
        return result;
    }

    private static void Restore(MapBox map, Archive archive)
    {
        restored = true;
        Rules = archive.Rules;
        land.Clear();
        survey.Clear();
        foreach (var scar in archive.Land)
        {
            var tile = map.GetTile(scar.X, scar.Y);
            if (tile == null || !scar.Matches(tile) || land.ContainsKey(tile)) continue;
            land.Add(tile, scar);
            survey.Enqueue(tile);
        }
    }

    private static void Clear()
    {
        land.Clear();
        survey.Clear();
        burning.Clear();
        cold.Clear();
        SurfaceAftermath.Clear();
        next = 0;
        Contacts = Changed = Broken = Repaired = 0;
        restored = false;
        Select(2);
    }

    /// <summary>按原版地形阶梯改变一层，保留群系在目标高度可用的原生表层。</summary>
    private static bool Break(WorldTile tile, float power, double now)
    {
        if (!Allows(WorldImpact.Relief) || WorldLawLibrary.world_law_gaias_covenant.isEnabled() || tile.hasBuilding() ||
            tile.Type.lava || tile.isFrozen() || tile.isOnFire() || tile.top_type?.wall == true ||
            tile.main_type == TileLibrary.mountains && !Allows(WorldImpact.Mountains)) return false;
        var main = tile.main_type;
        var target = main.decrease_to;
        if (main.ocean && Allows(WorldImpact.Fill)) target = main.increase_to;
        if (power > 3.5f && Allows(WorldImpact.Lava) && !main.ocean && Allows(WorldImpact.Biomes)) target = TileLibrary.lava0;
        if (target == null || target == main || target.ocean && !main.ocean && !Allows(WorldImpact.Coast) ||
            main.ocean && (!Allows(WorldImpact.Fill) || target.ocean)) return false;
        if (land.TryGetValue(tile, out var scar) && (!scar.Matches(tile) || scar.Depth >= Rules.Levels || now - scar.Time < .8)) return false;
        var biome = tile.getBiome();
        TopTileType top = tile.top_type == null || biome == null ? null : target.rank_type switch
        {
            TileRank.Low when !string.IsNullOrEmpty(biome.tile_low) => biome.getTileLow(),
            TileRank.High when !string.IsNullOrEmpty(biome.tile_high) => biome.getTileHigh(),
            _ => null
        };
        if (tile.top_type != null && top == null && !tile.Type.road && !Allows(WorldImpact.Biomes)) return false;
        if (tile.Type.road && !Allows(WorldImpact.Roads)) return false;
        var original = tile.top_type;
        MapAction.terraformTile(tile, target, top, TerraformLibrary.nothing);
        if (tile.main_type == main && tile.top_type == original) return false;
        if (scar == null)
        {
            land.Add(tile, scar = new Scar { X = tile.x, Y = tile.y, Main = main.id, Top = original?.id });
            survey.Enqueue(tile);
        }
        scar.Damaged = tile.main_type.id;
        scar.Cover = tile.top_type?.id;
        scar.Time = now;
        scar.Depth++;
        CollectiveProjects.CityProjectLand.Invalidate(tile.zone);
        Broken++;
        return true;
    }

    /// <summary>只在未被后续施工或自然演变替代的旧战损处提供回填。</summary>
    public static bool CanRepair(WorldTile tile) => tile != null && land.TryGetValue(tile, out var scar) && scar.Matches(tile) &&
        !Protected(tile) && !tile.hasBuilding() && !tile.Type.road && !tile.isOnFire() && !tile.isFrozen() && !Burning(tile);

    internal static bool Repair(WorldTile tile)
    {
        if (!CanRepair(tile)) return false;
        var scar = land[tile];
        var main = AssetManager.tiles.get(scar.Main);
        var top = scar.Top == null ? null : AssetManager.top_tiles.get(scar.Top);
        if (main == null || scar.Top != null && top == null) return false;
        MapAction.terraformTile(tile, main, top, TerraformLibrary.nothing);
        if (tile.main_type != main || tile.top_type != top) return false;
        land.Remove(tile);
        CollectiveProjects.CityProjectLand.Invalidate(tile.zone);
        Repaired++;
        SurfaceAftermath.Record(tile, SpellV4Decorations.Wood, 1f, Vector2.up, false);
        return true;
    }

    /// <summary>局部火只在本格续燃。自然恢复按受损时间和深度分批推进。</summary>
    internal static void Advance(double now)
    {
        SurfaceAftermath.Update(now);
        if (now < next) return;
        next = now + .32;
        foreach (var pair in burning)
        {
            var tile = pair.Key;
            if (pair.Value <= now || tile.isFrozen() || tile.Type.liquid || !tile.Type.burnable || tile.burned_stages == 0 ||
                !Allows(WorldImpact.Surface | WorldImpact.Fire) || WetSurface.Contains(World.world, tile)) cold.Add(tile);
            else if ((tile.data.tile_id + (int)(now * 3)) % 4 == 0)
                SurfaceAftermath.Record(tile, SpellV4Decorations.Fire, .83f, Vector2.up, false);
        }
        foreach (var tile in cold) burning.Remove(tile);
        cold.Clear();
        int count = Min(survey.Count, 24);
        for (int i = 0; i < count; i++)
        {
            var tile = survey.Dequeue();
            if (!land.TryGetValue(tile, out var scar)) continue;
            if (!scar.Matches(tile) || tile.hasBuilding()) { land.Remove(tile); continue; }
            // 给本地的常规工程至少一个完整规划周期。野外以错开的节奏恢复。
            float delay = tile.zone.city != null ? (float)TimeScales.SecPerMonth * 2 : 48f;
            if (Allows(WorldImpact.Recover) && (now - scar.Time) * Rules.Recovery > delay * scar.Depth + tile.data.tile_id % 19 && Repair(tile)) continue;
            survey.Enqueue(tile);
        }
    }
}
