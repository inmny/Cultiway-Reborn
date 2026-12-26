using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using ai.behaviours;
using Cultiway.Content;
using Cultiway.Content.Administration;
using HarmonyLib;
using strings;

namespace Cultiway.Patch;

/// <summary>安排村庄的篝火与住宅选址，并处理厅火之邑的其他建筑布局。</summary>
internal static class PatchCityBehBuild
{
    private static City hallHearthPlacementCity;
    private static BuildingAsset hallHearthPlacementAsset;
    private static int hallHearthMinimumPlacementTier = -1;
    private static Plots.WallPlacement hallHearthWalls;

    /// <summary>普通住宅升级轮次可以挑选同房型的外围旧屋，按原版顺序安排其他建筑。</summary>
    /// <param name="codes">原版建造轮次的指令。</param>
    [HarmonyTranspiler, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.buildTick))]
    private static IEnumerable<CodeInstruction> ReplaceUpgradeOrder(IEnumerable<CodeInstruction> codes)
    {
        var list = codes.ToList();
        var original = AccessTools.Method(typeof(CityBehBuild), nameof(CityBehBuild.upgradeBuilding));
        var replacement = AccessTools.Method(typeof(PatchCityBehBuild), nameof(UpgradeFromOrder));
        var call = list.Find(instruction => instruction.Calls(original));
        if (call != null) call.operand = replacement;
        else ModClass.LogWarningConcurrent("[CityBuild] 未找到村庄自动升级入口");
        return list;
    }

    /// <summary>保留建造令选中的房型，住宅可用同房型的外围房做回迁。</summary>
    /// <param name="building">本轮建造令选中的旧建筑。</param>
    /// <param name="city">安排升级的村庄。</param>
    private static bool UpgradeFromOrder(Building building, City city) =>
        building.asset.type == S_BuildingType.type_house
            ? HouseRenewal.Upgrade(city, building, chooseFromOrder: true)
            : CityBehBuild.upgradeBuilding(building, city);

    /// <summary>村庄的住宅升级改为拆旧建新，材料由重建项目统一结算。</summary>
    /// <param name="pCity">决定改建的村庄。</param>
    /// <param name="pBuilding">选中的旧房。</param>
    /// <param name="__result">是否已开工。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.upgradeBuilding))]
    private static bool UpgradeHouse(City pCity, Building pBuilding, ref bool __result)
    {
        if (pBuilding.asset.type != S_BuildingType.type_house) return true;
        __result = HouseRenewal.Upgrade(pCity, pBuilding);
        return false;
    }

    /// <summary>上次未能开工的重建，在正常城建轮次重新检查原址与备选土地。</summary>
    /// <param name="pCity">正在安排建设的村庄。</param>
    /// <param name="__result">是否启动了建设。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.buildTick))]
    private static bool ResumeHouseRenewal(City pCity, ref bool __result)
    {
        if (HouseRenewal.Resume(pCity) == null) return true;
        __result = true;
        return false;
    }

    /// <summary>正常建造轮次无项目开工时，才考虑同级迁建。</summary>
    /// <param name="pCity">刚结束本轮建造检查的村庄。</param>
    /// <param name="__result">本轮是否已有建设项目开工。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.buildTick))]
    private static void MoveFinishedHouse(City pCity, ref bool __result)
    {
        if (!__result) __result = HouseRenewal.TryMoveFinishedHouse(pCity);
    }

    /// <summary>新房落成时完成原住户与旧房的交接。</summary>
    /// <param name="__instance">刚完成施工的建筑。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(Building), nameof(Building.completeConstruction))]
    private static void FinishHouseMove(Building __instance)
    {
        if (__instance.asset.type == S_BuildingType.type_house) HouseRenewal.FinishMove(__instance);
    }

    /// <summary>缺少专用施工图的满级住宅沿用原版施工图，迁建和读档都能继续正常施工。</summary>
    /// <param name="__instance">刚加载贴图的建筑房型。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BuildingAsset), nameof(BuildingAsset.loadBuildingSprites))]
    private static void ReuseHouseConstructionSprite(BuildingAsset __instance)
    {
        if (__instance.type != S_BuildingType.type_house ||
            !__instance.has_sprite_construction && HouseRenewal.NextHouse(__instance) != null) return;
        if (__instance.building_sprites.construction == null)
        {
            var standardHouse = AssetManager.buildings.get(SB.house_human_0);
            if (standardHouse != __instance)
            {
                standardHouse.checkSpritesAreLoaded();
                __instance.building_sprites.construction = standardHouse.building_sprites.construction;
            }
        }
        __instance.has_sprite_construction = __instance.building_sprites.construction != null;
    }

    /// <summary>基础住宅按中心优先选址，高级住宅统一由拆旧产生的专用名额安排。</summary>
    /// <param name="pBuildAsset">村庄正在检查的建造令。</param>
    /// <param name="pCity">准备建设的村庄。</param>
    /// <param name="__result">原版是否允许下达建造令。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.canUseBuildAsset))]
    private static void FilterUnfundedHouseOrder(BuildOrder pBuildAsset, City pCity, ref bool __result)
    {
        if (__result && !pBuildAsset.upgrade && HouseRenewal.NeedsPermit(pCity, pBuildAsset.getBuildingAsset(pCity)))
            __result = false;
    }

    /// <summary>用新房造价检查升级令，旧房的材料无需重新准备。</summary>
    /// <param name="pBuildAsset">村庄正在检查的建造令。</param>
    /// <param name="pCity">准备建设的村庄。</param>
    /// <param name="__result">村庄是否有材料。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.hasResourcesForBuildAsset))]
    private static bool CheckHouseRenewalCost(BuildOrder pBuildAsset, City pCity, ref bool __result)
    {
        if (!pBuildAsset.upgrade) return true;
        var previous = pBuildAsset.getBuildingAsset(pCity);
        if (previous.type != S_BuildingType.type_house) return true;
        var next = HouseRenewal.NextHouse(previous);
        __result = next != null && pCity.hasEnoughResourcesFor(next.cost);
        return false;
    }

    /// <summary>住宅统一用本村的选址规则，高级住宅仍以拆旧名额开工。</summary>
    /// <param name="pCity">准备建设的村庄。</param>
    /// <param name="pBuildingAsset">申请直接建造的房型。</param>
    /// <param name="__result">成功开工的新房。</param>
    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.tryToBuild))]
    private static bool BuildHouseOrder(City pCity, BuildingAsset pBuildingAsset, ref Building __result)
    {
        if (!DistrictConstruction.Allowed(pCity, pBuildingAsset)) return false;
        if (pBuildingAsset.type != S_BuildingType.type_house) return true;
        __result = HouseRenewal.NeedsPermit(pCity, pBuildingAsset)
            ? HouseRenewal.Resume(pCity, pBuildingAsset)
            : HouseRenewal.BuildNew(pCity, pBuildingAsset);
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.hasSpecialTownPlans))]
    private static bool hasSpecialTownPlans_prefix(City __instance, ref bool __result)
    {
        if (__instance == null || !__instance.hasCulture()
                               || !__instance.culture.hasTrait(CultureTraits.HallHearthId)) return true;
        __result = false;
        return false;
    }

    /// <summary>厅火之邑选址时为建筑的整块占地留出一圈空地。</summary>
    /// <param name="pTile">候选建筑的中心格。</param>
    /// <param name="pNewBuildingAsset">准备建造的建筑。</param>
    /// <param name="pCity">准备建造的城市。</param>
    /// <param name="pType">本次检查是否用于新建。</param>
    /// <param name="__result">原版完整占地检查的结果。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BuildingManager), nameof(BuildingManager.canBuildFrom))]
    private static void CheckHallHearthSpacing(WorldTile pTile, BuildingAsset pNewBuildingAsset,
        City pCity, BuildPlacingType pType, ref bool __result)
    {
        if (__result && pType == BuildPlacingType.New && pCity != null && pNewBuildingAsset.city_building &&
            !pNewBuildingAsset.flora)
            __result = DistrictConstruction.Fits(pCity, pNewBuildingAsset, pTile);
        if (__result && pType == BuildPlacingType.New && !pNewBuildingAsset.flora && Plots.HasHallHearth(pCity))
            __result = CityBuildingSpacing.Fits(pTile, pNewBuildingAsset);
    }

    /// <summary>只在本次建造需要筛选城墙内外层级时计算，避免选址查询反复扫描全城。</summary>
    /// <param name="pTile">候选建筑位置。</param>
    /// <param name="pAsset">准备建造的建筑。</param>
    /// <param name="pCity">准备建造的城市。</param>
    /// <param name="__result">原版选址检查的结果。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.isGoodTileForBuilding))]
    private static void isGoodTileForBuilding_hall_hearth_postfix(
        WorldTile pTile, BuildingAsset pAsset, City pCity, ref bool __result)
    {
        if (!__result || pCity == null || pAsset == null || pTile == null
            || hallHearthMinimumPlacementTier < 0
            || pCity != hallHearthPlacementCity || pAsset != hallHearthPlacementAsset) return;
        __result = hallHearthWalls.Area(pTile, pAsset.fundament) == hallHearthMinimumPlacementTier;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.tryToBuild))]
    private static void tryToBuild_hall_hearth_prefix(City pCity, BuildingAsset pBuildingAsset)
    {
        hallHearthPlacementCity = pCity;
        hallHearthPlacementAsset = pBuildingAsset;
        hallHearthMinimumPlacementTier = -1;
        hallHearthWalls = null;
        if (pBuildingAsset.type is S_BuildingType.type_house or S_BuildingType.type_bonfire ||
            !Plots.UsesHallHearthPlacement(pCity, pBuildingAsset)) return;
        hallHearthWalls = Plots.GetWallPlacement(pCity);
        if (!pBuildingAsset.build_prefer_replace_house) return;

        var possibleZones = new List<TileZone>();
        CityBehBuild.fillPossibleZones(pBuildingAsset, pCity, possibleZones);
        hallHearthMinimumPlacementTier = FindMinimumPlacementTier(possibleZones, pBuildingAsset, pCity);

        foreach (Building building in pCity.buildings)
        {
            if (building.asset.priority > pBuildingAsset.priority || !building.asset.hasHousingSlots()) continue;
            WorldTile tile = building.current_tile;
            if (!tile.canBuildOn(pBuildingAsset)
                || !BehaviourActionBase<City>.world.buildings.canBuildFrom(tile, pBuildingAsset, pCity)) continue;
            int tier = hallHearthWalls.Area(tile, pBuildingAsset.fundament);
            if (tier < hallHearthMinimumPlacementTier)
                hallHearthMinimumPlacementTier = tier;
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.tryToBuildInZones))]
    private static bool tryToBuildInZones_hall_hearth_prefix(
        List<TileZone> pList, BuildingAsset pBuildingAsset, City pCity,
        bool pForceCenterZone, ref WorldTile __result)
    {
        if (pBuildingAsset.type == S_BuildingType.type_bonfire)
        {
            __result = FindBonfireSite(pCity, pBuildingAsset, pList);
            return false;
        }
        if (hallHearthWalls == null || pCity != hallHearthPlacementCity || pBuildingAsset != hallHearthPlacementAsset)
            return true;

        IEnumerable<TileZone> placementZones = pForceCenterZone ? pList : pCity.zones;
        int minimumTier = FindMinimumPlacementTier(placementZones, pBuildingAsset, pCity);
        hallHearthMinimumPlacementTier = minimumTier;
        if (minimumTier < 0) return true;

        WorldTile center = GetClusteringCenter(pCity, false);
        WorldTile selected = null;
        int selectedDistance = int.MaxValue;
        foreach (TileZone zone in placementZones)
        {
            IEnumerable<WorldTile> candidates = pForceCenterZone ? new[] { zone.centerTile } : zone.tiles;
            foreach (WorldTile candidate in candidates)
            {
                if (candidate == null || !candidate.canBuildOn(pBuildingAsset)
                    || !BehaviourActionBase<City>.world.buildings.canBuildFrom(candidate, pBuildingAsset, pCity)) continue;

                int tier = hallHearthWalls.Area(candidate, pBuildingAsset.fundament);
                if (tier != minimumTier) continue;
                int distance = center == null ? 0 : Toolbox.SquaredDistTile(center, candidate);
                if (distance >= selectedDistance) continue;
                selected = candidate;
                selectedDistance = distance;
            }
        }

        __result = selected;
        return false;
    }

    /// <summary>按本村各领地区块的平均位置，选最近的合规篝火地基。</summary>
    /// <param name="city">准备修建篝火的村庄。</param>
    /// <param name="asset">本轮使用的篝火样式。</param>
    /// <param name="zones">原版建造令允许选址的区块。</param>
    private static WorldTile FindBonfireSite(City city, BuildingAsset asset, List<TileZone> zones)
    {
        if (zones.Count == 0) return null;
        double centerX = city.zones.Average(zone => (double)zone.centerTile.x);
        double centerY = city.zones.Average(zone => (double)zone.centerTile.y);
        var state = DistrictConstruction.Active(city);
        var served = state == null ? null : DistrictConstruction.Served(city, state, asset.type);
        // 相邻独立村也要留出间距，每轮选址只收集一次邻城篝火。
        var neighbours = state == null ? null : World.world.cities.list
            .Where(c => c != city && c.isAlive() && c.hasBuildingType(asset.type, false))
            .SelectMany(c => c.getBuildingListOfType(asset.type))
            .Where(b => b.isUsable() && b.current_tile != null).Select(b => b.current_tile).ToList();
        double bestDistance = double.PositiveInfinity;
        WorldTile selected = null;
        foreach (var zone in zones)
        {
            if (state != null && state.Local.Owners.Count > 0)
            {
                if (!state.Local.Owners.TryGetValue(zone.id, out var village)) continue;
                var manager = state.Districts.Manager(village);
                if (served.Contains(manager.Id)) continue;
                var center = World.world.zone_calculator.getZoneByID(manager.Center).centerTile;
                centerX = center.x;
                centerY = center.y;
            }
            foreach (var tile in zone.tiles)
            {
                double dx = tile.x - centerX;
                double dy = tile.y - centerY;
                double distance = dx * dx + dy * dy;
                if (distance >= bestDistance || state != null &&
                    (!DistrictConstruction.FireFits(city, state, tile) ||
                     neighbours.Any(t => !AdministrationRules.FarEnough(tile.x - t.x, tile.y - t.y))) ||
                    !CityBehBuild.isGoodTileForBuilding(tile, asset, city)) continue;
                bestDistance = distance;
                selected = tile;
            }
        }
        return selected;
    }

    private static int FindMinimumPlacementTier(
        IEnumerable<TileZone> zones, BuildingAsset buildingAsset, City city)
    {
        int minimumTier = 2;
        foreach (TileZone zone in zones)
        {
            foreach (WorldTile candidate in zone.tiles)
            {
                if (!candidate.canBuildOn(buildingAsset)
                    || !BehaviourActionBase<City>.world.buildings.canBuildFrom(candidate, buildingAsset, city)) continue;
                int candidateTier = hallHearthWalls.Area(candidate, buildingAsset.fundament);
                if (candidateTier == 0) return 0;
                if (candidateTier < minimumTier) minimumTier = candidateTier;
            }
        }
        return minimumTier;
    }

    /// <summary>普通选址找不到落点时，允许首座大厅腾退本村已有建筑。</summary>
    /// <param name="pCity">准备建设的村庄。</param>
    /// <param name="pBuildingAsset">本轮建造令选中的建筑。</param>
    /// <param name="__result">已开工的建筑，原版找不到地基时为空。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.tryToBuild))]
    private static void tryToBuild_hall_hearth_postfix(City pCity, BuildingAsset pBuildingAsset, ref Building __result)
    {
        hallHearthPlacementCity = null;
        hallHearthPlacementAsset = null;
        hallHearthMinimumPlacementTier = -1;
        hallHearthWalls = null;
        if (__result == null && pBuildingAsset.type == S_BuildingType.type_hall &&
            DistrictConstruction.Allowed(pCity, pBuildingAsset))
            __result = HallConstruction.BuildAfterClearance(pCity, pBuildingAsset);
    }

    /// <summary>让篝火直接进入领土中心选址，略过随手挑一栋民房的位置。</summary>
    /// <param name="pAsset">准备建造的建筑。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.getOnHouseTile))]
    private static bool ChooseBonfireInTerritory(BuildingAsset pAsset) => pAsset.type != S_BuildingType.type_bonfire;

    [HarmonyPostfix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.getOnHouseTile))]
    private static void getOnHouseTile_hall_hearth_postfix(
        BuildingAsset pAsset, City pCity, ref WorldTile __result)
    {
        if (__result == null || hallHearthMinimumPlacementTier < 0
            || pCity != hallHearthPlacementCity || pAsset != hallHearthPlacementAsset) return;

        int tier = hallHearthWalls.Area(__result, pAsset.fundament);
        if (tier != hallHearthMinimumPlacementTier) __result = null;
    }

    /// <summary>
    /// 建筑聚集锚点。第二个 bool 参数仅为对齐 City.getTile(bool) 的调用栈（原调用点已压入默认实参 false），不使用。
    /// </summary>
    public static WorldTile GetClusteringCenter(City pCity, bool _)
    {
        if (pCity != null && pCity.hasCulture()
            && pCity.culture.hasTrait(CultureTraits.HallHearthId))
        {
            Building hall = pCity.getBuildingOfType(S_BuildingType.type_hall);
            if (hall != null)
            {
                return hall.current_tile;
            }
        }
        return pCity.getTile();
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.tryToBuildInZones))]
    private static IEnumerable<CodeInstruction> tryToBuildInZones_transpiler(IEnumerable<CodeInstruction> codes)
    {
        var list = codes.ToList();
        var helper = AccessTools.Method(typeof(PatchCityBehBuild), nameof(GetClusteringCenter));

        int patched = 0;
        for (int i = 0; i < list.Count; i++)
        {
            var instr = list[i];
            if ((instr.opcode == OpCodes.Call || instr.opcode == OpCodes.Callvirt)
                && instr.operand is MethodInfo mi
                && mi.Name == nameof(City.getTile)
                && mi.DeclaringType == typeof(City))
            {
                instr.opcode = OpCodes.Call;
                instr.operand = helper;
                patched++;
            }
        }

        if (patched == 0)
        {
            ModClass.LogWarningConcurrent("[HallHearth] transpiler: 未在 CityBehBuild.tryToBuildInZones 找到 City.getTile 调用，布局补丁未生效");
        }
        else if (patched > 1)
        {
            ModClass.LogWarningConcurrent($"[HallHearth] transpiler: 替换了 {patched} 处 getTile 调用（预期仅 1 处）");
        }

        return list;
    }
}
