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

    /// <summary>登记作物。小麦保留原图，其他作物的远景颜色依次对应五张生长贴图。</summary>
    internal static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        Register("wheat", FamilyFarmService.RawGrainId, "wheat", false, null);
        Register("desert_berries", "desert_berries", "desert_plant", false, BiomeTag.Desert,
            "#82be3f", "#82be3f", "#579932", "#579932", "#f7ae18");
        Register("snow_cucumbers", "snow_cucumbers", "snow_plant", false, BiomeTag.Permafrost,
            "#9cddba", "#54b79a", "#27877a", "#54b79a", "#aadeff");
        Register("evil_beets", "evil_beets", "corrupted_plant", false, BiomeTag.Corrupted,
            "#ce42bd", "#91298c", "#579932", "#5e275f", "#ce42bd");
        Register("peppers", "peppers", "flame_flower", false, BiomeTag.Infernal,
            "#95dc69", "#41b85a", "#228553", "#41b85a", "#e53125");
        Register("mushrooms", "mushrooms", "mushroom_red", false, BiomeTag.Mushroom,
            "#dfbba5", "#d83d53", "#d83d53", "#ff6254", "#d83d53");
        Register("herbs", "herbs", "$flora_small$", true, BiomeTag.Green,
            "#82be3f", "#95dc69", "#41b85a", "#95dc69", "#82be3f");
        Register("bananas", "bananas", "jungle_tree", true, BiomeTag.Jungle,
            "#82be3f", "#82be3f", "#579932", "#bde455", "#f7ae18");
        Register("coconut", "coconut", "palm_tree", true, BiomeTag.Sand,
            "#82be3f", "#579932", "#82be3f", "#579932", "#a96732");
        Register("lemons", "lemons", "lemon_tree", true, BiomeTag.Lemon,
            "#bde455", "#82be3f", "#579932", "#82be3f", "#ffe44b");
        Register("candy", "candy", "candy_plant", true, BiomeTag.Candy,
            "#fc8ce1", "#ce42bd", "#fc8ce1", "#fe59aa", "#fe59aa");

        // 这些作物是在原版图集链接完成后才加入的，重新按当前设置补一次图集引用。
        // 这样读档或切换贴图设置后也不会留下空的 atlas_asset。
        AssetManager.buildings.checkAtlasLink(true);
    }

    /// <summary>保留小麦的生长和收获流程，为每种新作物绑定自己的贴图目录和小地图颜色。</summary>
    /// <param name="resourceId">作物编号，也是贴图目录名。</param>
    /// <param name="outputId">收获资源编号。</param>
    /// <param name="sourceId">原版植物编号。</param>
    /// <param name="wildOnly">是否只允许野外采集。</param>
    /// <param name="requiredBiome">允许播种的群系。</param>
    /// <param name="stageColors">各阶段的远景颜色，原版小麦不传。</param>
    private static void Register(string resourceId, string outputId, string sourceId, bool wildOnly,
        BiomeTag? requiredBiome, params string[] stageColors)
    {
        var wheat = AssetManager.buildings.get("wheat");
        if (wheat == null || outputId != FamilyFarmService.RawGrainId && AssetManager.resources.get(outputId) == null) return;
        string buildingId = resourceId == "wheat" ? "wheat" : $"Cultiway.Crop.{resourceId}";
        var asset = AssetManager.buildings.get(buildingId);
        if (asset == null) asset = AssetManager.buildings.clone(buildingId, "wheat");
        if (asset != wheat)
        {
            // 原版按 main_0 至 main_4 建立生长阶段，mini_0 的绿色像素按同一阶段着色。
            asset.sprite_path = $"buildings/crops/{resourceId}";
            var colors = stageColors.Select(hex => (UnityEngine.Color32)Toolbox.makeColor(hex)).ToArray();
            asset.get_map_icon_color = building => colors[building.animData_index];
            asset.has_get_map_icon_color = true;
            // 作物在原版建立图集之后登记，仍使用小麦所在的植物图集。
            asset.atlas_id = wheat.atlas_id;
            asset.atlas_id_fallback_when_not_wobbly = wheat.atlas_id_fallback_when_not_wobbly;
            asset.atlas_asset = wheat.atlas_asset;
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
