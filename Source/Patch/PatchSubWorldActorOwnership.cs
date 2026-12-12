using Cultiway.Core.ActorAI;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>控制权在别处时，原版不会采集探索者作为目标或替试点角色选择任务。</summary>
internal static class PatchSubWorldActorOwnership
{
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.isInsideSomething))]
    private static void ShowAwayAsUnavailable(Actor __instance, ref bool __result)
    {
        __result |= ModClass.I?.SubWorldManager?.IsAway(__instance) == true;
    }

    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), nameof(Actor.getHit))]
    private static bool OnlyActiveWorldMayHit(Actor __instance) => ModClass.I?.SubWorldManager?.IsAway(__instance) != true;

    [HarmonyPrefix]
    [HarmonyPatch(typeof(Actor), nameof(Actor.b2_checkCurrentEnemyTarget))]
    [HarmonyPatch(typeof(Actor), nameof(Actor.b3_findEnemyTarget))]
    [HarmonyPatch(typeof(Actor), nameof(Actor.b4_checkTaskVerifier))]
    [HarmonyPatch(typeof(Actor), nameof(Actor.b6_0_updateDecision))]
    [HarmonyPatch(typeof(Actor), nameof(Actor.b6_updateAI))]
    private static bool UseVanillaTasksWhenUnassigned(Actor __instance) => !MainWorldActorTasks.Instance.Owns(__instance);
}
