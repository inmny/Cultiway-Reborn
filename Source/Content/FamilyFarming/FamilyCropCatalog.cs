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
        Register("wheat", FamilyFarmService.RawGrainId, false, null);
        Register("desert_berries", "desert_berries", false, BiomeTag.Desert,
            "#82be3f", "#82be3f", "#579932", "#579932", "#f7ae18");
        Register("snow_cucumbers", "snow_cucumbers", false, BiomeTag.Permafrost,
            "#9cddba", "#54b79a", "#27877a", "#54b79a", "#aadeff");
        Register("evil_beets", "evil_beets", false, BiomeTag.Corrupted,
            "#ce42bd", "#91298c", "#579932", "#5e275f", "#ce42bd");
        Register("peppers", "peppers", false, BiomeTag.Infernal,
            "#95dc69", "#41b85a", "#228553", "#41b85a", "#e53125");
        Register("mushrooms", "mushrooms", false, BiomeTag.Mushroom,
            "#dfbba5", "#d83d53", "#d83d53", "#ff6254", "#d83d53");
        Register("herbs", "herbs", true, BiomeTag.Green,
            "#82be3f", "#95dc69", "#41b85a", "#95dc69", "#82be3f");
        Register("bananas", "bananas", true, BiomeTag.Jungle,
            "#82be3f", "#82be3f", "#579932", "#bde455", "#f7ae18");
        Register("coconut", "coconut", true, BiomeTag.Sand,
            "#82be3f", "#579932", "#82be3f", "#579932", "#a96732");
        Register("lemons", "lemons", true, BiomeTag.Lemon,
            "#bde455", "#82be3f", "#579932", "#82be3f", "#ffe44b");
        Register("candy", "candy", true, BiomeTag.Candy,
            "#fc8ce1", "#ce42bd", "#fc8ce1", "#fe59aa", "#fe59aa");

        // 这些作物是在原版图集链接完成后才加入的，重新按当前设置补一次图集引用。
        // 这样读档或切换贴图设置后也不会留下空的 atlas_asset。
        AssetManager.buildings.checkAtlasLink(true);
    }

    /// <summary>保留小麦的生长和收获流程，为每种新作物绑定自己的贴图目录和小地图颜色。</summary>
    /// <param name="resourceId">作物编号，也是贴图目录名。</param>
    /// <param name="outputId">收获资源编号。</param>
    /// <param name="wildOnly">是否只允许野外采集。</param>
    /// <param name="requiredBiome">允许播种的群系。</param>
    /// <param name="stageColors">各阶段的远景颜色，原版小麦不传。</param>
    private static void Register(string resourceId, string outputId, bool wildOnly,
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
            asset.get_map_icon_color = building => colors[Math.Clamp(building.animData_index, 0, colors.Length - 1)];
            asset.has_get_map_icon_color = true;
            // 作物在原版建立图集之后登记，仍使用小麦所在的植物图集。
            asset.atlas_id = wheat.atlas_id;
            asset.atlas_id_fallback_when_not_wobbly = wheat.atlas_id_fallback_when_not_wobbly;
            asset.atlas_asset = wheat.atlas_asset;
        }
        asset.type = "type_crops";
        asset.wheat = true;
        asset.gatherable = false;
        // 克隆可能共用原型的产物列表，直接给新资产分配独立的列表。
        asset.addResource(outputId, asset == wheat ? FamilyFarmService.BundleSize : 1, pNewList: true);
        definitions.Add(new Definition { BuildingId = buildingId, ResourceId = outputId,
            WildOnly = wildOnly, RequiredBiome = requiredBiome });
        resources.Add(outputId);
    }

    /// <summary>原粮只按原粮政策加工，其他品种保留实际收获的资源。</summary>
    /// <param name="crop">还未移除的田间作物。</param>
    internal static string Product(Building crop)
    {
        foreach (var entry in definitions)
            if (entry.BuildingId == crop?.asset.id) return entry.ResourceId;
        return null;
    }

    /// <summary>按地块与播种月份轮换，现场和月结使用相同的选择。只在播种时读取地表。</summary>
    /// <param name="tile">已核实的农田。</param><param name="month">本次交工的月份。</param>
    internal static unsafe string SelectBuilding(WorldTile tile, int month)
    {
        // 使用原生地表。地表已被改造时才向周边找最近有群系的一圈。
        if (((tile.tile_id + month) & 1) != 0) return "wheat";
        int* counts = stackalloc int[definitions.Count];
        for (int radius = 0; radius <= 8; radius++)
        {
            int candidates = 0;
            for (int i = 0; i < definitions.Count; i++) counts[i] = 0;
            for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;
                var cell = radius == 0 ? tile : World.world.GetTile(tile.x + dx, tile.y + dy);
                var surface = cell?.main_type?.is_biome == true ? cell.main_type : cell?.Type;
                if (surface?.is_biome != true) continue;
                candidates++;
                for (int i = 0; i < definitions.Count; i++)
                {
                    var entry = definitions[i];
                    if (!entry.WildOnly && entry.RequiredBiome is { } tag && surface.biome_tags?.Contains(tag) == true)
                        counts[i]++;
                }
            }
            if (candidates == 0) continue;
            for (int i = 0; i < definitions.Count; i++)
                if (counts[i] * 2 > candidates) return definitions[i].BuildingId;
            break;
        }
        return "wheat";
    }

    internal static string CarriedResource(Actor actor)
    {
        if (actor?.inventory == null || !actor.inventory.hasResources()) return null;
        if (actor.inventory.getResource(FamilyFarmService.RawGrainId) > 0) return FamilyFarmService.RawGrainId;
        if (actor.inventory.getResource("wheat") > 0) return "wheat";
        foreach (var resource in resources)
            if (resource != FamilyFarmService.RawGrainId && actor.inventory.getResource(resource) > 0) return resource;
        return null;
    }

    internal static bool IsFarmResource(string resourceId) =>
        resourceId == FamilyFarmService.RawGrainId || resourceId == "wheat" || resources.Contains(resourceId);
}
