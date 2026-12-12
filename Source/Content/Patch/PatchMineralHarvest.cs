using Cultiway.Content.Crafting;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>跟随原版矿体创建与采收。重复清理、建筑销毁和未完成的任务均不发物品。</summary>
internal static class PatchMineralHarvest
{
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.extractResources))]
    private static void Before(Building __instance, out WorldTile __state) =>
        __state = MineralDeposits.CanMine(__instance) ? __instance.current_tile : null;

    [HarmonyPostfix, HarmonyPatch(typeof(Building), nameof(Building.extractResources))]
    private static void After(Building __instance, Actor pBy, WorldTile __state)
    {
        if (__state == null || !__instance.isOnRemove()) return;
        __instance.data.get("cultiway.charged", out bool charged, false);
        __instance.data.get("cultiway.meteor", out bool meteor, false);
        MineralDeposits.Extract(pBy, __state, __instance.id, meteor, charged);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Meteorite), "addRandomMineral")]
    private static void Remember(WorldTile pTile, out Building __state) => __state = pTile?.building;

    [HarmonyPostfix, HarmonyPatch(typeof(Meteorite), "addRandomMineral")]
    private static void Mark(WorldTile pTile, Building __state)
    {
        if (pTile?.building != null && pTile.building != __state && pTile.building.asset.building_type == BuildingType.Building_Mineral)
            pTile.building.data.set("cultiway.meteor", true);
    }
}
