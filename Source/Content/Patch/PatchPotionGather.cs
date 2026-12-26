using ai.behaviours;
using Cultiway.Content.ExternalPotions;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>原版采集成功才调制。麦类及扩展作物在家庭农田实际收成处单独处理。</summary>
internal static class PatchPotionGather
{
    /// <summary>销城后库存变成可再次发现的散落遗物，读档时不结算。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.destroyCity))]
    private static void Scatter(City __instance)
    {
        if (!ModClass.I.WorldSaves.Restoring) PotionWorld.Book.Scatter(__instance.id);
    }

    /// <summary>对比同一次采集的背包变化，避免空采和路过时消耗已有物资。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(BehExtractResourcesFromBuilding), nameof(BehExtractResourcesFromBuilding.execute))]
    private static void Before(Actor pActor, out (string resource, int amount) __state)
    {
        __state = default;
        var asset = pActor.beh_building_target?.asset;
        if (asset?.resources_given == null || asset.wheat || !pActor.asset.civ || pActor.city == null) return;
        foreach (var item in asset.resources_given)
        {
            if (PotionWorld.Recipe(item.id) == null) continue;
            __state = (item.id, pActor.inventory.getResource(item.id));
            return;
        }
    }

    /// <summary>只有本次新增的材料能作为药引。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehExtractResourcesFromBuilding), nameof(BehExtractResourcesFromBuilding.execute))]
    private static void After(Actor pActor, (string resource, int amount) __state)
    {
        if (__state.resource != null && pActor.inventory.getResource(__state.resource) > __state.amount)
            PotionWorld.Gather(pActor, __state.resource);
    }
}
