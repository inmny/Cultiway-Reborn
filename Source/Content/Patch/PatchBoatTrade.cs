using ai.behaviours;
using Cultiway.Content.Autonomy;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>向城际库存发布原版商船已经确认的行程和成交。</summary>
internal static class PatchBoatTrade
{
    /// <summary>原版商船选定真实目标港后装船，未能出港不取货。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehBoatFindTargetForTrade), nameof(BehBoatFindTargetForTrade.execute))]
    private static void Embark(Actor pActor, BehResult __result)
    {
        if (__result != BehResult.Continue || pActor.beh_building_target is not { } dock ||
            !dock.isUsable() || dock.isUnderConstruction()) return;
        SettlementStock.Depart(pActor, pActor.getHomeBuilding()?.city, dock.city);
    }

    /// <summary>记录本次靠港交易前的金币。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(BehBoatMakeTrade), nameof(BehBoatMakeTrade.execute))]
    private static void BeforeTrade(Actor pActor, out int __state) => __state = pActor.inventory.getResource("gold");

    /// <summary>原版成交并且船仍在同一座港口时交割。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehBoatMakeTrade), nameof(BehBoatMakeTrade.execute))]
    private static void Land(Actor pActor, BehResult __result, int __state)
    {
        var dock = pActor.beh_building_target;
        if (__result == BehResult.Continue && dock != null && dock == pActor.inside_building &&
            dock.isUsable() && !dock.isUnderConstruction() && pActor.inventory.getResource("gold") > __state)
            SettlementStock.Arrive(pActor, dock.city, true);
    }

    /// <summary>交易中断，船回母港时退还原件。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehUnloadResources), nameof(BehUnloadResources.execute))]
    private static void ReturnCargo(Actor pActor)
    {
        if (pActor.asset.is_boat && pActor.inside_building is { } dock && dock == pActor.getHomeBuilding())
            SettlementStock.Arrive(pActor, dock.city, false);
    }
}
