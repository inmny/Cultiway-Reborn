using System.Collections.Generic;
using System.Reflection.Emit;
using Cultiway.Content.Autonomy;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>只改展示用计数和确认选择的调用点。原版遍历实体时仍使用真实数组长度。</summary>
internal static class PatchResidentView
{
    /// <summary>原版世界统计、底栏和年度文明人口共享同一入口。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.getCivWorldPopulation))]
    private static void Census(MapBox __instance, ref int __result)
    {
        if (__instance != World.world || __instance.cities == null || __instance.map_stats == null) return;
        __result = PopulationRegister.WithResidents(__result);
    }

    private const string SavedExtra = "Cultiway.Residents.SavedCount";

    [HarmonyPostfix, HarmonyPatch(typeof(SavedMap), nameof(SavedMap.create))]
    private static void SavedPopulation(SavedMap __instance)
    {
        int extra = PopulationRegister.WithResidents(0);
        var stats = __instance.mapStats;
        stats.custom_data ??= new SaveCustomData();
        stats.custom_data.set(SavedExtra, extra);
    }

    /// <summary>旧地图也可能在另一张地图运行时重建缩略信息，只读这份存档自己的数。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(SavedMap), nameof(SavedMap.getMeta))]
    private static void SavedSummary(MapMetaData __result)
    {
        if (__result?.mapStats?.custom_data == null) return;
        __result.mapStats.custom_data.get(SavedExtra, out int extra, 0);
        __result.population += extra;
        __result.units += extra;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SelectedKingdom), "showStatsGeneral")]
    private static void SelectedCountry(SelectedKingdom __instance, Kingdom pKingdom)
    {
        __instance.setIconValue("i_population", PopulationRegister.DisplayedCount(pKingdom));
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
