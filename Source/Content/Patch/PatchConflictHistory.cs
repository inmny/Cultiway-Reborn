using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>借用原版确认点，过期的结束请求和降层回收不计入史册。</summary>
internal static class PatchConflictHistory
{
    /// <summary>原版会给双方分别设置伴侣，只由一方写入这次结对。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.setLover))]
    private static void Partner(Actor __instance, Actor pActor)
    {
        if (__instance.lover == pActor || !__instance.isAlive()) return;
        if (__instance.lover is { } old && old.lover == __instance)
            Autonomy.People.Relationship(__instance, old.id, "Partner", true);
        if (pActor != null && pActor.lover == __instance)
            Autonomy.People.Relationship(__instance, pActor.id, "Partner", false);
    }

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
