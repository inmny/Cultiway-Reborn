using ai.behaviours;
using Cultiway.Content.Territories;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>只干预自动建国、自动扩地与年度迁居，保留玩家神力及原版叛乱逻辑。</summary>
internal static class PatchSettlement
{
    /// <summary>建村、随迁亲属和小村支援共用原版资格检查，外出到其他世界的人保留原籍。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehKingCheckNewCityFoundation), nameof(BehKingCheckNewCityFoundation.isPossibleToMoveUnitToCity))]
    private static void CheckResident(Actor pUnit, ref bool __result)
    {
        if (__result && ModClass.I.SubWorldManager?.IsAway(pUnit) == true) __result = false;
    }

    /// <summary>执行时再次核对国家冷却、迁居需求和派出城市，防止同时排队的任务连续建村。</summary>
    /// <param name="__instance">当前建城任务。</param>
    /// <param name="pActor">发起殖民的国王或城主。</param>
    /// <param name="__result">本次是否成功建村。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BehKingCheckNewCityFoundation), nameof(BehKingCheckNewCityFoundation.execute))]
    private static bool FoundColony(BehKingCheckNewCityFoundation __instance, Actor pActor, ref BehResult __result)
    {
        __result = Config.game_loaded && !Config.worldLoading
            ? ColonyService.TryFound(__instance, pActor)
            : BehResult.Stop;
        return false;
    }

    /// <summary>就地建村的任务排队后，其他居民可能已经建成了首村。</summary>
    /// <param name="pActor">准备就地建村的居民。</param>
    /// <param name="__result">已有村庄时停止本次自动建村。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BehCheckBuildCity), nameof(BehCheckBuildCity.execute))]
    private static bool BuildHere(Actor pActor, ref BehResult __result)
    {
        if (!Config.game_loaded || Config.worldLoading || ColonyService.CanFoundLocally(pActor)) return true;
        __result = BehResult.Stop;
        return false;
    }

    /// <summary>在游民尝试新建首村之前检查同行者。</summary>
    /// <param name="pActor">尝试建国的游民。</param>
    /// <param name="__result">未建国时也正常结束本次尝试。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BehCheckStartCivilization), nameof(BehCheckStartCivilization.execute))]
    private static bool Start(Actor pActor, ref BehResult __result)
    {
        __result = BehResult.Continue;
        if (!Config.game_loaded || Config.worldLoading) return true;
        if (!SettlementRules.TrySettle(pActor)) return false;

        // 原版会把建村点直接送给同岛邻城，绕过常规扩地检查。定制领地不走这条路径。
        if (TerritoryService.Get(pActor.current_zone) != null) return true;
        foreach (var zone in pActor.current_zone.neighbours)
        {
            if (zone.city?.getTile() is { } tile && tile.isSameIsland(pActor.current_tile))
                return SettlementSupport.CanExpand(zone.city);
        }
        return true;
    }

    /// <summary>接管中立城也会建立新国家，已有国家的居民和普通投靠仍走原版。</summary>
    /// <param name="pActor">准备入城的单位。</param>
    /// <param name="__state">需要在成功后收编同伴的中立城。</param>
    /// <param name="__result">资格不足时停止本次接管。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BehJoinCity), nameof(BehJoinCity.execute))]
    private static bool Join(Actor pActor, out City __state, ref BehResult __result)
    {
        __state = null;
        var city = pActor.current_zone.city;
        if (!Config.game_loaded || Config.worldLoading || city == null || !city.isNeutral() ||
            pActor.isKingdomCiv() || !city.isPossibleToJoin(pActor)) return true;
        if (!SettlementRules.TrySettle(pActor))
        {
            __result = BehResult.Stop;
            return false;
        }
        __state = city;
        return true;
    }

    /// <summary>接管中立城成功后，按原版首村规则让附近同族加入。</summary>
    /// <param name="pActor">建国者。</param>
    /// <param name="__state">接管前的中立城。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BehJoinCity), nameof(BehJoinCity.execute))]
    private static void Recruit(Actor pActor, City __state)
    {
        if (__state != null && pActor.city == __state && !__state.isNeutral())
            __state.convertSameSpeciesAroundUnit(pActor);
    }

    /// <summary>复用原版新年回调，不增加逐帧人口扫描。</summary>
    /// <param name="__instance">本年更新的国家。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(Kingdom), nameof(Kingdom.updateAge))]
    private static void NewYear(Kingdom __instance)
    {
        if (Config.game_loaded && !Config.worldLoading) SettlementSupport.UpdateYear(__instance);
    }

    /// <summary>拦在边境争夺移除原归属之前，避免丢失领地。</summary>
    /// <param name="pCity">准备夺取邻国地块的村庄。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBorderSteal), nameof(CityBehBorderSteal.tryStealZone))]
    private static bool Steal(City pCity) => SettlementSupport.CanExpand(pCity);
}
