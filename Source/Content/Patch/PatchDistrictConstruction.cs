using System.Linq;
using ai.behaviours;
using Cultiway.Content.Administration;
using HarmonyLib;
using strings;
using tools;

namespace Cultiway.Content.Patch;

/// <summary>沿用原版建造队列、资源消耗和工期，按行政驻地筛选项目。</summary>
internal static class PatchDistrictConstruction
{
    /// <summary>特殊建筑不进入村镇建造队列，避免空耗建设轮次。</summary>
    /// <param name="pCity">申请建设的城市。</param>
    /// <param name="pBuildAsset">当前建造或升级命令。</param>
    /// <param name="__result">是否允许该命令。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.canUseBuildAsset))]
    private static bool CheckOrder(City pCity, ref BuildOrder pBuildAsset, ref bool __result)
    {
        var asset = pBuildAsset.getBuildingAsset(pCity);
        if (!DistrictConstruction.Allowed(pCity, asset)) { __result = false; return false; }
        if (!pBuildAsset.check_house_limit || pBuildAsset.upgrade || asset.type != S_BuildingType.type_house ||
            !DistrictConstruction.Full(pCity) || DistrictConstruction.Active(pCity) is not { } state ||
            state.Local.Offices.Count == 0 || !DistrictConstruction.HousingOrder(pCity, state, true).Any()) return true;
        // 单次使用的建造令不检查整城空床。其余门槛、资源和施工流程仍由原版检查。
        var order = pBuildAsset;
        pBuildAsset = new BuildOrder
        {
            id = order.id, min_zones = order.min_zones, required_pop = order.required_pop,
            required_buildings = order.required_buildings, limit_type = order.limit_type,
            check_full_village = order.check_full_village, requirements_orders = order.requirements_orders,
            requirements_types = order.requirements_types
        };
        return true;
    }

    /// <summary>优先抽到篝火和缺床住宅。保留其他建造令，避免没有合规篝火位置时停工。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.calcPossibleBuildings))]
    private static void PreferSettlement(City pCity)
    {
        var choices = CityBehBuild._possible_buildings;
        if (choices.Count < 2 || DistrictConstruction.Active(pCity) is not { } state ||
            state.Local.Offices.Count == 0 || !state.Districts.Settlements().Skip(1).Any()) return;
        var fire = choices.FirstOrDefault(o => !o.upgrade && o.getBuildingAsset(pCity).type == S_BuildingType.type_bonfire);
        var house = choices.FirstOrDefault(o => !o.upgrade && o.getBuildingAsset(pCity).type == S_BuildingType.type_house);
        int weight = choices.Count;
        if (fire != null) choices.AddRange(Enumerable.Repeat(fire, weight));
        if (house != null && DistrictConstruction.HousingOrder(pCity, state, true).Any())
            choices.AddRange(Enumerable.Repeat(house, weight));
    }

    /// <summary>篝火上限只计村数，旧档重复篝火占用名额。码头按沿岸村补缺。</summary>
    /// <param name="__instance">规划建设的城市。</param>
    /// <param name="pElement">准备核对数量的建造令。</param>
    /// <param name="__result">本轮可用的数量上限。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(City), nameof(City.getLimitOfBuildingsType))]
    private static void LocalLimit(City __instance, BuildOrder pElement, ref int __result)
    {
        if (pElement.upgrade) return;
        var asset = pElement.getBuildingAsset(__instance);
        if (asset.type != S_BuildingType.type_bonfire && !asset.docks) return;
        var state = DistrictConstruction.Active(__instance);
        if (state == null) return;
        if (asset.type == S_BuildingType.type_bonfire)
        {
            __result = DistrictConstruction.FireLimit(state);
            return;
        }
        if (state.Local.Owners.Count == 0) return;
        int villages = state.Districts.Settlements().Count();
        int served = DistrictConstruction.Served(__instance, state, asset.type).Count;
        __result = __instance.countBuildingsType(asset.type, false) + villages - served;
    }

    /// <summary>每个沿岸村独立检查水域。不同村可共用一片海，保留原版码头的水深和岸线检查。</summary>
    /// <param name="pCity">申请修建码头的城市。</param>
    /// <param name="__result">通过原版地基检查的码头位置。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.getDockTile))]
    private static bool ChooseDock(City pCity, ref WorldTile __result)
    {
        var state = DistrictConstruction.Active(pCity);
        if (state == null || state.Local.Owners.Count == 0) return true;
        var asset = pCity.getActorAsset().getBuildingDockAsset();
        __result = null;
        if (asset == null || pCity.getTile() == null) return false;
        var served = DistrictConstruction.Served(pCity, state, asset.type);
        OceanHelper.clearOceanPools();
        foreach (var zone in pCity.zones)
        {
            if (zone.tiles_with_liquid == 0 || !state.Local.Owners.TryGetValue(zone.id, out var village) ||
                served.Contains(state.Districts.Manager(village).Id)) continue;
            foreach (var tile in zone.tiles)
            {
                if (!OceanHelper.goodForNewDock(tile) || !World.world.buildings.canBuildFrom(tile, asset, pCity)) continue;
                __result = tile;
                return false;
            }
        }
        return false;
    }

    /// <summary>等原版列完建筑再决定是否启用临时仓库，不受登记顺序和行政开关影响。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(CityManager), nameof(CityManager.updateDirtyBuildings))]
    private static void RestoreStores(CityManager __instance)
    {
        foreach (var city in __instance) DistrictConstruction.SyncStore(city);
    }

    /// <summary>旧篝火因余货仍可取用时，送货优先选择同岛上已经接管的正式仓库。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(City), nameof(City.getStorageNear))]
    private static void PreferCompletedStore(City __instance, WorldTile pTile, ref Building __result)
    {
        if (__result?.asset.type != S_BuildingType.type_bonfire) return;
        int nearest = int.MaxValue;
        foreach (var store in __instance.stockpiles)
        {
            if (store.asset.type == S_BuildingType.type_bonfire || !store.isUsable() ||
                store.isUnderConstruction() || !store.current_tile.isSameIsland(pTile)) continue;
            int distance = Toolbox.SquaredDistTile(store.current_tile, pTile);
            if (distance >= nearest) continue;
            nearest = distance;
            __result = store;
        }
    }
}
