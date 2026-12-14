using Cultiway.Content.Autonomy;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>只从明确允许省去实体返回值的自然出生入口分流。手动创造、神迹和具名出生保持原行为。</summary>
internal static class PatchResidentActivity
{
    [HarmonyPrefix, HarmonyPatch(typeof(BabyMaker), "newImmediateBabySpawn")]
    private static bool Immediate(Actor pParent1, Actor pParent2) => !PopulationRegister.TryBirth(pParent1, pParent2);

    /// <summary>保留母亲分娩、营养支出和多胎机会。后续孩子失去资格时回到原版出生。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(BabyMaker), nameof(BabyMaker.makeBabyFromPregnancy))]
    private static bool Delivery(Actor pActor)
    {
        if (!pActor.hasLover() || !PopulationRegister.TryBirth(pActor, pActor.lover)) return true;
        Actor other = pActor.lover;
        pActor.birthEvent();
        float chance = .5f;
        for (int i = 0; i < (int)pActor.stats["birth_rate"] && Randy.randomChance(chance); i++)
        {
            if (!PopulationRegister.TryBirth(pActor, other)) BabyMaker.makeBaby(pActor, other, pAddToFamily: true);
            chance *= .85f;
        }
        return false;
    }

    /// <summary>原版重算住房后扣除占住的床位，实名名单仍只包含可索引的人物。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(City), "updateCityStatus")]
    private static void Housing(City __instance)
    {
        int additional = System.Math.Min(__instance.status.housing_free, PopulationRegister.Count(__instance));
        __instance.status.housing_free -= additional;
        __instance.status.housing_occupied += additional;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.destroyCity))]
    private static void Disband(City __instance) => PopulationRegister.Disband(__instance);

    /// <summary>在原版修改人物或更换工作前恢复其执行权。</summary>
    [HarmonyPrefix, HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(Actor), nameof(Actor.getHit))]
    [HarmonyPatch(typeof(Actor), nameof(Actor.setTask))]
    [HarmonyPatch(typeof(Actor), nameof(Actor.setAttackTarget))]
    [HarmonyPatch(typeof(Actor), nameof(Actor.joinCity))]
    [HarmonyPatch(typeof(Actor), "die")]
    private static void Interact(Actor __instance) => ResidentActivity.Wake(__instance);

    [HarmonyPrefix, HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    private static void Restore() => ResidentActivity.ResumeAll();
}
