using System.Collections.Generic;
using System.Reflection.Emit;
using ai;
using Cultiway.Core.Pathfinding;
using HarmonyLib;
using tools;

namespace Cultiway.Content.Patch;

/// <summary>只有桥下保留水面的格子豁免原版搁浅检查。</summary>
internal static class PatchRoadBridge
{
    /// <summary>原版逐格移动和船只目标检查都可以经过桥下。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.isGoodForBoat))]
    private static void Channel(WorldTile __instance, ref bool __result)
    {
        if (!__result) __result = RoadTravelSpeed.Underpass(__instance);
    }

    /// <summary>船只经过桥下不按拖到岸上处理。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.checkDieOnGroundBoat))]
    private static bool Grounding(Actor __instance) =>
        !__instance.asset.is_boat || !RoadTravelSpeed.Underpass(__instance.current_tile);

    /// <summary>校正位置时不把桥下的船推回相邻水格，也不触发逃离陆地的任务。</summary>
    /// <param name="__instance">正在检查位置的单位。</param>
    /// <param name="__result">是否需要避开脚下的地面。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.mustAvoidGround))]
    private static void StayInChannel(Actor __instance, ref bool __result)
    {
        if (__result && __instance.asset.is_boat && RoadTravelSpeed.Underpass(__instance.current_tile))
            __result = false;
    }

    /// <summary>原版在检查搁浅之前还会扣除水生单位的生命和体力。只替换本次判断读取的地形。</summary>
    /// <param name="instructions">原版脚下地形检查。</param>
    [HarmonyTranspiler, HarmonyPatch(typeof(Actor), nameof(Actor.u5_curTileAction))]
    private static IEnumerable<CodeInstruction> BoatTerrain(IEnumerable<CodeInstruction> instructions)
    {
        var getType = AccessTools.PropertyGetter(typeof(WorldTile), nameof(WorldTile.Type));
        foreach (var code in instructions)
        {
            yield return code;
            if (!code.Calls(getType)) continue;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PatchRoadBridge), nameof(Surface)));
        }
    }

    /// <summary>船接触水面，其他单位接触桥面。</summary>
    /// <param name="surface">原版读取的地表。</param>
    /// <param name="actor">正在检查的单位。</param>
    private static TileTypeBase Surface(TileTypeBase surface, Actor actor) =>
        actor.asset.is_boat && RoadTravelSpeed.Underpass(actor.current_tile) ? actor.current_tile.main_type : surface;

    /// <summary>巡航时把桥另一侧也算作相邻水面，桥下停船时优先驶出桥洞。</summary>
    /// <param name="pActor">渔船或巡航船。</param>
    /// <param name="__result">选中的航行目标。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(ActorTool), nameof(ActorTool.getRandomTileForBoat))]
    private static bool SailAcross(Actor pActor, ref WorldTile __result)
    {
        var channels = WaterConnectivityUpdater.Channels;
        var tile = pActor.current_tile;
        var water = channels.Water(tile);
        if (water == null) return !RoadTravelSpeed.Underpass(tile);
        if (channels.Exits(water) is { } exits &&
            Randy.randomChance((float)exits.Count / (1 + water.neighbours.Count + exits.Count)))
            water = exits.GetRandom();
        else if (water == tile.region) return true;

        __result = water.tiles.Count > 0 ? water.tiles.GetRandom() : null;
        return false;
    }

    /// <summary>经桥可达的港口也参与贸易，继续由原版筛选友好、可用的港口。</summary>
    /// <param name="pActor">贸易船。</param>
    /// <param name="__result">选中的目标港。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(ActorTool), nameof(ActorTool.getDockTradeTarget), typeof(Actor))]
    private static bool TradeAcross(Actor pActor, ref Docks __result)
    {
        var channels = WaterConnectivityUpdater.Channels;
        var water = channels.Water(pActor.current_tile);
        if (channels.Group(water?.island) is not { } group)
        {
            if (!RoadTravelSpeed.Underpass(pActor.current_tile)) return true;
            __result = water?.island == null ? null : ActorTool.getDockTradeTarget(water.island, pActor);
            return false;
        }
        foreach (var island in group.LoopRandom())
        {
            __result = ActorTool.getDockTradeTarget(island, pActor);
            if (__result != null) break;
        }
        return false;
    }

    /// <summary>过桥后仍保留可达的母港。港口损毁或水路中断时仍由原版处理。</summary>
    /// <param name="pActor">检查归属的船。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(ActorTool), nameof(ActorTool.checkHomeDocks))]
    private static bool KeepHomePort(Actor pActor)
    {
        var dock = pActor.getHomeBuilding()?.component_docks;
        if (dock == null || dock.building.isSameIslandAs(pActor)) return true;
        return !dock.isDockGood() || Reachable(pActor.current_tile, dock.tiles_ocean) == null;
    }

    /// <summary>本段河道没有接收船只的母港时，按原版归属和容量限制查找桥另一侧的港口。</summary>
    /// <param name="pActor">刚检查过母港的船。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(ActorTool), nameof(ActorTool.checkHomeDocks))]
    private static void FindHomePort(Actor pActor)
    {
        if (pActor.getHomeBuilding() != null) return;
        var channels = WaterConnectivityUpdater.Channels;
        var water = channels.Water(pActor.current_tile);
        if (channels.Group(water?.island) is not { } group) return;

        foreach (var island in group)
        {
            if (island == pActor.current_tile.region.island || island.docks == null) continue;
            foreach (var dock in island.docks)
            {
                var building = dock.building;
                if (!building.isUsable() || building.isAbandoned() || building.isUnderConstruction() ||
                    !building.hasCity() || building.city.kingdom != pActor.kingdom ||
                    building.city.kingdom.isEnemy(pActor.kingdom) || dock.isFull(pActor.asset.boat_type) ||
                    Reachable(pActor.current_tile, dock.tiles_ocean) == null) continue;
                dock.addBoatToDock(pActor);
                return;
            }
        }
    }

    /// <summary>只接受船能沿水路抵达的候选格。</summary>
    /// <param name="from">船所在格。</param>
    /// <param name="tiles">候选泊位或沿岸格。</param>
    private static WorldTile Reachable(WorldTile from, IEnumerable<WorldTile> tiles)
    {
        var channels = WaterConnectivityUpdater.Channels;
        foreach (var tile in tiles)
            if (channels.Connected(from, tile)) return tile;
        return null;
    }

    /// <summary>找不到同片海域的泊位时，再查经桥可达的泊位。</summary>
    /// <param name="__instance">目标码头。</param>
    /// <param name="pTile">船所在格。</param>
    /// <param name="__result">可用泊位。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(Docks), nameof(Docks.getOceanTileInSameOcean))]
    private static void Berth(Docks __instance, WorldTile pTile, ref WorldTile __result)
    {
        if (__result != null && !RoadTravelSpeed.Underpass(pTile)) return;
        __result = Reachable(pTile, __instance.tiles_ocean);
    }

    /// <summary>运输船寻找上岸点时也允许隔桥的水格，不能选中桥面所属的陆地。</summary>
    /// <param name="pRegion">乘客所在区域。</param>
    /// <param name="pBoatTile">船所在格。</param>
    /// <param name="__result">靠岸水格。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(OceanHelper), nameof(OceanHelper.findWaterTileInRegion))]
    private static void Landing(MapRegion pRegion, WorldTile pBoatTile, ref WorldTile __result)
    {
        if (__result != null && !RoadTravelSpeed.Underpass(pBoatTile)) return;
        __result = Reachable(pBoatTile, pRegion.getEdgeTiles());
    }
}
