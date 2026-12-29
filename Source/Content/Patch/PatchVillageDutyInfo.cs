using System.Linq;
using Cultiway.Content.UI.VillageDuties;
using Cultiway.Content.UI.KingdomPolicies;
using Cultiway.Content.VillageDuties;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>在原版村庄、军队和人物详情中提供制度与军功入口。</summary>
internal static class PatchVillageDutyInfo
{
    /// <summary>文化详情中再次点击才覆盖其他文化。窗口重建时丢弃上次选择。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(CultureWindow), nameof(CultureWindow.showStatsRows))]
    private static void CultureEntry(CultureWindow __instance)
    {
        var culture = __instance.meta_object;
        if (culture == null || !culture.isAlive()) return;
        string T(string key) => WindowKingdomPolicies.T(key);
        var row = __instance.showStatRow("Cultiway.Policies.CultureTraits", T("Sync"), pIconPath: "iconCultureList");
        Culture[] targets = null;
        row.on_click_value = () =>
        {
            if (__instance.meta_object != culture || !culture.isAlive() || World.world.cultures.get(culture.id) != culture) return;
            if (targets == null)
            {
                targets = World.world.cultures.list.Where(c => c != null && c != culture && c.isAlive()).ToArray();
                if (targets.Length > 0)
                {
                    row.value.text = string.Format(T("CultureConfirm"), targets.Length);
                    WorldTip.showNow(T("CultureScope"), false, "top", 5f);
                    return;
                }
            }
            int count = CultureTraits.SyncToCultures(culture, targets);
            targets = null;
            row.value.text = T("Sync");
            WorldTip.showNow(string.Format(T("CultureDone"), count), false, "top", 3f);
        };
    }

    /// <summary>国家详情直接进入本国政策卡。</summary>
    /// <param name="__instance">原版国家详情窗口。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(KingdomWindow), nameof(KingdomWindow.showStatsRows))]
    private static void KingdomEntry(KingdomWindow __instance)
    {
        var kingdom = __instance.meta_object;
        if (kingdom == null) return;
        var row = __instance.showStatRow("Cultiway.Policies.Title", WindowKingdomPolicies.T("Open"), pIconPath: "iconKingdomList");
        row.on_click_value = () => WindowKingdomPolicies.Open(kingdom);
    }

    /// <summary>村庄窗口始终使用当前选中村庄，刷新时覆盖单个回调。</summary>
    /// <param name="__instance">原版村庄详情窗口。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(CityWindow), nameof(CityWindow.showStatsRows))]
    private static void CityEntry(CityWindow __instance)
    {
        var city = __instance.meta_object;
        if (city == null) return;
        var row = __instance.showStatRow("Cultiway.Village.Title", WindowVillageDuties.T("Open"), pIconPath: "iconArmy");
        row.on_click_value = () => WindowVillageDuties.Open(city);
    }

    /// <summary>原版军队页面回到所属村庄的唯一军队编制。</summary>
    /// <param name="__instance">原版军队详情窗口。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(ArmyWindow), nameof(ArmyWindow.showStatsRows))]
    private static void ArmyEntry(ArmyWindow __instance)
    {
        var city = __instance.meta_object?.getCity();
        if (city == null) return;
        var row = __instance.showStatRow("Cultiway.Village.Organization", WindowVillageDuties.T("Open"), pIconPath: "iconArmy");
        row.on_click_value = () => WindowVillageDuties.Open(city, 2);
    }

    /// <summary>所有智慧居民都能查看军功，退役和特殊身份不会隐藏记录。</summary>
    /// <param name="__instance">原版人物详情窗口。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(UnitWindow), nameof(UnitWindow.showStatsRows))]
    private static void PersonalMerit(UnitWindow __instance)
    {
        var actor = __instance.actor;
        if (!VillageDutyService.IsResident(actor)) return;
        var row = __instance.showStatRow("Cultiway.Village.Merit", MilitaryMeritService.Get(actor), pIconPath: "iconKills");
        row.on_click_value = () => WindowVillageDuties.Open(actor.city, 3);
    }
}
