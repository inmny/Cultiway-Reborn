using Cultiway.Content.Crafting;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>原版放置、自然出生和读档分别在地块与人物资料都已有效时绑定。</summary>
internal static class PatchPlantBirth
{
    [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.createNewUnit))]
    private static void Born(Actor __result) => PlantHarvest.Initialize(__result, false);

    [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.createBabyActorFromData))]
    private static void Sprouted(Actor __result) => PlantHarvest.Initialize(__result, false);

    [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.loadObject))]
    private static void Restored(Actor __result) => PlantHarvest.Initialize(__result, true);
}
