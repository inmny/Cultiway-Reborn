using Cultiway.UI;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>把原版的族群和地区外观编辑窗口接到共用窗口外置入口。</summary>
internal static class PatchNativeWindowCustomization
{
    [HarmonyPostfix, HarmonyPatch(typeof(CustomizeWindow), "OnEnable")]
    private static void CustomizeWindowEnabled(CustomizeWindow __instance)
    {
        UiInkVolume.AttachNativeWindow(__instance?.transform.Find("Background"));
    }
}
