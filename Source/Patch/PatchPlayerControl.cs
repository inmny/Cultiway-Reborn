using Cultiway.Content.UI.VillageDuties;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>避免布阵、小世界和外围空白处的操作同时触发主世界的神力和选人。</summary>
internal static class PatchPlayerControl
{
    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), "updateControls")]
    private static bool updateControls_prefix(PlayerControl __instance)
    {
        if (BattleMapControl.ConsumesInput)
        {
            __instance._cached_mouse_tile_pos = __instance.getMouseTilePos();
            return false;
        }
        if (ModClass.I?.SubWorldManager == null || !ModClass.I.SubWorldManager.RouteWorldInput()) return true;
        AssetManager.hotkey_library.checkHotKeyActions();
        return false;
    }
}
