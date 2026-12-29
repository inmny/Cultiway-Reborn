using System.Linq;
using Cultiway.Content.UI.VillageDuties;
using Cultiway.Content.UI.KingdomPolicies;
using Cultiway.Content.VillageDuties;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.VillageMilitary;
using Cultiway.Utils.Extension;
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
        var groups=__instance.showStatRow("Cultiway.Org.Directory","查看与筹建",pIconPath:"iconVillages");
        groups.on_click_value=()=>UI.Organizations.WindowAssociations.Open(city.id);
        var works = VillageMilitaryService.FindCachedState(city.id)?.Industry;
        if (works == null) return;
        if (works.Tower>0 && World.world.buildings.get(works.Tower)?.isNormal()==true)
        {
            string state = works.Wear>=60 ? "Broken" : works.Store==0 ? "Stopped" : "Charge";
            __instance.showStatRow("Cultiway.Village.Works",WindowVillageDuties.F(state,works.Store,works.Products),pIconPath:"iconVillages");
        }
        foreach (var art in works.Arts.OrderByDescending(a=>a.Work==works.Etching)
                     .ThenByDescending(a=>a.Last).Take(3))
        {
            if (!SpellV4Catalog.TryGet(art.Work,out var spell)) continue;
            string progress = art.Keepers==0 && art.Book>0 ? "Archived" :
                art.Lost ? art.Trials>0 ? "Testing" : "Missing" : art.Uncertain && art.Keepers==0 ? "UnknownCraft" :
                art.Returns>0 ? "Recovered" : art.Equipped ? "Equipped" : "Known";
            __instance.showStatRow("Cultiway.Village.Tradition",spell.Label.Localize()+" · "+WindowVillageDuties.T(progress));
        }
        if (works.Room<=0) return;
        var worlds = ModClass.I.SubWorldManager;
        var space = worlds.Worlds.FirstOrDefault(w=>w.InstanceId==works.Room);
        if (space?.Port is not { } port || port.Owner!=city.kingdom?.id) return;
        var flight = __instance.showStatRow("Cultiway.Village.Haven",
            WindowVillageDuties.F(port.Moving ? "Aloft" : "Docked",port.Fuel,port.Left+port.Right),pIconPath:"iconBoat");
        flight.on_click_value = () =>
        {
            if (worlds!=ModClass.I.SubWorldManager || !worlds.Worlds.Contains(space)) return;
            ScrollWindow.hideAllEvent(false);
            worlds.Focus(space.InstanceId);
        };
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
        var memberships=__instance.showStatRow("Cultiway.Org.Directory","所属组织",pIconPath:"iconVillages");
        memberships.on_click_value=()=>UI.Organizations.WindowAssociations.Open(actor.city?.id??0,actor.id);
    }
}
