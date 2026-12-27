using Cultiway.Content.Autonomy;
using HarmonyLib;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Patch;

/// <summary>只从明确允许省去实体返回值的自然出生入口分流。手动创造、神迹和具名出生保持原行为。</summary>
internal static class PatchResidentActivity
{
    /// <summary>已有整船在途乘客时，原版调度继续寻找其他空船。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(life.taxi.TaxiManager), nameof(life.taxi.TaxiManager.getNewRequestForBoat))]
    private static bool FreeBoat(Actor pBoatActor) => PopulationRegister.ReservedSeats(pBoatActor.id) == 0;

    /// <summary>实验记录出生以外的直接创建，不把放置、生成或复活混进自然生育。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.createNewUnit))]
    private static void Created(Actor __result)
    {
        if (Testing.SimulationLab.Active is { } lab && __result?.asset?.civ == true)
            lab.Flow("vital.created");
    }

    /// <summary>原版向城市补入的移民不经过出生入口。只计城市一次，不重复计国家。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(City), nameof(City.increaseMigrants))]
    private static void Migrated(City __instance)
    {
        if (Testing.SimulationLab.Active is { } lab && __instance.isAlive()) lab.Flow("vital.migrated");
    }

    /// <summary>读回实体与名册还原均使用此入口，交接另由名册记录。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.loadObject))]
    private static void Loaded(Actor __result)
    {
        if (Testing.SimulationLab.Active is { } lab && __result?.asset?.civ == true)
            lab.Flow("vital.loaded");
    }

    /// <summary>入屋和交工产生候选，统一在下一次模拟边界检查。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.stayInBuilding))]
    [HarmonyPatch(typeof(Actor), nameof(Actor.endJob))]
    private static void Finished(Actor __instance) => PopulationRegister.ReadyToLeave(__instance);

    /// <summary>保留原版首都可达性与选址，只复查原版人数判定为未自立的城镇。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehKingCheckNewCityFoundation), "hasCitiesWithoutPopulation")]
    private static void Expansion(Kingdom pKingdom, ref bool __result)
    {
        if (!__result || pKingdom.capital?.getTile() is not { } capital) return;
        foreach (var city in pKingdom.getCities())
            if (city.countUnits() <= 30 && city.getTile() is { } tile && tile.reachableFrom(capital) &&
                PopulationRegister.NeedsSettlers(city)) return;
        __result = false;
    }

    /// <summary>新城实际建立后才为它预留开拓人手。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehKingCheckNewCityFoundation), "moveSomeUnitsToNewCity")]
    private static void Settlement(City pNewCity, City pFromCity) => PopulationRegister.FoundSettlement(pFromCity, pNewCity);

    [HarmonyPrefix, HarmonyPatch(typeof(BabyMaker), "newImmediateBabySpawn")]
    private static bool Immediate(Actor pParent1, Actor pParent2) => !PopulationRegister.TryBirth(pParent1, pParent2, immediate: true);

    [HarmonyPostfix, HarmonyPatch(typeof(BabyMaker), nameof(BabyMaker.makeBaby))]
    private static void Gift(Actor __result, Actor pParent1, Actor pParent2)
    {
        if (__result?.asset?.civ == true) Testing.SimulationLab.Active?.Flow("vital.born.native");
        PopulationRegister.BirthGift(__result, pParent1, pParent2);
    }

    /// <summary>保留母亲分娩、营养支出和多胎机会。后续孩子失去资格时回到原版出生。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(BabyMaker), nameof(BabyMaker.makeBabyFromPregnancy))]
    private static bool Delivery(Actor pActor)
    {
        if (!pActor.hasLover() || !PopulationRegister.TryBirth(pActor, pActor.lover)) return true;
        Actor other = pActor.lover;
        pActor.birthEvent();
        float chance = .5f;
        for (int i = 0; i < (int)pActor.stats["birth_rate"] && Fortune.Chance(pActor.GetExtend(), FortuneUse.Growth, chance); i++)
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
        int added = PopulationRegister.AdditionalBeds(__instance);
        __instance.status.housing_total += added;
        __instance.status.housing_free = System.Math.Max(0, __instance.status.housing_total - __instance.status.population);
        __instance.status.housing_occupied = __instance.status.housing_total - __instance.status.housing_free;
        int residents = PopulationRegister.Count(__instance);
        if (residents == 0) return;
        int adults = PopulationRegister.Adults(__instance);
        __instance.status.population += residents;
        __instance.status.population_adults += adults;
        __instance.status.population_children += residents - adults;
        int additional = System.Math.Min(__instance.status.housing_free, residents);
        __instance.status.housing_free -= additional;
        __instance.status.housing_occupied += additional;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.destroyCity))]
    private static void Disband(City __instance) => PopulationRegister.Disband(__instance);

    /// <summary>普通火灾也可引起受伤和疏散，多次点燃同一格只登记一份。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), "startFire")]
    private static void Fire(WorldTile __instance, bool __result)
    {
        if (__result) PopulationRegister.WarnFire(__instance);
    }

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
