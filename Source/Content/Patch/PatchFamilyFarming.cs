using System.Linq;
using ai.behaviours;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.UI.VillageDuties;
using Cultiway.Content.VillageDuties;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>替换原版风车半径农田入口，并在保存和作物生长时应用家庭田地规则。</summary>
internal static class PatchFamilyFarming
{
    /// <summary>只调整基础代谢计时，保留原版全员分批结算、世界法则和剩余倒计时。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(MapBox), nameof(MapBox.updateTimerNutrition))]
    private static void NutritionClock(MapBox __instance, ref float pElapsed)
    {
        if (pElapsed <= 0 || __instance.isPaused()) return;
        var clock = nutrition.GetOrCreateValue(__instance.map_stats);
        float elapsed = pElapsed * SimGlobals.m.interval_nutrition_decay / FamilyFarmService.NutritionInterval;
        pElapsed = elapsed + clock.Carry;
        // 原版每一批最多结算一回，保留跨过触发点的余量供下一批追赶。
        clock.Carry = System.Math.Max(0, pElapsed - System.Math.Max(0, __instance.timer_nutrition_decay));
    }

    /// <summary>随地图资料一起失效的原版代谢余量。</summary>
    private sealed class NutritionClockState
    {
        /// <summary>还未交给原版批次的时间。</summary>
        internal float Carry;
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, NutritionClockState> nutrition = new();

    /// <summary>在城内且即将断粮时由本地余粮救济，避免短日历来不及走到仓库。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.updateNutritionDecay))]
    private static void Relief(Actor __instance, bool pDoStarvationDamage)
    {
        if (!pDoStarvationDamage || __instance.city == null || __instance.current_tile?.zone?.city != __instance.city ||
            __instance.subspecies == null || __instance.getNutrition() > __instance.subspecies.getMetabolicRate()) return;
        Autonomy.PopulationRegister.Relieve(__instance);
    }

    /// <summary>全村缓存来自家庭田块，不再执行围绕风车的原版扫描。</summary>
    /// <param name="pCity">准备刷新农业缓存的村庄。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(CityBehCheckFarms), nameof(CityBehCheckFarms.check))]
    private static bool FarmCache(City pCity)
    {
        if (!FamilyFarmService.IsPrivate(pCity)) return true;
        FamilyFarmService.RefreshFarmCache(pCity); return false;
    }

    /// <summary>公有制继续使用原版风车范围，同时允许收完切换前留下的作物。</summary>
    /// <param name="pCity">原版刚完成农田扫描的村庄。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(CityBehCheckFarms), nameof(CityBehCheckFarms.check))]
    private static void PublicCrops(City pCity) { if (!FamilyFarmService.IsPrivate(pCity)) FamilyFarmService.AppendPublicCrops(pCity); }

    /// <summary>用家庭归属和土地合法性替代原版依赖临时缓存的农田衰退判断。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(WorldBehaviourActions), nameof(WorldBehaviourActions.updateFarmDecay))]
    private static bool Decay() { FamilyFarmService.UpdateDecay(); return false; }

    /// <summary>内城里的作物立即停止生长，成熟者保留一次收获。</summary>
    /// <param name="__instance">即将生长的麦类作物。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Wheat), nameof(Wheat.update))]
    private static bool Grow(Wheat __instance) => !Config.game_loaded || SmoothLoader.isLoading() || FamilyFarmService.CanGrow(__instance.building);

    /// <summary>村庄存档保存唯一的家庭经营记录。</summary>
    /// <param name="__instance">正在保存的村庄。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.save))]
    private static void Save(City __instance) => FamilyFarmService.Save(__instance);

    /// <summary>结束工作时释放本轮农活和加工工位。</summary>
    /// <param name="__instance">结束工作的人物。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.endJob))]
    private static void Release(Actor __instance) => FamilyFarmService.Release(__instance);

    /// <summary>领地变化后只标记范围失效，不立即重复扫描土地。</summary>
    /// <param name="__instance">改变领地的村庄。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(City), nameof(City.addZone))]
    private static void LandAdded(City __instance) => FamilyFarmService.InvalidateLand(__instance);

    /// <summary>失去领地后更新内城轮廓和农田合法性。</summary>
    /// <param name="__instance">失去领地的村庄。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(City), nameof(City.removeZone))]
    private static void LandRemoved(City __instance) => FamilyFarmService.InvalidateLand(__instance);

    /// <summary>施肥和神力催熟也不能绕过内城立即停耕。</summary>
    /// <param name="__instance">准备直接催熟的作物。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Wheat), nameof(Wheat.growFull))]
    private static bool GrowFull(Wheat __instance) => !Config.game_loaded || SmoothLoader.isLoading() || FamilyFarmService.CanGrow(__instance.building);

    /// <summary>村庄销毁时丢弃运行引用。</summary>
    /// <param name="__instance">即将消亡的村庄。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.destroyCity))]
    private static void Remove(City __instance) => FamilyFarmService.Remove(__instance);

    /// <summary>短日历沿用原版扩地决策和实际行程，十天后才允许再试。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.isDecisionOnCooldown))]
    private static void LocalLandClock(int pIndex, ref double pCooldown)
    {
        // 冷却编号由决策系统分配，模组扩充后可能超出原版资源列表。
        if (pCooldown <= 0 || pIndex != AssetManager.decisions_library.get("claim_land")?.decision_index) return;
        pCooldown = System.Math.Min(pCooldown, 10d * Cultiway.Const.TimeScales.SecPerDay);
    }

    /// <summary>只有缺少独立街区的农产仓房可以放宽邻区间距。实际占地仍需完整通过原版选址。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(CityBehBuild), "fillPossibleZones")]
    private static void CompactSites(BuildingAsset pBuildingAsset, City pCity, System.Collections.Generic.List<TileZone> pPossibleZones)
    {
        if (pPossibleZones.Count != 0 || !CompactProducer(pBuildingAsset)) return;
        foreach (var zone in pCity.zones)
            if (zone.city == pCity && CityBehBuild.checkZoneClear(zone, pBuildingAsset, pCity) &&
                VillageDutyService.SafeWorkSite(pCity, zone.centerTile)) pPossibleZones.Add(zone);
    }

    private static bool CompactProducer(BuildingAsset asset) => asset.build_place_single && asset.storage &&
        asset.needs_farms_ground && !asset.build_place_borders && !asset.build_place_batch && !asset.docks;

    /// <summary>补选的农产设施也不能压住田契、道路、房屋和城界。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BuildingManager), nameof(BuildingManager.canBuildFrom))]
    private static void CheckSite(BuildingManager __instance, BuildingAsset pNewBuildingAsset, City pCity,
        BuildPlacingType pType, ref bool __result)
    {
        if (!__result || pCity == null || pType != BuildPlacingType.New || !CompactProducer(pNewBuildingAsset)) return;
        foreach (var tile in __instance._temp_list_tiles)
            if (tile.zone?.city != pCity || tile.Type.road || tile.isOnFire() || FamilyFarmService.IsReserved(tile) ||
                tile.building?.asset.city_building == true)
            {
                __result = false;
                return;
            }
    }

    /// <summary>原粮积压且没有风车时，优先选择已经通过原版材料和技术条件的风车建设。</summary>
    /// <param name="pCity">原版正在决定建设内容的村庄。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.calcPossibleBuildings))]
    private static void PrioritizeMill(City pCity)
    {
        if (pCity.countBuildingsType("type_windmill", false) > 0) return;
        var reserve = FamilyFarmService.Reserve(pCity);
        bool incomingHarvest = reserve.Shortage && reserve.Crops > 0 &&
            KingdomPolicies.KingdomPolicyService.Has(pCity, KingdomPolicies.KingdomPolicyCard.GrainMilling);
        if (!incomingHarvest && !Autonomy.PopulationRegister.HasGrain(pCity) && reserve.InTransit == 0 && pCity.getResourcesAmount(FamilyFarmService.RawGrainId) == 0) return;
        var mill = CityBehBuild._possible_buildings.FirstOrDefault(o => !o.upgrade && o.getBuildingAsset(pCity).type == "type_windmill");
        if (mill == null) return;
        CityBehBuild._possible_buildings.Clear(); CityBehBuild._possible_buildings.Add(mill);
    }

    /// <summary>在原版家庭详情中进入该家庭成员实际居住村庄的农田页。</summary>
    /// <param name="__instance">当前原版家庭详情。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(FamilyWindow), nameof(FamilyWindow.showStatsRows))]
    private static void FamilyEntry(FamilyWindow __instance)
    {
        var family = __instance.meta_object;
        var city = family?.units.FirstOrDefault(a => a.hasCity() && a.isAlive())?.city;
        if (city == null) return;
        var row = __instance.showStatRow("Cultiway.Village.Farms", WindowVillageDuties.T("Open"), pIconPath: "citizen_jobs/iconCitizenJobFarmer");
        row.on_click_value = () => WindowVillageDuties.OpenFamilyFarms(city, family);
    }
}
