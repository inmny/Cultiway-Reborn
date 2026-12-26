using System.Collections.Generic;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>让遥远边陲的殖民选址从已有村庄领地边界外第十一层开始。</summary>
internal static class PatchDistantFrontier
{
    /// <summary>领地边界外禁止选址的区块层数。</summary>
    private const int ExcludedLayers = 10;

    /// <summary>同一次原版候选更新中共用的村庄领地和周边十层区块。</summary>
    private static HashSet<TileZone> excludedZones;

    /// <summary>原版重算建村地点或清理地图时，丢弃上一次的边界距离。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(CityPlaceFinder), nameof(CityPlaceFinder.clearAll))]
    private static void ClearExcludedZones() => excludedZones = null;

    /// <summary>为拥有遥远边陲特性的村庄寻找同岛殖民地。</summary>
    /// <param name="pActor">发起殖民的国王。</param>
    /// <param name="pMainCity">派出居民的村庄。</param>
    /// <param name="__result">找到的候选区块。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BehKingCheckNewCityFoundation), nameof(BehKingCheckNewCityFoundation.findZoneForCityOnTheSameIsland2))]
    private static bool FindSameIsland(Actor pActor, City pMainCity, ref TileZone __result)
        => SelectZone(pActor, pMainCity, sameIslandOnly: true, ref __result);

    /// <summary>为拥有遥远边陲特性的村庄寻找可通航抵达的殖民地。</summary>
    /// <param name="pActor">发起殖民的国王。</param>
    /// <param name="pCity">派出居民的村庄。</param>
    /// <param name="__result">找到的候选区块。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BehKingCheckNewCityFoundation), nameof(BehKingCheckNewCityFoundation.findZoneForCityOnFarIsland))]
    private static bool FindFarIsland(Actor pActor, City pCity, ref TileZone __result)
        => SelectZone(pActor, pCity, sameIslandOnly: false, ref __result);

    /// <summary>从原版候选中选择符合距离、地形和通行条件的最近区块。</summary>
    /// <param name="founder">发起殖民的国王。</param>
    /// <param name="source">派出居民的村庄。</param>
    /// <param name="sameIslandOnly">是否只查找同岛区块。</param>
    /// <param name="result">找到的候选区块。</param>
    /// <returns>是否交回原版选址。</returns>
    private static bool SelectZone(Actor founder, City source, bool sameIslandOnly, ref TileZone result)
    {
        if (!HasDistantFrontier(source)) return true;

        result = null;
        var origin = source.getTile();
        if (origin == null || source.zones.Count == 0) return false;

        var finder = World.world.city_zone_helper.city_place_finder;
        finder.recalc();
        if (finder.zones.Count == 0) return false;
        var excluded = excludedZones ??= GetExcludedZones();
        int bestDistance = int.MaxValue;
        foreach (var zone in finder.zones)
        {
            if (excluded.Contains(zone)) continue;

            var target = zone.centerTile;
            int distance = Toolbox.SquaredDistTile(origin, target);
            if (distance >= bestDistance) continue;
            bool reachable = sameIslandOnly ? target.isSameIsland(origin) : origin.reachableFrom(target);
            if (!reachable || !zone.isGoodForNewCity(founder)) continue;

            bestDistance = distance;
            result = zone;
        }
        return false;
    }

    /// <summary>判断该村庄的文化是否有遥远边陲。</summary>
    /// <param name="city">安排殖民的村庄。</param>
    private static bool HasDistantFrontier(City city) =>
        city.hasCulture() && city.culture.hasTrait(CultureTraits.DistantFrontierId);

    /// <summary>从各村庄领地同时向外数十层，水面也计入区块距离。</summary>
    /// <returns>所有村庄领地及边界外十层区块。</returns>
    private static HashSet<TileZone> GetExcludedZones()
    {
        var excluded = new HashSet<TileZone>();
        foreach (var city in World.world.cities)
            foreach (var zone in city.zones)
                excluded.Add(zone);

        var frontier = new Queue<TileZone>(excluded);
        for (int layer = 0; layer < ExcludedLayers && frontier.Count > 0; layer++)
        {
            int count = frontier.Count;
            for (int i = 0; i < count; i++)
            {
                foreach (var neighbour in frontier.Dequeue().neighbours)
                {
                    if (excluded.Add(neighbour)) frontier.Enqueue(neighbour);
                }
            }
        }
        return excluded;
    }
}
