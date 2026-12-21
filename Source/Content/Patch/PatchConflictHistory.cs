using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>借用原版确认点，过期的结束请求和降层回收不计入史册。</summary>
internal static class PatchConflictHistory
{
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), "countDeath")]
    private static void Death(Actor __instance, AttackType pType) => HistoryFacts.Died(__instance, pType);

    [HarmonyPostfix, HarmonyPatch(typeof(WarManager), nameof(WarManager.newWar))]
    private static void Begin(War __result) => HistoryFacts.WarChanged(__result, false);

    [HarmonyPrefix, HarmonyPatch(typeof(WarManager), nameof(WarManager.endWar))]
    private static void BeforePeace(War pWar, out bool __state) => __state = pWar.isAlive() && !pWar.hasEnded();

    [HarmonyPostfix, HarmonyPatch(typeof(WarManager), nameof(WarManager.endWar))]
    private static void Peace(War pWar, bool __state)
    {
        if (__state && pWar.hasEnded()) HistoryFacts.WarChanged(pWar, true);
    }
}
