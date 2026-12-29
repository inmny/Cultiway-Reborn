using System.Collections.Generic;
using Cultiway.Content;
using Cultiway.Utils.Extension;
using HarmonyLib;

namespace Cultiway.Patch;

internal static class PatchCity
{
    private const int SkavenMinRats = 5;
    private const float SkavenBlightSpawnChance = 0.13f;
    /// <summary>只记录无人村庄本轮收缩前的范围，恢复人口或换世界即失效。</summary>
    private static readonly Dictionary<City, DestroyedCityState> Abandoned = new();

    private sealed class DestroyedCityState
    {
        public WorldTile CenterTile;
        public HashSet<TileZone> Zones;
    }

    /// <summary>给中立村庄派发入城任务前，沿用村庄的资格检查。</summary>
    public static void SpecialPatch()
    {
        PatchMapBox.RegisterActionOnClearWorld(Abandoned.Clear);
        var decision = AssetManager.decisions_library.get("check_join_city");
        var originalCheck = decision.action_check_launch;
        decision.action_check_launch = actor =>
        {
            var city = actor.current_zone?.city;
            return (city == null || !city.isNeutral() || city.isPossibleToJoin(actor)) && originalCheck(actor);
        };
    }

    /// <summary>接管中立村庄的单位须已有文明国家，或拥有可用于建国的文明模板。</summary>
    /// <param name="__instance">单位准备加入的村庄。</param>
    /// <param name="pActor">准备入城的单位。</param>
    /// <param name="__result">原版给出的入城资格。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(City), nameof(City.isPossibleToJoin))]
    private static void CheckNeutralCityAdmission(City __instance, Actor pActor, ref bool __result)
    {
        if (!__result || !__instance.isNeutral()) return;
        var current = pActor.kingdom?.asset;
        var civilization = pActor.asset?.kingdom_id_civilization;
        __result = current != null && (current.civ ||
            (!string.IsNullOrEmpty(civilization) && AssetManager.kingdoms.get(civilization)?.civ == true));
    }

    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.Dispose))]
    private static void Dispose_prefix(City __instance)
    {
        var ce = __instance.GetExtend();
        ce.Dispose();
    }

    /// <summary>原版在领土归零后才删除村庄，因此必须在荒村失去地块前记录村域。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.removeZone))]
    private static void RememberAbandonedCity(City __instance, TileZone pZone)
    {
        if (pZone?.city != __instance || Abandoned.ContainsKey(__instance) || __instance.hasUnits()) return;
        Abandoned[__instance] = new DestroyedCityState
        {
            CenterTile = __instance.getTile(),
            Zones = new HashSet<TileZone>(__instance.zones)
        };
    }

    /// <summary>恢复居民或重新扩张后，下次弃村按新的村域计算。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(City), nameof(City.eventUnitAdded))]
    private static void ForgetAbandonedCity(City __instance, Actor pActor)
    {
        if (!pActor.asset.is_boat) Abandoned.Remove(__instance);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.addZone))]
    private static void ForgetOnExpansion(City __instance, TileZone pZone)
    {
        if (pZone?.city != __instance) Abandoned.Remove(__instance);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CityManager), nameof(CityManager.removeObject))]
    private static void RemoveObject_prefix(City pObject, out DestroyedCityState __state)
    {
        __state = null;
        Plots.FillDestroyedCityMoats(pObject);
        if (pObject == null || !Abandoned.TryGetValue(pObject, out var state)) return;
        Abandoned.Remove(pObject);
        if (pObject.zones.Count == 0 && !pObject.hasUnits()) __state = state;
    }

    /// <summary>只在原版确认灭村后抽一次。附近活鼠须在原村域内，已被别村接管的地块不算。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(CityManager), nameof(CityManager.removeObject))]
    private static void RemoveObject_postfix(City pObject, DestroyedCityState __state)
    {
        if (__state == null || pObject.isAlive() || pObject.zones.Count != 0) return;
        __state.Zones.RemoveWhere(zone => zone == null || zone.city != null);
        if (!HasRatColony(__state.Zones) || !Randy.randomChance(SkavenBlightSpawnChance)) return;

        var site = FindSkavenBlightSite(__state);
        if (site != null) World.world.buildings.addBuilding(Buildings.SkavenBlight, site);
    }

    /// <summary>只检查原版普通鼠的存活个体，不把鼠人、鼠王或变身外观算进鼠群。</summary>
    private static bool HasRatColony(HashSet<TileZone> zones)
    {
        var rats = AssetManager.actor_library.get("rat");
        if (rats == null || zones.Count == 0) return false;
        int count = 0;
        foreach (Actor rat in rats.units)
        {
            if (rat == null || rat.asset != rats || !rat.isAlive() || rat.isRekt() ||
                !zones.Contains(rat.current_tile?.zone)) continue;
            if (++count >= SkavenMinRats) return true;
        }
        return false;
    }

    private static WorldTile FindSkavenBlightSite(DestroyedCityState state)
    {
        var building = Buildings.SkavenBlight;
        var site = state.CenterTile;
        if (site != null && state.Zones.Contains(site.zone) && CanBuildSkavenBlight(site, building)) return site;

        var bestDistance = int.MaxValue;
        site = null;
        foreach (var zone in state.Zones)
        {
            if (zone == null) continue;
            foreach (var tile in zone.tiles)
            {
                if (!CanBuildSkavenBlight(tile, building)) continue;

                var distance = state.CenterTile == null
                    ? 0
                    : Toolbox.SquaredDistTile(state.CenterTile, tile);
                if (distance >= bestDistance) continue;

                bestDistance = distance;
                site = tile;
            }
        }
        return site;
    }

    private static bool CanBuildSkavenBlight(WorldTile tile, BuildingAsset building)
    {
        if (tile == null || building == null || !World.world.buildings.canBuildFrom(tile, building, null)) return false;
        // 疫巢占地比一个区块大，边缘也不能压到邻村。
        var size = building.fundament;
        for (int x = 0; x < size.width; x++)
        for (int y = 0; y < size.height; y++)
            if (World.world.GetTile(tile.x - size.left + x, tile.y - size.bottom + y)?.zone?.city != null) return false;
        return true;
    }
}
