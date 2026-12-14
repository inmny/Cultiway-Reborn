using Cultiway.Content.CollectiveProjects;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>原版修改地表时只通知所在区，下一轮真正需要规划时才合并重查。</summary>
internal static class PatchProjectEnvironment
{
    /// <summary>火势、焦痕、地表和冰层变化会改变净化收益。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setFireData))]
    private static void Fire(WorldTile __instance) => CityProjectLand.Invalidate(__instance.zone);

    /// <summary>焦痕可能独立于明火改变。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setBurnedStage))]
    private static void Scorch(WorldTile __instance) => CityProjectLand.Invalidate(__instance.zone);

    /// <summary>植被与荒地变化。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setTopTileType))]
    private static void Surface(WorldTile __instance) => CityProjectLand.Invalidate(__instance.zone);

    /// <summary>冻结成功才刷新。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.freeze))]
    private static void Frozen(WorldTile __instance, bool __result)
    {
        if (__result) CityProjectLand.Invalidate(__instance.zone);
    }

    /// <summary>热度首次出现时通知所在区域，后续降温由实际评分读取。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Heat), nameof(Heat.addTile))]
    private static void HeatAdded(WorldTile pTile)
    {
        if (pTile.heat == 0) CityProjectLand.Invalidate(pTile.zone);
    }
}
