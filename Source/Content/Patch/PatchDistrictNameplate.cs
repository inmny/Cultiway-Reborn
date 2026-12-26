using Cultiway.Content.MapModeVisuals;
using Cultiway.Content.VillageMilitary;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>行政图层使用辖区名称和人口，其他图层的城市名牌只替换地名。</summary>
internal static class PatchDistrictNameplate
{
    /// <summary>只读已划界的行政资料，绘制名牌时不创建或更改城市数据。</summary>
    /// <param name="__instance">已绑定地图对象的原版名牌。</param>
    /// <param name="pName">原版提供的名称。</param>
    /// <param name="pCount">正在绘制的区域人口。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(NameplateText), nameof(NameplateText.getStringForNameplate))]
    private static void CityLabel(NameplateText __instance, ref string pName, ref int pCount)
    {
        if (__instance.is_mini || __instance.nano_object is not City city || city.data == null) return;
        if (DistrictOverlay.Current.plate == __instance)
        {
            pName = DistrictOverlay.Current.name;
            pCount = DistrictOverlay.Current.population;
            return;
        }
        var state = VillageMilitaryService.FindCachedState(city.id);
        if (state?.Policy.Administration.Enabled == true) pName = state.Districts.Label(pName);
    }
}
