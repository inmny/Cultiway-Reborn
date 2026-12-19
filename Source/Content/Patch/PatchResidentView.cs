using System.Collections.Generic;
using System.Reflection.Emit;
using Cultiway.Content.Autonomy;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>只改展示用计数和确认选择的调用点。原版遍历实体时仍使用真实数组长度。</summary>
internal static class PatchResidentView
{
    /// <summary>原版回收装备只清除人物引用。重复载入后，复用旧仓库物件的离线装备仍会指向上一张图的城市。</summary>
    /// <param name="__instance">即将归还对象池的物件。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(Item), nameof(Item.Dispose))]
    private static void ForgetStorage(Item __instance)
    {
        __instance._city = null;
        __instance.city_has_it = false;
    }

    /// <summary>城外或室内休息期间，装备随所属人物保存。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Item), nameof(Item.isReadyForRemoval))]
    private static void ProtectEquipment(Item __instance, ref bool __result)
    {
        if (__result && __instance.data != null && PopulationRegister.HeldEquipment(__instance.id)) __result = false;
    }

    /// <summary>配偶暂时离场时仍保有婚姻关系，避免原版把空指针当作可以另结新欢。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.canFallInLoveWith))]
    private static void RespectSpouse(Actor __instance, Actor pTarget, ref bool __result)
    {
        if (__result && (Autonomy.PopulationRegister.SpouseOf(__instance.id) > 0 || Autonomy.PopulationRegister.SpouseOf(pTarget.id) > 0))
            __result = false;
    }

    /// <summary>原版世界统计、底栏和年度文明人口共享同一入口。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.getCivWorldPopulation))]
    private static void Census(MapBox __instance, ref int __result)
    {
        if (__instance != World.world || __instance.cities == null || __instance.map_stats == null) return;
        __result = PopulationRegister.WithResidents(__result + PopulationRegister.PendingChange(true));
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
    [HarmonyPatch(typeof(PlayerControl), "getActorTargetNearCursor")]
    [HarmonyPatch(typeof(PowerLibrary), "fingerFlick")]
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

    /// <summary>沿用原版的神力、界面、附体与地图条件。只接管最终脚点，原版继续推进动画。</summary>
    private static bool marker;
    private static Vector2 foot;
    private static float size;

    [HarmonyPrefix, HarmonyPatch(typeof(UnitSelectionEffect), nameof(UnitSelectionEffect.visibleCheck))]
    private static void ResetMarker()
    {
        marker = false;
        queried = false;
    }

    private static bool queried;

    [HarmonyPostfix, HarmonyPatch(typeof(UnitSelectionEffect), nameof(UnitSelectionEffect.visibleCheck))]
    private static void LeaveMarker()
    {
        if (!queried) PopulationRegister.LeaveCursor();
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CursorTooltipHelper), "updateGameplayTooltip")]
    private static bool Describe(ref bool __result)
    {
        if (UnitSelectionEffect.last_actor != null || !PopulationRegister.DescribeResident()) return true;
        __result = true;
        return false;
    }

    /// <summary>聚焦与附体只在原版快捷键真正请求目标时接手。</summary>
    internal static void BindSelection(HotkeyAsset key)
    {
        var action = key?.just_pressed_action;
        if (action == null) return;
        key.just_pressed_action = hotkey =>
        {
            choosing = true;
            try { action(hotkey); }
            finally { choosing = false; }
        };
    }

    private static bool choosing;

    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.getActorNearCursor))]
    private static void ChooseResident(MapBox __instance, ref Actor __result)
    {
        if (choosing) __result = PopulationRegister.Select(__instance.getMousePos(), __result);
    }

    /// <summary>刷子扫过的个人直接交给原版磁铁，单步限制新实体数。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Magnet), "pickupUnits")]
    private static void Carry(Magnet __instance, WorldTile pTile, HashSet<Actor> ____magnet_units,
        ref bool ____has_units, ref float ____picked_up_multiplier)
    {
        if (!MapBox.isRenderGameplay()) return;
        int remaining = 8;
        foreach (var offset in Config.current_brush_data.pos)
        {
            var tile = World.world.GetTile(pTile.x + offset.x, pTile.y + offset.y);
            var actor = PopulationRegister.Lift(tile);
            if (actor == null || !____magnet_units.Add(actor)) continue;
            actor.cancelAllBeh();
            __instance.magnet_units.Add(actor);
            actor.is_in_magnet = true;
            ____has_units = true;
            ____picked_up_multiplier = 2f;
            if (--remaining == 0) break;
        }
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(UnitSelectionEffect), nameof(UnitSelectionEffect.visibleCheck))]
    private static IEnumerable<CodeInstruction> Hover(IEnumerable<CodeInstruction> code)
    {
        foreach (var instruction in code)
        {
            if (instruction.Calls(AccessTools.Method(typeof(MapBox), nameof(MapBox.getActorNearCursor))))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(PatchResidentView), nameof(Observe));
            }
            yield return instruction;
        }
    }

    private static Actor Observe(MapBox world)
    {
        var actor = world.getActorNearCursor();
        queried = !ControllableUnit.isControllingUnit();
        marker = queried && PopulationRegister.Observe(world.getMousePos(), actor, out foot, out size);
        return marker ? null : actor;
    }

    /// <summary>同一个原版光圈在两类人物间交替时，始终只画一次。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(UnitSelectionEffect), nameof(UnitSelectionEffect.setVisible))]
    private static bool PositionMarker(UnitSelectionEffect __instance, bool pVisible, ref bool ____is_visible)
    {
        if (!marker || pVisible) return true;
        marker = false;
        if (!____is_visible) __instance.gameObject.SetActive(true);
        ____is_visible = true;
        __instance.transform.position = foot;
        __instance.transform.localScale = new Vector3(size, size, 1);
        return false;
    }
}
