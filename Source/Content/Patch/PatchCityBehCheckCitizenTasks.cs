using System.Collections.Generic;
using System.Reflection.Emit;
using ai.behaviours;
using HarmonyLib;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Patch;

internal static class PatchCityBehCheckCitizenTasks
{
    /// <summary>原版从果树列表统计蜂巢。分配职业前按真实蜂巢及养蜂需求更正。</summary>
    /// <param name="pCity">本轮分工的村庄。</param>
    /// <param name="pTasks">原版与职业规划共用的岗位需求。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(CityBehCheckCitizenTasks), nameof(CityBehCheckCitizenTasks.countResources))]
    private static void CountHives(City pCity, CityTasksData pTasks) =>
        pTasks.hives = VillageDuties.VillageApiary.Jobs(pCity);

    // 原版按可派工人数循环，任务已满后仍会尝试两倍人数。名册劳力已按月分工。
    // 只改原版分派行为的读取口径，保留统计、住房、粮食需求的全体人口。
    [HarmonyTranspiler, HarmonyPatch(typeof(CityBehCheckCitizenTasks), nameof(CityBehCheckCitizenTasks.execute))]
    private static IEnumerable<CodeInstruction> AssignableAdults(IEnumerable<CodeInstruction> instructions) =>
        ReadActors(instructions);

    [HarmonyTranspiler, HarmonyPatch(typeof(CityBehCheckCitizenTasks), "getPossibleWarriors")]
    private static IEnumerable<CodeInstruction> RecruitableAdults(IEnumerable<CodeInstruction> instructions) =>
        ReadActors(instructions);

    private static IEnumerable<CodeInstruction> ReadActors(IEnumerable<CodeInstruction> instructions)
    {
        var field = AccessTools.Field(typeof(CityStatus), nameof(CityStatus.population_adults));
        var count = AccessTools.Method(typeof(PatchCityBehCheckCitizenTasks), nameof(Available));
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.LoadsField(field)) continue;
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Call, count);
        }
    }

    private static int Available(int adults, City city) => Autonomy.PopulationRegister.Count(city) == 0 && adults <= city.units.Count ? adults :
        System.Math.Max(0, city.getPopulationPeople() - city.countPopulationChildren());

    [Hotfixable]
    [HarmonyPostfix]
    [HarmonyPatch(typeof(CityBehCheckCitizenTasks), nameof(CityBehCheckCitizenTasks.execute))]
    private static void execute_postfix(CityBehCheckCitizenTasks __instance, City pCity)
    {
        if (!DebugConfig.isOn(DebugOption.SystemCityTasks)) return;
        if (__instance._citizens_left <= 0) return;

        global::CitizenJobs jobs_container = pCity.jobs;
        __instance.addToJob(CitizenJobs.HerbCollector, jobs_container, 1, 1);
    }
}
