using System;
using System.Collections.Generic;
using Cultiway.Content.Railways;
using Cultiway.Content.Systems.Logic;

namespace Cultiway.Content;

/// <summary>三种道路共用的路面、拆占和建筑占地规则。</summary>
internal static class RoadConstruction
{
    /// <summary>泥土路、石板路、柏油路及其路肩都属于道路占地。</summary>
    /// <param name="tile">待检查的地格。</param>
    internal static bool IsRoad(WorldTile tile) => IsRoadSurface(tile?.top_type);

    /// <summary>路网图层按同一套地表规则查找已铺设的道路。</summary>
    internal static bool IsRoadSurface(TopTileType surface) => surface != null &&
        (RoadBridge.IsBridge(surface) || surface == TopTileLibrary.road || CitySurfaceSystem.IsBrick(surface) ||
         CitySurfaceSystem.IsAsphalt(surface));

    /// <summary>判断道路地皮是否仍在地面上，暂时起火不会抹去这段路的登记。</summary>
    /// <param name="tile">有可能已经被破坏的格子。</param>
    internal static bool HasRoadBed(WorldTile tile) => RoadBridge.IsDeck(tile) || IsRoad(tile) && tile.main_type?.ground == true &&
        !tile.main_type.liquid && !tile.main_type.block && tile.Type?.road == true;

    /// <summary>选线和铺路都避开大厅与篝火的占地。</summary>
    /// <param name="tile">准备铺路的地格。</param>
    internal static bool CanLay(WorldTile tile) => HasRoadGround(tile) && !ProtectsBuilding(tile.building);

    /// <summary>检查地表能否用于道路。低级大厅的道路经预留城门通行。</summary>
    /// <param name="tile">要检查的地格，也可用于确认村庄节点的地形。</param>
    internal static bool HasRoadGround(WorldTile tile) => RailTrackRoutePlanner.IsConstructionGround(tile) &&
        !tile.main_type.mountains && !tile.main_type.summit && !tile.isTemporaryFrozen() &&
        (IsRoad(tile) || !IsProtectedWall(tile) && (tile.top_type == null || tile.top_type == TopTileTypes.ConcreteGround ||
         tile.Type.is_biome || tile.Type.farm_field || tile.Type.wall) &&
         !RailTrackRoutePlanner.IsReservedForTrack(tile));

    /// <summary>大厅和篝火的建筑占地优先于道路施工。</summary>
    /// <param name="building">地格上的建筑。</param>
    internal static bool ProtectsBuilding(Building building) => building?.asset?.type is "type_hall" or "type_bonfire";

    /// <summary>一级到三级大厅保留墙体和原定墙线，只从门洞通行。</summary>
    /// <param name="tile">普通道路准备经过的格子。</param>
    private static bool IsProtectedWall(WorldTile tile) =>
        (tile.top_type?.wall == true || Plots.IsReservedWallTile(tile)) &&
        CitySurfaceSystem.CompletedHallLevel(tile.zone?.city) < CitySurfaceSystem.AsphaltHallLevel;

    /// <summary>拆掉整座占道建筑或作物，再换路面。原版拆除会同时释放其余地基格。</summary>
    /// <param name="tile">已经确认可以施工的地格。</param>
    /// <param name="surface">要铺设的路面。</param>
    internal static void Pave(WorldTile tile, TopTileType surface)
    {
        tile.building?.startDestroyBuilding();
        if (tile.top_type != surface) tile.setTopTileType(surface);
    }

    /// <summary>检查建筑的完整地基，包括中心格以外的边角。</summary>
    /// <param name="anchor">准备建造或升级的位置。</param>
    /// <param name="asset">准备使用的建筑模板。</param>
    internal static bool OverlapsRoad(WorldTile anchor, BuildingAsset asset)
    {
        var f = asset.fundament;
        for (int y = anchor.y - f.bottom; y <= anchor.y + f.top; y++)
        for (int x = anchor.x - f.left; x <= anchor.x + f.right; x++)
            if (IsRoad(World.world.GetTile(x, y))) return true;
        return false;
    }

    /// <summary>从建筑外选择路口，为三格道路的两侧各留一格。优先面向目的地。</summary>
    /// <param name="building">需要接通道路的建筑。</param>
    /// <param name="toward">路线另一头的位置。</param>
    /// <param name="otherEnd">另一头需要保留的建筑。</param>
    internal static WorldTile Entrance(Building building, WorldTile toward, Building otherEnd = null)
    {
        WorldTile best = null;
        int distance = int.MaxValue;
        foreach (var (_, tile) in Frontages(building))
        {
            if (!CanLay(tile) || CoversDestination(tile, otherEnd) ||
                building.city != null && tile.zone.city != building.city) continue;
            int score = Math.Abs(tile.x - toward.x) + Math.Abs(tile.y - toward.y);
            if (score >= distance) continue;
            best = tile;
            distance = score;
        }
        return best;
    }

    /// <summary>沿地基四边列出紧邻建筑的步行格，以及再往外一格的街道位置。</summary>
    /// <param name="building">需要接通街道的建筑。</param>
    internal static IEnumerable<(WorldTile access, WorldTile street)> Frontages(Building building) =>
        Frontages(building.current_tile, building.asset.fundament);

    /// <summary>列出尚未开工的地基周围可以接路的位置。</summary>
    /// <param name="anchor">勘察中的建筑中心格。</param>
    /// <param name="f">候选建筑的地基。</param>
    internal static IEnumerable<(WorldTile access, WorldTile street)> Frontages(WorldTile anchor, BuildingFundament f)
    {
        int left = anchor.x - f.left, right = anchor.x + f.right;
        int bottom = anchor.y - f.bottom, top = anchor.y + f.top;
        for (int x = left; x <= right; x++)
        {
            var south = World.world.GetTile(x, bottom - 1);
            var north = World.world.GetTile(x, top + 1);
            yield return (south, south?.tile_down);
            yield return (north, north?.tile_up);
        }
        for (int y = bottom; y <= top; y++)
        {
            var west = World.world.GetTile(left - 1, y);
            var east = World.world.GetTile(right + 1, y);
            yield return (west, west?.tile_left);
            yield return (east, east?.tile_right);
        }
    }

    /// <summary>服务建筑的道路接到门外，整条路幅避开起终点建筑自身。</summary>
    /// <param name="tile">准备作为路心的位置。</param>
    /// <param name="building">道路需要接到门外的建筑。</param>
    internal static bool CoversDestination(WorldTile tile, Building building)
    {
        if (building?.current_tile is not { } anchor || building.asset?.fundament is not { } footprint)
            return false;
        return tile.x >= anchor.x - footprint.left - 1 && tile.x <= anchor.x + footprint.right + 1 &&
               tile.y >= anchor.y - footprint.bottom - 1 && tile.y <= anchor.y + footprint.top + 1;
    }
}
