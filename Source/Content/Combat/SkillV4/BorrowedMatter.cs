using Cultiway.Content.Skills;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>按主材质查找当地真实可借的材料。筛选和出手复查都不改变环境。</summary>
internal static class BorrowedMatter
{
    /// <summary>创法时只检查有没有可辨认的材料来源，不要求附近已有该材料。</summary>
    /// <param name="material">配方的主材质。</param>
    internal static bool Supports(string material) => material is
        Water or Ice or Fire or Lightning or Wood or Earth or Metal or Poison or Wind or Yin or Yang or Chaos;

    /// <summary>判断这一格现在能否借势。</summary>
    /// <param name="tile">当前世界的候选地格。</param>
    /// <param name="material">配方的主材质。</param>
    internal static bool Matches(WorldTile tile, string material) => Medium(tile, material) != null;

    /// <summary>返回实际借到的材质。冰优先借冰，借水时仍返回水。无可借材料时返回空引用。</summary>
    /// <param name="tile">当前世界的候选地格。</param>
    /// <param name="material">配方的主材质。</param>
    internal static string Medium(WorldTile tile, string material)
    {
        if (tile?.data == null || tile.Type == null || !Supports(material) ||
            World.world?.GetTile(tile.pos.x, tile.pos.y) != tile) return null;

        // 先认同材质，再考虑可供冰、雷借用的液态水。
        bool available = material switch
        {
            Water => HasWater(tile),
            Ice => tile.Type is { ocean: true, lava: false } && tile.isFrozen() ||
                   WorldMaterialService.HasGroundMatter(tile.pos, Water, "solid") ||
                   WorldMaterialService.HasGroundMatter(tile.pos, Ice),
            Fire => tile.isOnFire() || tile.building is { } burning && burning.isUsable() && burning.hasStatus("burning") ||
                    WorldMaterialService.HasGroundMatter(tile.pos, Fire),
            Wood => tile.building is { asset.flora_type: FloraType.Tree } tree && tree.isUsable() ||
                    WorldMaterialService.HasGroundMatter(tile.pos, Wood),
            Earth => Soil(tile.main_type) ||
                     WorldMaterialService.HasGroundMatter(tile.pos, Earth),
            Metal => tile.building is { } mine && mine.isUsable() && HasMetalOre(mine.asset) || WorldMaterialService.HasGroundMatter(tile.pos, "iron") ||
                     WorldMaterialService.HasGroundMatter(tile.pos, "gold"),
            Chaos => WorldMaterialService.HasGroundMatter(tile.pos, "entropy"),
            _ => WorldMaterialService.HasGroundMatter(tile.pos, material),
        };
        if (available) return material;

        // 湿痕只能助雷，不能凭它取水或结冰。
        if (material == Lightning)
        {
            bool wet = GroundCoverageV4.OpenGround(tile) && !tile.isFrozen() && WetSurface.Contains(World.world, tile);
            return wet || HasWater(tile, SpellMaterialEffects.ConductingDepth) ? Water : null;
        }
        return material == Ice && HasWater(tile) ? Water : null;
    }

    /// <summary>按当前场地的原生地形和在场建筑采样。演武只认自己备好的材料，不借主图同坐标的物件。</summary>
    internal static string Medium(SubWorldCombat scene, Vector2Int cell, string material)
    {
        if (!scene.Grid.Contains(cell.x, cell.y) || scene.Wall(cell)) return null;
        int slot = scene.Grid.GetIndex(cell.x, cell.y);
        if (scene.Materials.TryGetValue(slot, out var held) && held == material) return held;
        if (scene.Runtime == null || scene.Grid.GetTile(slot).AirOnly) return null;

        var type = scene.Grid.GetTerrainType(slot);
        if (material is Water or Ice or Lightning && WorldMaterialService.LiquidWater(type)) return Water;
        if (material == Ice && type.ocean && !type.lava && (type.forever_frozen || type.can_be_unfrozen)) return Ice;
        if (material == Earth && Soil(scene.Grid.GetMainType(slot))) return Earth;
        if (material is not (Wood or Metal) || !scene.Runtime.Buildings.TryGetAtTile(slot, out var entity) ||
            !entity.TryGetComponent(out SubWorldBuilding building)) return null;
        var asset = AssetManager.buildings.get(building.BuildingAssetId);
        return material == Wood ? asset?.flora_type == FloraType.Tree ? Wood : null : HasMetalOre(asset) ? Metal : null;
    }

    private static bool Soil(TileType tile) => tile is { soil: true } or { sand: true } or { rocks: true };

    /// <summary>只借尚未结冰的水面或已经落地的液态水。</summary>
    /// <param name="tile">当前世界的候选地格。</param>
    /// <param name="minimumDepth">雷借水时还要满足导电水深。</param>
    private static bool HasWater(WorldTile tile, float minimumDepth = 0f) => WorldMaterialService.IsNativeWater(tile) ||
        WorldMaterialService.HasGroundMatter(tile.pos, Water, "liquid", minimumDepth);

    /// <summary>按矿物实际产物区分金属矿、骨堆、宝石和普通石块。</summary>
    /// <param name="asset">该格现有的建筑或矿物原型。</param>
    private static bool HasMetalOre(BuildingAsset asset)
    {
        if (asset is not { building_type: BuildingType.Building_Mineral, resources_given: { } resources }) return false;
        foreach (var resource in resources)
            if (resource.amount > 0 && resource.id is "common_metals" or "gold" or "silver" or "mythril" or "adamantine")
                return true;
        return false;
    }
}
