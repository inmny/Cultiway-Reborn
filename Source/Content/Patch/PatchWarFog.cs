using System.Collections.Generic;
using System.Reflection.Emit;
using Cultiway.Content.MapModeVisuals;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>沿用原版的地图短按判定和图层切换键。</summary>
internal static class PatchWarFog
{
    /// <summary>原版排除拖动、缩放和界面操作后，才开始处理国名和地块。</summary>
    [HarmonyTranspiler, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.checkClickTouchInspectSelect))]
    private static IEnumerable<CodeInstruction> RouteClick(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var label = AccessTools.Field(typeof(NameplateManager), nameof(NameplateManager.cursor_over_text));
        foreach (var code in instructions)
        {
            yield return code;
            if (!code.LoadsField(label)) continue;
            // 保留原版取到的名牌，未接管点击时继续送入原方法。
            var resume = generator.DefineLabel();
            yield return new CodeInstruction(OpCodes.Dup);
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PatchWarFog), nameof(TrySelect)));
            yield return new CodeInstruction(OpCodes.Brfalse, resume);
            yield return new CodeInstruction(OpCodes.Pop);
            yield return new CodeInstruction(OpCodes.Ldc_I4_1);
            yield return new CodeInstruction(OpCodes.Ret);
            yield return new CodeInstruction(OpCodes.Nop).WithLabels(resume);
        }
    }

    /// <summary>优先使用点中的名牌，近景和远景都允许直接点领土。</summary>
    private static bool TrySelect(NameplateText label, PlayerControl control)
    {
        if (!WarFogRenderer.Active || Zones.isPowerForcedMapModeEnabled() ||
            !ModClass.I.CustomMapModeManager.TryGetRenderer(MapModes.WarFog, out WarFogRenderer renderer))
            return false;
        Kingdom country = label?.nano_object switch
        {
            Kingdom kingdom => kingdom,
            City city => city.kingdom,
            _ => control.getMouseTilePosCachedFrame()?.zone?.city?.kingdom
        };
        renderer.Select(country);
        return true;
    }

    /// <summary>在国家和村镇之间插入迷雾，其他顺序仍由原版处理。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(HotkeyLibrary), nameof(HotkeyLibrary.switchZones))]
    private static bool SwitchLayer(int pIndexChange)
    {
        if (MapModes.WarFog == null) return true;
        MetaType current = Zones.getCurrentMapBorderMode(true);
        string id;
        if (WarFogRenderer.Active)
        {
            if (pIndexChange != -1) return true;
            id = AssetManager.meta_type_library.getAsset(MetaType.Kingdom).power_option_zone_id;
        }
        else if ((current == MetaType.Kingdom && pIndexChange == 1 ||
                  current == MetaType.City && pIndexChange == -1) &&
                 ModClass.I.CustomMapModeManager.CurrMapMode == null)
            id = MapModes.WarFog.toggle_name;
        else return true;
        AssetManager.powers.get(id).toggle_action(id);
        PowerButtonSelector.instance.checkToggleIcons();
        return false;
    }
}
