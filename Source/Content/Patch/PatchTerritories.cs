using System;
using Cultiway.Content.Administration;
using Cultiway.Content.Territories;
using HarmonyLib;
using strings;

namespace Cultiway.Content.Patch;

/// <summary>在原版建村候选和领地写入处执行定制边界，加载存档时保持原版恢复流程。</summary>
internal static class PatchTerritories
{
    /// <summary>地图和村庄加载完成后恢复范围及颜色，暂停世界也会执行。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.finishingUpLoading))]
    private static void Load() => TerritoryService.Load();

    /// <summary>原版筛选建村区块时检查实际地皮与定制领地。</summary>
    /// <param name="__instance">候选区块。</param>
    /// <param name="__result">原版地形条件的结果。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(TileZone), nameof(TileZone.canStartCityHere))]
    private static void CanStart(TileZone __instance, ref bool __result)
    {
        if (__result)
            __result = TerrainTraversalRules.CanFoundVillage(__instance) &&
                       (!Config.game_loaded || Config.worldLoading || TerritoryService.CanFound(__instance));
    }

    /// <summary>同时覆盖已缓存的建村候选和单位的就地建村检查。</summary>
    /// <param name="__instance">候选区块。</param>
    /// <param name="__result">原版建村检查结果。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(TileZone), nameof(TileZone.isGoodForNewCity), new Type[] { })]
    private static void GoodForCity(TileZone __instance, ref bool __result)
        => CanStart(__instance, ref __result);

    /// <summary>海外殖民直接使用候选列表，地形变化后发现旧候选失效时重新选址。</summary>
    /// <param name="__result">原版选中的殖民地。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BehKingCheckNewCityFoundation),
        nameof(BehKingCheckNewCityFoundation.findZoneForCityOnFarIsland))]
    private static void CheckOverseasSite(ref TileZone __result)
    {
        if (__result == null || TerrainTraversalRules.CanFoundVillage(__result)) return;
        __result = null;
        World.world.city_zone_helper.city_place_finder.setDirty();
    }

    /// <summary>新建篝火时检查原版已找到的全部地基格。</summary>
    /// <param name="__instance">保存本次完整地基范围的建筑管理器。</param>
    /// <param name="pNewBuildingAsset">准备建造的建筑。</param>
    /// <param name="pType">本次是新建还是恢复存档。</param>
    /// <param name="__result">原版是否允许在此建造。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BuildingManager), nameof(BuildingManager.canBuildFrom))]
    private static void CheckBonfireFootprint(BuildingManager __instance, BuildingAsset pNewBuildingAsset,
        BuildPlacingType pType, ref bool __result)
    {
        if (!__result || pType != BuildPlacingType.New || pNewBuildingAsset.type != S_BuildingType.type_bonfire) return;
        foreach (var tile in __instance._temp_list_tiles)
        {
            if (TerrainTraversalRules.CanPlaceBonfireOn(tile)) continue;
            __result = false;
            return;
        }
    }

    /// <summary>原版选择扩张地点时提前排除不能领取的格子。</summary>
    /// <param name="__instance">候选格子。</param>
    /// <param name="pCity">正在扩张的村庄。</param>
    /// <param name="__result">原版扩张检查结果。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(TileZone), nameof(TileZone.canBeClaimedByCity))]
    private static void CanClaim(TileZone __instance, City pCity, ref bool __result)
    {
        if (__result && Config.game_loaded && !Config.worldLoading)
            __result = SettlementSupport.CanExpand(pCity) && TerritoryService.CanClaim(pCity, __instance);
    }

    /// <summary>在修改原版领地列表之前守住边界，首次领取时绑定唯一村庄。</summary>
    /// <param name="__instance">领取领地的村庄。</param>
    /// <param name="pZone">即将领取的格子。</param>
    /// <returns>原版是否继续执行。</returns>
    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.addZone))]
    private static bool AddZone(City __instance, TileZone pZone)
        => !Config.game_loaded || Config.worldLoading || TerritoryService.PrepareClaim(__instance, pZone);

    /// <summary>定制区域允许独立建村，不被原版相邻村庄自动吞并；保留种族和建村资格检查。</summary>
    /// <param name="pActor">尝试建立文明的单位。</param>
    /// <param name="__result">是否可以在当前位置建村。</param>
    /// <returns>未划定区域继续执行原版规则。</returns>
    [HarmonyPrefix, HarmonyPatch(typeof(CityManager), nameof(CityManager.canStartNewCityCivilizationHere))]
    private static bool FirstCivilization(Actor pActor, ref bool __result)
    {
        if (!Config.game_loaded || Config.worldLoading) return true;
        if (TerritoryService.Get(pActor.current_tile.zone) == null)
        {
            // 原版在建村检查中会把脚下土地直接送给第一个同岛邻城。已分区时仍拒绝贴邻建村，留给负责人举旗。
            foreach (var neighbour in pActor.current_tile.zone.neighbours)
            {
                var city = neighbour.city;
                if (city?.getTile() is not { } tile || !tile.isSameIsland(pActor.current_tile)) continue;
                if (DistrictGrowth.Active(city) == null) return true;
                __result = false;
                return false;
            }
            return true;
        }
        __result = TerritoryService.CanFound(pActor.current_tile.zone)
                   && !pActor.kingdom.asset.is_forced_by_trait && pActor.canBuildNewCity()
                   && AssetManager.kingdoms.get(pActor.asset.kingdom_id_civilization)?.civ == true;
        return false;
    }

    /// <summary>原版抓取世界快照前保存地区，普通保存和自动保存共用。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(SavedMap), nameof(SavedMap.create))]
    private static void Save()
    {
        if (Config.game_loaded && !Config.worldLoading) TerritoryService.Save();
    }
}
