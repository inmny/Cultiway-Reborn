using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>洞天出入口及落脚格免受主世界的破坏。</summary>
internal static class PatchSubWorldEntrance
{
    /// <summary>伤害、拆除及建筑改成废墟都共用同一份入口保护。</summary>
    [HarmonyPrefix, HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(Building), nameof(Building.getHit))]
    [HarmonyPatch(typeof(Building), nameof(Building.startDestroyBuilding))]
    [HarmonyPatch(typeof(Building), nameof(Building.startMakingRuins))]
    [HarmonyPatch(typeof(Building), nameof(Building.kill))]
    [HarmonyPatch(typeof(Building), "startRemove")]
    private static bool KeepEntrance(Building __instance) =>
        ModClass.I?.SubWorldManager?.IsPermanentEntrance(__instance) != true;

    /// <summary>城市铺路会清除沿途建筑。仍在使用的空间门保留占地，战斗和玩家拆除沿用原规则。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(MapAction), nameof(MapAction.createRoadTile))]
    private static bool KeepPassage(WorldTile pTile)
    {
        if (pTile?.building == null || ModClass.I?.SubWorldManager == null) return true;
        foreach (var world in ModClass.I.SubWorldManager.Worlds)
            if (world.EntranceId > 0 && world.EntranceId == pTile.building.id) return false;
        return true;
    }

    /// <summary>改变底层或上层地形之前保留落脚台。</summary>
    [HarmonyPrefix, HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setTileType), typeof(TileType), typeof(bool))]
    [HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setTopTileType), typeof(TopTileType), typeof(bool))]
    [HarmonyPatch(typeof(WorldTile), nameof(WorldTile.startFire))]
    private static bool KeepLanding(WorldTile __instance) =>
        ModClass.I?.SubWorldManager?.IsProtectedEntranceTile(__instance) != true;
}
