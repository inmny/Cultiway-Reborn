using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Effects;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>构造法术可执行的原版地块和建筑操作。</summary>
internal static class ConstructionTileActions
{
    /// <summary>登记构造定义使用的地块操作与实际结算方法。</summary>
    internal static void Register()
    {
        ConstructionWorldActions.Register(new ConstructionWorldAction("nature.grow",
            CanGrowNature, ApplyNatureGrowth));
        ConstructionWorldActions.Register(new ConstructionWorldAction(LivingPlantRestoration.ActionId,
            LivingPlantRestoration.CanApply, LivingPlantRestoration.Apply, 0f));
        ConstructionWorldActions.Register(new ConstructionWorldAction(BuildingRestoration.ActionId,
            BuildingRestoration.CanApply, BuildingRestoration.Apply));
        ConstructionWorldActions.Register(new ConstructionWorldAction(TerrainWeathering.WitherAction,
            TerrainWeathering.CanWither, TerrainWeathering.Wither, 0f));
        ConstructionWorldActions.Register(new ConstructionWorldAction(TerrainWeathering.RenewAction,
            TerrainWeathering.CanRenew, TerrainWeathering.Renew, 0f));
        ConstructionWorldActions.Register(new ConstructionWorldAction(TerrainWeathering.StoneAction,
            TerrainWeathering.CanWeatherStone, TerrainWeathering.WeatherStone, 0f));
        ConstructionWorldActions.Register(new ConstructionWorldAction("land.cleanse",
            CanCleanLand, ApplyCleanLand));
        ConstructionWorldActions.Register(new ConstructionWorldAction(CropGrowthPacing.ActionId,
            CropGrowthPacing.CanApply, CropGrowthPacing.Apply, 0f, acceptsProcessTime: true));
        ConstructionWorldActions.Register(new ConstructionWorldAction("crop.mature",
            CanFertilizeCrop, ApplyFertilizeCrop));
        ConstructionWorldActions.Register(new ConstructionWorldAction("terrain.raise",
            CanRaiseTerrain, ApplyRaiseTerrain));
        ConstructionWorldActions.Register(new ConstructionWorldAction("terrain.lower",
            CanLowerTerrain, ApplyLowerTerrain));
        ConstructionWorldActions.Register(new ConstructionWorldAction("water.fill",
            CanFillWater, ApplyFillWater));
        ConstructionWorldActions.Register(new ConstructionWorldAction("weather.rain",
            CanSummonRainCloud,
            context => ConstructedRainClouds.Spawn(context.Tile, context.Duration, context.SourceId,
                context.AbilityId, context.WorldTime), 12f));
        ConstructionWorldActions.Register(new ConstructionWorldAction("water.drain",
            CanDrainWater, ApplyDrainWater));
    }

    /// <summary>道路和建筑不参与永久地形抬升，其他地块必须存在原版上一级地形。</summary>
    private static bool CanRaiseTerrain(WorldTile tile)
    {
        return IsMutableTerrain(tile) && tile.main_type?.increase_to != null;
    }

    /// <summary>道路和建筑不参与永久地形降低，其他地块必须存在原版下一级地形。</summary>
    private static bool CanLowerTerrain(WorldTile tile)
    {
        return IsMutableTerrain(tile) && tile.main_type?.decrease_to != null;
    }

    /// <summary>把地块抬升一个原版层级，并把原有生物群系映射到新高度的地表。</summary>
    private static SkillEffectResult ApplyRaiseTerrain(WorldTile tile)
    {
        if (tile?.main_type?.increase_to == null) return default;
        TileType targetType = tile.main_type.increase_to;
        ApplyTerrainLevel(tile, targetType);
        return tile.main_type == targetType
            ? new SkillEffectResult(SkillEffectOutcomeFlags.TerrainRaised)
            : default;
    }

    /// <summary>把地块降低一个原版层级，并把原有生物群系映射到新高度的地表。</summary>
    private static SkillEffectResult ApplyLowerTerrain(WorldTile tile)
    {
        if (tile?.main_type?.decrease_to == null) return default;
        TileType targetType = tile.main_type.decrease_to;
        ApplyTerrainLevel(tile, targetType);
        return tile.main_type == targetType
            ? new SkillEffectResult(SkillEffectOutcomeFlags.TerrainLowered)
            : default;
    }

    /// <summary>按照原版地形映射把可蓄水地块填充为海水。</summary>
    private static bool CanFillWater(WorldTile tile)
    {
        return tile != null && !tile.hasBuilding() && !tile.Type.road && tile.Type.can_be_filled_with_ocean;
    }

    /// <summary>执行一次原版填水操作。</summary>
    private static SkillEffectResult ApplyFillWater(WorldTile tile)
    {
        if (tile == null || !tile.Type.can_be_filled_with_ocean) return default;
        MapAction.setOcean(tile);
        return tile.Type.ocean
            ? new SkillEffectResult(SkillEffectOutcomeFlags.WaterFilled)
            : default;
    }

    /// <summary>只允许排除非熔岩的普通海水，并保护其上的建筑。</summary>
    private static bool CanDrainWater(WorldTile tile)
    {
        return tile != null && !tile.hasBuilding() && tile.Type.ocean && !tile.Type.lava;
    }

    /// <summary>通过原版排水入口转换为同层干燥地形。</summary>
    private static SkillEffectResult ApplyDrainWater(WorldTile tile)
    {
        if (tile == null || !tile.Type.ocean || tile.Type.lava) return default;
        MapAction.removeLiquid(tile);
        return !tile.Type.ocean
            ? new SkillEffectResult(SkillEffectOutcomeFlags.WaterDrained)
            : default;
    }

    /// <summary>自然生长只处理无建筑、无道路、非液体且具有生物群系的地块。</summary>
    private static bool CanGrowNature(WorldTile tile)
    {
        return tile != null && !tile.hasBuilding() && !tile.Type.road && !tile.Type.liquid &&
               !tile.Type.lava && tile.getBiome() != null;
    }

    /// <summary>调用原版植被选择器尝试生成当地树木、植物或灌木。</summary>
    private static SkillEffectResult ApplyNatureGrowth(WorldTile tile)
    {
        BiomeAsset biome = tile?.getBiome();
        if (biome == null || tile.hasBuilding()) return default;
        ActionLibrary.growRandomVegetation(tile, biome);
        return tile.hasBuilding()
            ? new SkillEffectResult(SkillEffectOutcomeFlags.FloraCreated)
            : default;
    }

    /// <summary>只要落点存在于当前世界，就允许尝试生成一朵原版雨云。</summary>
    private static bool CanSummonRainCloud(WorldTile tile)
    {
        return tile != null && World.world != null;
    }

    /// <summary>施肥只接受存在且尚未成熟的原版麦田建筑。</summary>
    private static bool CanFertilizeCrop(WorldTile tile)
    {
        Building crop = tile?.building;
        return crop?.asset?.wheat == true && crop.component_wheat != null &&
               !crop.component_wheat.isMaxLevel();
    }

    /// <summary>通过原版麦田组件完成催熟，并以实际成熟状态作为成功依据。</summary>
    private static SkillEffectResult ApplyFertilizeCrop(WorldTile tile)
    {
        Building crop = tile?.building;
        if (crop?.asset?.wheat != true || crop.component_wheat == null ||
            crop.component_wheat.isMaxLevel()) return default;
        crop.component_wheat.growFull();
        // 原版立即成熟只改运行等级；同时写入原版生长进度，重载后才能由原组件继续恢复成熟。
        crop.data.grow_time = Mathf.Max(crop.data.grow_time,
            crop.asset.growth_time * (crop.asset.building_sprites.animation_data.Count - 1));
        return crop.component_wheat.isMaxLevel()
            ? new SkillEffectResult(SkillEffectOutcomeFlags.CropFertilized)
            : default;
    }

    /// <summary>检查地块是否有净土法术能够移除且不涉及道路、建筑或熔岩的污染。</summary>
    private static bool CanCleanLand(WorldTile tile)
    {
        if (tile == null || tile.Type.lava) return false;
        bool transientPollution = tile.isOnFire() || tile.burned_stages > 0 ||
                                  tile.isTemporaryFrozen() || tile.heat > 0;
        bool removableWasteland = !tile.hasBuilding() && !tile.Type.road &&
                                  tile.top_type?.wasteland == true;
        return transientPollution || removableWasteland;
    }

    /// <summary>清除瞬时污染，并仅在不会破坏道路和建筑时移除荒地表层。</summary>
    private static SkillEffectResult ApplyCleanLand(WorldTile tile)
    {
        if (tile == null || tile.Type.lava) return default;
        bool hadFire = tile.isOnFire();
        bool hadBurn = tile.burned_stages > 0;
        bool hadFrozen = tile.isTemporaryFrozen();
        bool hadHeat = tile.heat > 0;
        bool hadWasteland = !tile.hasBuilding() && !tile.Type.road && tile.top_type?.wasteland == true;
        // 这里只清理瞬时状态；重设相同地形也会触发原版建筑适配检查，可能误删既有麦田。
        tile.stopFire();
        if (tile.isTemporaryFrozen()) tile.unfreeze(99);
        tile.removeBurn();
        World.world.resetRedrawTimer();
        tile.heat = 0;
        if (hadWasteland && tile.top_type?.wasteland == true)
        {
            MapAction.terraformTop(tile, null, TerraformLibrary.flash);
        }

        SkillEffectOutcomeFlags flags = SkillEffectOutcomeFlags.None;
        int count = 0;
        AddRemovedFlag(hadFire && !tile.isOnFire(), SkillEffectOutcomeFlags.FireRemoved, ref flags, ref count);
        AddRemovedFlag(hadBurn && tile.burned_stages <= 0, SkillEffectOutcomeFlags.BurnRemoved, ref flags, ref count);
        AddRemovedFlag(hadFrozen && !tile.isTemporaryFrozen(), SkillEffectOutcomeFlags.FrozenRemoved,
            ref flags, ref count);
        AddRemovedFlag(hadHeat && tile.heat <= 0, SkillEffectOutcomeFlags.HeatRemoved, ref flags, ref count);
        AddRemovedFlag(hadWasteland && tile.top_type?.wasteland != true,
            SkillEffectOutcomeFlags.WastelandRemoved, ref flags, ref count);
        return count > 0 ? new SkillEffectResult(flags, count) : default;
    }

    /// <summary>把一个已经确认被移除的地块状态写入聚合结果。</summary>
    private static void AddRemovedFlag(
        bool removed,
        SkillEffectOutcomeFlags flag,
        ref SkillEffectOutcomeFlags flags,
        ref int count)
    {
        if (!removed) return;
        flags |= flag;
        count++;
    }

    /// <summary>判断地块能否在不破坏道路和建筑的情况下调整主地形层。</summary>
    private static bool IsMutableTerrain(WorldTile tile)
    {
        return tile != null && !tile.hasBuilding() && !tile.Type.road && !tile.Type.lava;
    }

    /// <summary>改变主地形层，同时保留并重新映射原有生物群系外观。</summary>
    private static void ApplyTerrainLevel(WorldTile tile, TileType targetType)
    {
        BiomeAsset biome = tile.getBiome();
        TopTileType targetTop = tile.top_type == null || biome == null
            ? null
            : targetType.rank_type switch
            {
                TileRank.Low => biome.getTileLow(),
                TileRank.High => biome.getTileHigh(),
                _ => null
            };
        MapAction.terraformTile(tile, targetType, targetTop, TerraformLibrary.flash);
    }
}
