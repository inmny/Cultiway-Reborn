using ai;
using ai.behaviours;
using Cultiway.Content.Administration;
using HarmonyLib;
using strings;

namespace Cultiway.Content.Patch;

/// <summary>住房和普通生产就近安排，未划界时保留原流程。</summary>
internal static class PatchDistrictResidents
{
    /// <summary>优先分配户籍所在驻地的空床，不拆散已有住户。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(BehFindHouse), nameof(BehFindHouse.execute))]
    private static bool FindHome(Actor pActor, ref BehResult __result)
    {
        if (pActor.city == null || pActor.hasHouse() ||
            VillageMilitary.VillageMilitaryService.FindCachedState(pActor.city.id) is not { } state ||
            !state.Policy.Administration.Enabled || state.Districts.Areas.Count < 2 ||
            !VillageDuties.VillageDutyService.IsResident(pActor)) return true;
        var office = DistrictSettlement.Home(pActor, out var local);
        if (office == null)
        {
            // 先等新居民随家庭登记，防止原版抢先把人安置到全城第一张空床。
            __result = BehResult.Stop;
            return false;
        }
        var houses = pActor.city.getBuildingListOfType(S_BuildingType.type_house);
        if (houses == null) { __result = BehResult.Stop; return false; }
        Building best = null;
        int distance = int.MaxValue;
        foreach (var house in houses)
        {
            if (!DistrictSettlement.Available(house, pActor.current_tile) ||
                !local.Offices.TryGetValue(house.current_tile.zone.id, out var owner) || owner != office) continue;
            int d = Toolbox.SquaredDistTile(pActor.current_tile, house.current_tile);
            if (d >= distance) continue;
            best = house;
            distance = d;
        }
        if (best == null)
        {
            // 全城共用物资，空床按驻地分配。跨驻地迁居由整户安置流程处理。
            __result = BehResult.Stop;
            return false;
        }
        pActor.setHomeBuilding(best);
        pActor.changeHappiness("just_found_house", best.asset.housing_happiness);
        __result = BehResult.Continue;
        return false;
    }

    /// <summary>砍树、采矿和采食先在本地找目标，本地没有可采资源时再沿用全城搜索。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(ActorTool), nameof(ActorTool.findNewTargetInZones))]
    private static bool FindWork(Actor pActor, string pType, ref Building __result)
    {
        var list = pType switch
        {
            "type_tree" => BuildingList.Trees,
            "type_mineral" => BuildingList.Minerals,
            "type_fruits" => BuildingList.Food,
            "type_flower" or "type_vegetation" => BuildingList.Flora,
            "type_hive" => BuildingList.Hives,
            "type_poop" => BuildingList.Poops,
            _ => BuildingList.Civs
        };
        if (list == BuildingList.Civs || DistrictSettlement.Home(pActor, out var local) is not { } office) return true;
        int distance = int.MaxValue;
        foreach (var zone in pActor.city.zones)
        {
            if (!local.Offices.TryGetValue(zone.id, out var owner) || owner != office ||
                zone.getHashset(list) is not { } resources) continue;
            foreach (var item in resources)
            {
                var asset = item.asset;
                if (item.current_tile.isTargeted() || !item.isSameIslandAs(pActor) ||
                    asset.building_type == BuildingType.Building_Tree && !asset.can_be_chopped_down ||
                    asset.building_type is BuildingType.Building_Fruits or BuildingType.Building_Tree &&
                    !item.hasResourcesToCollect()) continue;
                int d = Toolbox.SquaredDistTile(pActor.current_tile, item.current_tile);
                if (d >= distance) continue;
                __result = item;
                distance = d;
            }
        }
        return __result == null;
    }
}
