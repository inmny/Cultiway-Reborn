using System.Collections.Generic;
using Cultiway.Content.Railways;
using Cultiway.Content.Systems.Logic;

namespace Cultiway.Content;

/// <summary>为一次建筑升级核对道路，只腾退普通支路。</summary>
internal sealed class BuildingUpgradeRoads
{
    /// <summary>申请扩建的城市。</summary>
    private readonly City city;
    /// <summary>本次首次遇到道路时确认的城市主路。</summary>
    private HashSet<WorldTile> mainStreets;

    /// <summary>创建一次选址使用的道路检查。</summary>
    /// <param name="city">申请扩建的城市。</param>
    internal BuildingUpgradeRoads(City city) => this.city = city;

    /// <summary>特殊道路保留；任何等级的城市主路也受到保护。</summary>
    /// <param name="tile">准备腾出的地格。</param>
    internal bool CanClear(WorldTile tile)
    {
        if (tile.top_type == TopTileTypes.TrainTrack) return false;
        if (CitySurfaceSystem.IsAsphalt(tile.top_type) || tile.top_type == TopTileTypes.BrickRoadShoulder ||
            CitySurfaceSystem.MaintainsRoad(tile) ||
            IntercityRoads.MaintainsRoad(tile) || WagonTransportSystem.MaintainsRoad(tile) ||
            CityStreetSystem.IsGateRoad(tile)) return false;
        if (!RoadConstruction.IsRoad(tile)) return true;
        mainStreets ??= CitySurfaceSystem.GetMainStreets(city);
        return !mainStreets.Contains(tile);
    }

    /// <summary>核对整个地基并记下原路面，实际施工失败时可以恢复。</summary>
    /// <param name="anchor">升级后的中心格。</param>
    /// <param name="asset">目标建筑。</param>
    /// <param name="roads">允许腾出的路面。</param>
    /// <param name="existing">原建筑的既有地基可以保留在铁路间距内。</param>
    internal bool Collect(WorldTile anchor, BuildingAsset asset, List<(WorldTile tile, TopTileType surface)> roads,
                          Building existing = null)
    {
        var footprint = asset.fundament;
        for (int y = anchor.y - footprint.bottom; y <= anchor.y + footprint.top; y++)
        for (int x = anchor.x - footprint.left; x <= anchor.x + footprint.right; x++)
        {
            var tile = World.world.GetTile(x, y);
            if (tile == null || tile.zone?.city != city || !CanClear(tile) ||
                (existing == null || tile.building != existing) && RailTrackRoutePlanner.IsReservedForTrack(tile)) return false;
            if (RoadConstruction.IsRoad(tile)) roads.Add((tile, tile.top_type));
        }
        return true;
    }

    /// <summary>清掉已确认可腾让的路面。</summary>
    /// <param name="roads">已通过完整检查的路面。</param>
    internal static void Clear(List<(WorldTile tile, TopTileType surface)> roads)
    {
        foreach (var road in roads) road.tile.setTopTileType(null);
    }

    /// <summary>升级未落地时把刚腾出的支路恢复。</summary>
    /// <param name="roads">施工前记录的路面。</param>
    internal static void Restore(List<(WorldTile tile, TopTileType surface)> roads)
    {
        foreach (var road in roads) road.tile.setTopTileType(road.surface);
    }
}
