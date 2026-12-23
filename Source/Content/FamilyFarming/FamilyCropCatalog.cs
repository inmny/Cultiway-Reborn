using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Content.FamilyFarming;

/// <summary>家庭农田可用作物的统一登记表。</summary>
internal static class FamilyCropCatalog
{
    internal sealed class Definition
    {
        internal string BuildingId;
        internal string ResourceId;
        internal string SourceBuildingId;
        internal bool WildOnly;
        internal BiomeTag? RequiredBiome;
    }

    private static readonly List<Definition> definitions = new();
    private static readonly HashSet<string> resources = new(StringComparer.Ordinal);
    private static bool initialized;

    /// <summary>登记原版食物植物并创建沿用小麦成长表现的农田资产。</summary>
    internal static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        Register("wheat", FamilyFarmService.RawGrainId, "wheat", false, null);
        Register("desert_berries", "desert_berries", "desert_plant", false, BiomeTag.Desert);
        Register("snow_cucumbers", "snow_cucumbers", "snow_plant", false, BiomeTag.Permafrost);
        Register("evil_beets", "evil_beets", "corrupted_plant", false, BiomeTag.Corrupted);
        Register("peppers", "peppers", "flame_flower", false, BiomeTag.Infernal);
        Register("mushrooms", "mushrooms", "mushroom_red", false, BiomeTag.Mushroom);
        Register("herbs", "herbs", "$flora_small$", true, BiomeTag.Green);
        Register("bananas", "bananas", "jungle_tree", true, BiomeTag.Jungle);
        Register("coconut", "coconut", "palm_tree", true, BiomeTag.Sand);
        Register("lemons", "lemons", "lemon_tree", true, BiomeTag.Lemon);
        Register("candy", "candy", "candy_plant", true, BiomeTag.Candy);

        // 这些作物是在原版图集链接完成后才加入的，重新按当前设置补一次图集引用。
        // 这样读档或切换贴图设置后也不会留下空的 atlas_asset。
        AssetManager.buildings.checkAtlasLink(true);
    }

    private static void Register(string resourceId, string outputId, string sourceId, bool wildOnly,
        BiomeTag? requiredBiome)
    {
        var wheat = AssetManager.buildings.get("wheat");
        if (wheat == null || outputId != FamilyFarmService.RawGrainId && AssetManager.resources.get(outputId) == null) return;
        string buildingId = resourceId == "wheat" ? "wheat" : $"Cultiway.Crop.{resourceId}";
        var asset = AssetManager.buildings.get(buildingId);
        if (asset == null) asset = AssetManager.buildings.clone(buildingId, "wheat");
        // 克隆后资产 id 已经改变，原版会按 id 拼接贴图路径，导致新作物找不到动画帧。
        // 固定沿用小麦的实际贴图路径，确保 Wheat 组件能建立完整生长阶段。
        if (asset != wheat && string.IsNullOrEmpty(asset.sprite_path))
            asset.sprite_path = string.IsNullOrEmpty(wheat.sprite_path) ? wheat.main_path + wheat.id : wheat.sprite_path;
        // 运行时克隆发生在原版 BuildingLibrary.linkAssets 之后，图集链接不会自动补上。
        // 沿用小麦的图集，避免建筑染色阶段因 atlas_asset 为空而报错。
        if (asset != wheat)
        {
            asset.atlas_id = wheat.atlas_id;
            asset.atlas_id_fallback_when_not_wobbly = wheat.atlas_id_fallback_when_not_wobbly;
            asset.atlas_asset = wheat.atlas_asset;
            asset.has_get_map_icon_color = wheat.has_get_map_icon_color;
        }
        asset.type = "type_crops";
        asset.wheat = true;
        asset.gatherable = false;
        asset.resources_given.Clear();
        asset.addResource(outputId, 1, pNewList: true);
        definitions.Add(new Definition { BuildingId = buildingId, ResourceId = outputId,
            SourceBuildingId = sourceId, WildOnly = wildOnly, RequiredBiome = requiredBiome });
        resources.Add(outputId);
    }

    internal static Definition For(Building crop) => crop?.asset == null ? null :
        definitions.FirstOrDefault(d => d.BuildingId == crop.asset.id);

    /// <summary>按时间轮换农田作物，野外专属植物不会自动进入农田。</summary>
    internal static string SelectBuilding(City city, WorldTile tile)
    {
        var options = definitions.Where(d => !d.WildOnly && MatchesBiome(tile, d.RequiredBiome)).ToArray();
        if (options.Length == 0) return "wheat";
        long tick = (long)Math.Floor(World.world.getCurWorldTime() / 8d);
        int index = (int)Math.Abs((city?.id ?? 0) + tick) % options.Length;
        return options[index].BuildingId;
    }

    /// <summary>田地顶层被 field 覆盖后，从最近的原生群系地皮识别其群系。</summary>
    internal static bool MatchesBiome(WorldTile tile, BiomeTag? requiredBiome)
    {
        if (!requiredBiome.HasValue) return true;
        if (tile == null) return false;
        for (int radius = 0; radius <= 8; radius++)
        {
            int candidates = 0, matches = 0;
            for (int y = tile.y - radius; y <= tile.y + radius; y++)
            for (int x = tile.x - radius; x <= tile.x + radius; x++)
            {
                if (Math.Max(Math.Abs(x - tile.x), Math.Abs(y - tile.y)) != radius) continue;
                var candidate = World.world.GetTile(x, y);
                if (candidate?.Type == null || !candidate.Type.is_biome) continue;
                candidates++;
                if (candidate.Type.biome_tags?.Contains(requiredBiome.Value) == true) matches++;
            }
            if (candidates > 0) return matches * 2 > candidates;
        }
        return false;
    }

    internal static string CarriedResource(Actor actor)
    {
        if (actor?.inventory == null) return null;
        if (actor.inventory.getResource(FamilyFarmService.RawGrainId) > 0) return FamilyFarmService.RawGrainId;
        if (actor.inventory.getResource("wheat") > 0) return "wheat";
        foreach (var resource in resources)
            if (resource != FamilyFarmService.RawGrainId && actor.inventory.getResource(resource) > 0) return resource;
        return null;
    }

    internal static bool IsFarmResource(string resourceId) =>
        resourceId == FamilyFarmService.RawGrainId || resourceId == "wheat" || resources.Contains(resourceId);
}
