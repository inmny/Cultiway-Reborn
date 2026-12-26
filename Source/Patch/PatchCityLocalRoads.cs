using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using ai;
using ai.behaviours;
using Cultiway.Content;
using Cultiway.Content.Railways;
using Cultiway.Content.Systems.Logic;
using Cultiway.Utils;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>城内建筑之间修路时，只查原版能够施工的短路段。</summary>
internal static class PatchCityLocalRoads
{
    /// <summary>每次城市建设只处理一处缺少街道的建筑，邻近房屋共用已有路线。</summary>
    /// <param name="pCity">执行建设的城市。</param>
    /// <param name="pBuilding">本次检查的建筑。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(CityBehBuild), nameof(CityBehBuild.makeRoadsBuildings))]
    private static bool PlanLocalStreet(City pCity, Building pBuilding)
    {
        CityStreetSystem.RequestStreet(pBuilding, true);
        return false;
    }

    /// <summary>筑路先清除占道建筑，四级城市的新支路直接铺砖石，已铺好的路面保持原等级。</summary>
    /// <param name="pTile">普通道路准备铺设的格子。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(MapAction), nameof(MapAction.createRoadTile))]
    private static bool ClearRoadSite(WorldTile pTile)
    {
        if (!RoadConstruction.CanLay(pTile)) return false;
        pTile.building?.startDestroyBuilding();
        if (CitySurfaceSystem.IsBrick(pTile.top_type) || CitySurfaceSystem.IsAsphalt(pTile.top_type)) return false;
        if (CitySurfaceSystem.CompletedHallLevel(pTile.zone?.city) < CitySurfaceSystem.AsphaltHallLevel) return true;
        MapAction.terraformTop(pTile, TopTileTypes.BrickRoad, AssetManager.terraform.get("road"));
        return false;
    }

    /// <summary>筑路计划横穿已有路肩时记录真正的车道，下一次铺路会重绘这个路口。</summary>
    /// <param name="pPath">即将修建的原版路线。</param>
    /// <param name="pFrom">路线起点。</param>
    /// <param name="pTarget">路线终点。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(MapAction), nameof(MapAction.createRoadTilesToBuild))]
    private static void MarkJoiningLanes(List<WorldTile> pPath, WorldTile pFrom, WorldTile pTarget)
    {
        if (pPath.Count > CityStreetPlanner.MaximumRoadSteps + 1 ||
            pTarget.road_island != null && pFrom.road_island == pTarget.road_island) return;
        for (int i = 0; i < pPath.Count; i++)
        {
            var tile = pPath[i];
            if (!tile.Type.road && pFrom != tile && pFrom.road_island != null &&
                tile.road_island == pTarget.road_island) break;
            if (tile.top_type == TopTileTypes.AsphaltRoad)
                tile.setTopTileType(TopTileTypes.AsphaltRoadJunction);
        }
    }

    /// <summary>筑墙和开田落地时再检查一次，避免早先选中的位置覆盖后来铺好的道路。</summary>
    /// <param name="pTile">将要施工的位置。</param>
    /// <param name="pTopType">打算放置的地表。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(MapAction), nameof(MapAction.terraformTile))]
    private static bool KeepRoadSurface(WorldTile pTile, TopTileType pTopType) =>
        pTopType == null || !pTopType.wall && !pTopType.farm_field || !RoadConstruction.IsRoad(pTile);

    /// <summary>城市选址和玩家预览都检查完整地基；读取存档时照常恢复原有建筑。</summary>
    /// <param name="pTile">建筑的放置位置。</param>
    /// <param name="pNewBuildingAsset">需要检查地基的建筑模板。</param>
    /// <param name="pType">建造或读档。</param>
    /// <param name="__result">是否允许选址。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BuildingManager), nameof(BuildingManager.canBuildFrom))]
    private static void CheckRoadFootprint(WorldTile pTile, BuildingAsset pNewBuildingAsset,
        BuildPlacingType pType, ref bool __result)
    {
        if (__result && pType == BuildPlacingType.New && RoadConstruction.OverlapsRoad(pTile, pNewBuildingAsset))
            __result = false;
    }

    /// <summary>直接生成建筑同样不能覆盖道路，已经走过原版选址检查的调用不重复检查。</summary>
    /// <param name="pAsset">即将放置的建筑模板。</param>
    /// <param name="pTile">建筑的放置位置。</param>
    /// <param name="pCheckForBuild">原版是否会另行检查选址。</param>
    /// <param name="pType">建造或读档。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BuildingManager), nameof(BuildingManager.addBuilding),
        typeof(BuildingAsset), typeof(WorldTile), typeof(bool), typeof(bool), typeof(BuildPlacingType))]
    private static bool CheckDirectPlacement(BuildingAsset pAsset, WorldTile pTile, bool pCheckForBuild,
        BuildPlacingType pType) => pType != BuildPlacingType.New || pCheckForBuild ||
        !RoadConstruction.OverlapsRoad(pTile, pAsset);

    /// <summary>建筑确实放下后才登记入街道请求。</summary>
    /// <param name="pType">建造方式。</param>
    /// <param name="__result">原版实际放下的建筑。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BuildingManager), nameof(BuildingManager.addBuilding),
        typeof(BuildingAsset), typeof(WorldTile), typeof(bool), typeof(bool), typeof(BuildPlacingType))]
    private static void RegisterNewBuilding(BuildPlacingType pType, Building __result)
    {
        if (pType != BuildPlacingType.New) return;
        if (RoadConstruction.ProtectsBuilding(__result)) CityStreetSystem.KeepBuildingFootprint(__result);
        CityStreetSystem.RequestStreet(__result, true);
    }

    /// <summary>原版开始拆除时立即保存要退出道路的建筑编号。</summary>
    /// <param name="__instance">即将拆除的建筑。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.startDestroyBuilding))]
    private static void RemoveBuildingLink(Building __instance) => CityStreetSystem.BuildingChanged(__instance, true);

    /// <summary>直接进入废墟或移除状态同样撤销建筑用路。</summary>
    /// <param name="__instance">改变状态的建筑。</param>
    /// <param name="pState">建筑采用的新状态。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.setState))]
    private static void ReleaseUnavailableBuilding(Building __instance, BuildingState pState)
    {
        if (pState is BuildingState.Ruins or BuildingState.Removed)
            CityStreetSystem.BuildingChanged(__instance, true);
    }

    /// <summary>扩建可能改变门口位置，重新核对现有连接。</summary>
    /// <param name="__instance">原处扩建的建筑。</param>
    /// <param name="__result">扩建是否成功。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(Building), nameof(Building.upgradeBuilding))]
    private static void RecheckBuildingLink(Building __instance, bool __result)
    {
        if (__result && __instance.isUsable()) CityStreetSystem.BuildingChanged(__instance, false);
    }

    /// <summary>队首暂时到不了时先接下一格，保留原任务供其他工人或稍后施工。</summary>
    /// <param name="__instance">施工村庄。</param>
    /// <param name="pBuilder">领取任务的筑路工。</param>
    /// <param name="__result">选中的施工格。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(City), nameof(City.getRoadTileToBuild))]
    private static void PickAccessibleRoad(City __instance, Actor pBuilder, ref WorldTile __result)
    {
        var origin = pBuilder.current_tile;
        if (__result == null || RoadWorkPosition(origin, __result) != null) return;
        __result = __instance.road_tiles_to_build.Find(tile => RoadWorkPosition(origin, tile) != null);
    }

    /// <summary>从城墙旁边施工，动画和铺路仍对准占道的墙格。</summary>
    /// <param name="pActor">已经领取施工任务的筑路工。</param>
    /// <param name="__result">能否走到施工位置。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BehGoToTileTarget), nameof(BehGoToTileTarget.execute))]
    private static bool ApproachBlockedRoad(Actor pActor, ref BehResult __result)
    {
        if (pActor.ai.task?.id != "build_road" || pActor.beh_tile_target?.Type.block != true) return true;
        var position = RoadWorkPosition(pActor.current_tile, pActor.beh_tile_target);
        __result = position != null && pActor.goTo(position) != ExecuteEvent.False ? BehResult.Continue : BehResult.Stop;
        return false;
    }

    /// <summary>空地直接站上去施工，遇到墙格则选同一片陆地上最近的相邻落脚点。</summary>
    /// <param name="origin">筑路工当前位置。</param>
    /// <param name="tile">要铺路的格子。</param>
    private static WorldTile RoadWorkPosition(WorldTile origin, WorldTile tile)
    {
        var island = origin?.region?.island;
        if (island == null || !RoadConstruction.CanLay(tile)) return null;
        if (!tile.Type.block) return tile.region?.island == island ? tile : null;

        WorldTile best = null;
        int distance = int.MaxValue;
        foreach (var neighbor in tile.neighbours)
        {
            if (neighbor.region?.island != island || !RailTrackRoutePlanner.IsSafeGround(neighbor)) continue;
            int score = Math.Abs(neighbor.x - origin.x) + Math.Abs(neighbor.y - origin.y);
            if (score >= distance) continue;
            best = neighbor;
            distance = score;
        }
        return best;
    }

    /// <summary>用原版工人筑路时记录改动前的地面，并拦住已经取消的施工。</summary>
    /// <param name="pActor">负责筑路的村民。</param>
    /// <param name="__state">即将变成道路的地面记录。</param>
    /// <param name="__result">本次筑路动作的结果。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BehCityActorCreateRoad), nameof(BehCityActorCreateRoad.execute))]
    private static bool BeforeWorkerPaves(Actor pActor,
        out (WorldTile tile, long city, CityStreetSystem.StreetGround ground) __state, ref BehResult __result)
    {
        __state = default;
        var tile = pActor.beh_tile_target;
        var city = pActor.city;
        if (tile == null || city == null || CityStreetPlanner.IsPassableRoad(tile)) return true;
        if (!city.road_tiles_to_build.Contains(tile) || !RoadConstruction.CanLay(tile) ||
            tile.Type.block && !tile.neighbours.Contains(pActor.current_tile))
        {
            __result = BehResult.Continue;
            return false;
        }
        __state = (tile, city.id, CityStreetSystem.StreetGround.Capture(tile));
        return true;
    }

    /// <summary>只有筑路成功的格子登记其旧地面。</summary>
    /// <param name="__state">筑路前记录的地皮。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BehCityActorCreateRoad), nameof(BehCityActorCreateRoad.execute))]
    private static void AfterWorkerPaves((WorldTile tile, long city, CityStreetSystem.StreetGround ground) __state)
    {
        if (__state.tile != null && CityStreetPlanner.IsPassableRoad(__state.tile))
            CityStreetSystem.RoadPaved(__state.tile, __state.ground, __state.city);
    }

    /// <summary>在原版抓取世界存档之前写入建筑与道路记录。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(SavedMap), nameof(SavedMap.create))]
    private static void SaveStreetLinks() => CityStreetSystem.Save();

    /// <summary>优先检查预计铺路代价较小的路线，同分时优先靠近终点。</summary>
    private static readonly IComparer<(WorldTile Tile, int Steps, int Cost, int Remaining)> RoadSearchOrder =
        Comparer<(WorldTile Tile, int Steps, int Cost, int Remaining)>.Create((left, right) =>
        {
            int order = (left.Cost + left.Remaining).CompareTo(right.Cost + right.Remaining);
            return order != 0 ? order : left.Remaining.CompareTo(right.Remaining);
        });

    /// <summary>只替换城内铺路的寻路调用，后续建路流程沿用原版。</summary>
    /// <param name="instructions">城内铺路的原有指令。</param>
    [HarmonyTranspiler, HarmonyPatch(typeof(MapAction), nameof(MapAction.makeRoadBetween))]
    private static IEnumerable<CodeInstruction> LimitRoadSearch(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Method(typeof(MapBox), nameof(MapBox.calcPath));
        var replacement = AccessTools.Method(typeof(PatchCityLocalRoads), nameof(FindRoad));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(original))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            yield return instruction;
        }
    }

    /// <summary>按原版地形规则和已有道路的折扣查找可施工的路线。</summary>
    /// <param name="world">当前地图和原版寻路设置。</param>
    /// <param name="start">道路起点。</param>
    /// <param name="target">道路终点。</param>
    /// <param name="path">接收含起点和终点的路线。</param>
    private static bool FindRoad(MapBox world, WorldTile start, WorldTile target, List<WorldTile> path)
    {
        path.Clear();
        var from = start.building;
        var to = target.building;
        var entrance = from == null ? start : RoadConstruction.Entrance(from, target, to);
        var exit = to == null ? target : RoadConstruction.Entrance(to, start, from);
        if (entrance != null && exit != null && entrance.isSameIsland(exit) &&
            !RoadConstruction.CoversDestination(entrance, to) && !RoadConstruction.CoversDestination(exit, from))
        {
            SearchRoad(entrance, exit, from, to, path);
        }
        world.path_finding_visualiser.showPath(null, path);
        return path.Count > 0;
    }

    /// <summary>先排除超出步数的路线，再按铺路代价查找，最后从终点倒推路线。</summary>
    /// <param name="start">道路起点。</param>
    /// <param name="target">道路终点。</param>
    /// <param name="from">道路服务的起点建筑。</param>
    /// <param name="to">道路服务的终点建筑。</param>
    /// <param name="path">接收查到的路线。</param>
    private static void SearchRoad(WorldTile start, WorldTile target, Building from, Building to, List<WorldTile> path)
    {
        int distance = DistanceToTarget(start);
        if (distance > CityStreetPlanner.MaximumRoadSteps) return;

        // 同一格走到时用掉的步数不同，后续能走的范围也不同。
        var visits = new Dictionary<(int TileId, int Steps), (int Cost, WorldTile Previous)>(32);
        var open = new PriorityQueuePreview<(WorldTile Tile, int Steps, int Cost, int Remaining)>(32, RoadSearchOrder);
        visits.Add((start.tile_id, 0), (0, null));
        open.Enqueue((start, 0, 0, distance));

        while (open.Count > 0)
        {
            var current = open.Dequeue();
            if (visits[(current.Tile.tile_id, current.Steps)].Cost != current.Cost) continue;
            if (current.Tile == target)
            {
                var tile = target;
                for (int steps = current.Steps; tile != null; steps--)
                {
                    path.Add(tile);
                    tile = visits[(tile.tile_id, steps)].Previous;
                }
                path.Reverse();
                return;
            }

            int nextSteps = current.Steps + 1;
            foreach (var next in current.Tile.neighbours)
            {
                int remaining = DistanceToTarget(next);
                if (nextSteps + remaining > CityStreetPlanner.MaximumRoadSteps) continue;
                var type = next.Type;
                if (!RoadConstruction.CanLay(next) || RoadConstruction.CoversDestination(next, from) ||
                    RoadConstruction.CoversDestination(next, to)) continue;

                // 原版已有道路的代价是新铺路的百分之一，统一换算为整数。
                int cost = current.Cost + (type.road ? 1 : 100);
                var key = (next.tile_id, nextSteps);
                if (visits.TryGetValue(key, out var value) && value.Cost <= cost) continue;
                visits[key] = (cost, current.Tile);
                open.Enqueue((next, nextSteps, cost, remaining));
            }
        }

        int DistanceToTarget(WorldTile tile) => Math.Abs(tile.x - target.x) + Math.Abs(tile.y - target.y);
    }
}
