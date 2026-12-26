using System.Linq;
using ai.behaviours;
using Cultiway.Content.Administration;
using Cultiway.Content.VillageMilitary;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>原版扩地与失地检查也承认尚未连回主城的村址。</summary>
internal static class PatchDistrictColonization
{
    private static VillageMilitaryData Active(City city)
    {
        var state = VillageMilitaryService.FindCachedState(city.id);
        return state?.Policy.Administration.Enabled == true && state.Districts.Areas.Count > 1 ? state : null;
    }

    /// <summary>本地负责人仍使用居民原有职业，同时可以领取举旗任务。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.registerDecisions))]
    private static void Register(Actor __instance) => DistrictGrowth.Register(__instance);

    /// <summary>只替换举旗任务的实际落脚点，避免原版再次选中水里的中心格。步行、举旗和调试预览保持原样。</summary>
    /// <param name="pActor">领取举旗任务的负责人。</param>
    /// <param name="__result">找到岸上落脚点后继续步行。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BehActorCheckZoneTarget), nameof(BehActorCheckZoneTarget.execute))]
    private static bool Grow(Actor pActor, ref BehResult __result)
    {
        if (DistrictGrowth.Active(pActor.city) is not { } growth) return true;
        pActor.beh_tile_target = growth.Choose(pActor);
        __result = pActor.beh_tile_target == null ? BehResult.Stop : BehResult.Continue;
        return false;
    }

    /// <summary>只领取本次行程指定的区块，不触发扩张主义额外吞并周围八块。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(BehClaimZoneForCityActorBorder), nameof(BehClaimZoneForCityActorBorder.tryClaimZone))]
    private static bool Finish(Actor pActor, ref BehResult __result)
    {
        if (DistrictGrowth.Active(pActor.city) is not { } growth) return true;
        __result = growth.Finish(pActor) ? BehResult.Continue : BehResult.Stop;
        return false;
    }

    /// <summary>无房的新村也从驻地开始检查连通性。仅把有居民的村址所在片区并入保留清单。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(CityZoneAbandon), nameof(CityZoneAbandon.startCheckingFromBuildings))]
    private static void KeepSettlements(CityZoneAbandon __instance, City pCity)
    {
        if (Active(pCity) is not { } state) return;
        var map = state.Districts;
        var centers = map.Homes.Values.Distinct().Select(id => map.Get(id)).Where(v => v?.Level == 0)
            .Select(v => World.world.zone_calculator.getZoneByID(v.Center)).Where(z => z?.city == pCity).ToList();
        foreach (var zone in centers)
            if (zone.centerTile.region != null) __instance.startWaveFromTile(zone.centerTile, pCity);
        var parts = __instance._split_areas;
        if (parts.Count < 2) return;
        var largest = parts.OrderByDescending(p => p.Count).First();
        for (int i = parts.Count - 1; i >= 0; i--)
        {
            var part = parts[i];
            if (part == largest || !centers.Any(part.Contains)) continue;
            foreach (var zone in part) largest.Add(zone);
            parts.RemoveAt(i);
            part.Dispose();
        }
    }
}
