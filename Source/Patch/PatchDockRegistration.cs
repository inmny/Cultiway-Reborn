using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>补齐同一片海域内的港口名单，供原版船只寻找泊位。</summary>
internal static class PatchDockRegistration
{
    /// <summary>记录这次更新是否有建筑等待刷新。</summary>
    /// <param name="____buildings_dirty">原版的建筑待刷新标记。</param>
    /// <param name="__state">交给更新结束时检查的旧标记。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(SimObjectsZones), nameof(SimObjectsZones.update))]
    private static void RecordPendingBuildingRefresh(bool ____buildings_dirty, out bool __state)
    {
        __state = ____buildings_dirty;
    }

    /// <summary>建筑刷新完成后，把本轮没有更新的港口也登记回来。</summary>
    /// <param name="____buildings_dirty">更新后是否还有待刷新的建筑。</param>
    /// <param name="__state">更新前是否有建筑等待刷新。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(SimObjectsZones), nameof(SimObjectsZones.update))]
    private static void RestoreDocksAfterBuildingUpdate(bool ____buildings_dirty, bool __state)
    {
        if (__state && !____buildings_dirty) RegisterUsableDocks();
    }

    /// <summary>重新划分海域时，给新生成的海域补上已有港口。</summary>
    /// <param name="pNewIslands">本轮重新划分的陆地和海域。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(IslandsCalculator), nameof(IslandsCalculator.findIslands))]
    private static void RestoreDocksAfterIslandCheck(ListPool<TileIsland> pNewIslands)
    {
        foreach (var island in pNewIslands)
        {
            if (island.type != TileLayerType.Ocean) continue;
            RegisterUsableDocks();
            return;
        }
    }

    /// <summary>根据原版记录的有效泊位登记港口，每片海域只登记一次。</summary>
    private static void RegisterUsableDocks()
    {
        foreach (var city in World.world.cities.list)
        {
            var buildings = city.getBuildingListOfType("type_docks");
            if (buildings == null) continue;

            foreach (var building in buildings)
            {
                if (building.city != city || !building.isCiv() || !building.isUsable() ||
                    building.component_docks?.tiles_ocean is not { } berths) continue;

                foreach (var berth in berths)
                {
                    if (!berth.isGoodForBoat() || berth.region?.island is not { } ocean ||
                        ocean.docks?.Contains(building.component_docks) == true) continue;
                    ocean.addDock(building);
                }
            }
        }
    }
}
