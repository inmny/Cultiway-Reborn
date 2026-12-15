using System.Collections.Generic;
using System.Reflection.Emit;
using Cultiway.Content.Autonomy;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>只改展示用计数和确认选择的调用点。原版遍历实体时仍使用真实数组长度。</summary>
internal static class PatchResidentView
{
    [HarmonyTranspiler, HarmonyPatch(typeof(NameplateText), "showTextCity")]
    [HarmonyPatch(typeof(NameplateText), "showTextKingdom")]
    [HarmonyPatch(typeof(StatsWindow), "showStatsMetaCity")]
    [HarmonyPatch(typeof(StatsWindow), "showStatsMetaKingdom")]
    [HarmonyPatch(typeof(StatsMetaRowsContainer), "showStatsMetaCity")]
    [HarmonyPatch(typeof(StatsMetaRowsContainer), "showStatsMetaKingdom")]
    [HarmonyPatch(typeof(CityStatsElement), "showContent", MethodType.Enumerator)]
    [HarmonyPatch(typeof(KingdomStatsElement), "showContent", MethodType.Enumerator)]
    private static IEnumerable<CodeInstruction> Display(IEnumerable<CodeInstruction> code)
    {
        foreach (var instruction in code)
        {
            if (instruction.opcode == OpCodes.Callvirt && instruction.operand is System.Reflection.MethodInfo method &&
                method.Name == nameof(City.getPopulationPeople))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(PatchResidentView), nameof(DisplayedCount));
            }
            yield return instruction;
        }
    }

    /// <summary>原版世界统计、底栏和年度文明人口共享同一入口。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.getCivWorldPopulation))]
    private static void Census(MapBox __instance, ref int __result)
    {
        if (__instance != World.world || __instance.cities == null || __instance.map_stats == null) return;
        long total = __result + PopulationRegister.DisplacedCount() + PopulationRegister.DomainCount();
        foreach (var town in __instance.cities.list) if (town.isAlive()) total += PopulationRegister.Count(town);
        __result = (int)System.Math.Min(int.MaxValue, total);
    }

    private static int DisplayedCount(object owner)
    {
        if (owner is City city) return PopulationRegister.Residents(city);
        var kingdom = (Kingdom)owner;
        int count = kingdom.getPopulationPeople();
        foreach (var town in kingdom.cities) count += PopulationRegister.Count(town);
        return count;
    }

    /// <summary>原版每次上传前合入人流，沿用其脏格清除和刷新节奏。</summary>
    [HarmonyTranspiler, HarmonyPatch(typeof(UnitLayer), "UpdateDirty")]
    private static IEnumerable<CodeInstruction> Paint(IEnumerable<CodeInstruction> code)
    {
        foreach (var instruction in code)
        {
            if (instruction.Calls(AccessTools.Method(typeof(MapLayer), "updatePixels")))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(MapLayer), "pixels"));
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(UnitLayer), "prevTiles"));
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PopulationRegister), nameof(PopulationRegister.Map)));
            }
            yield return instruction;
        }
    }

    /// <summary>原版选人、检查神力走同一套优先级。只查鼠标位置的工具不会产生人物。</summary>
    [HarmonyTranspiler, HarmonyPatch(typeof(PlayerControl), "checkClickTouchInspectSelect")]
    [HarmonyPatch(typeof(ActionLibrary), nameof(ActionLibrary.inspectUnit))]
    private static IEnumerable<CodeInstruction> Inspect(IEnumerable<CodeInstruction> code)
    {
        foreach (var instruction in code)
        {
            if (instruction.Calls(AccessTools.Method(typeof(MapBox), nameof(MapBox.getActorNearCursor))))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(PatchResidentView), nameof(AtCursor));
            }
            yield return instruction;
        }
    }

    private static Actor AtCursor(MapBox world) => PopulationRegister.Select(world.getMousePos(), world.getActorNearCursor());
}
