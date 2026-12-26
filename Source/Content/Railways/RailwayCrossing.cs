using Cultiway.Content.Systems.Logic;

namespace Cultiway.Content.Railways;

/// <summary>道口仍是一格完整铁轨，马车只借道横穿，不改地表。</summary>
internal static class RailwayCrossing
{
    /// <summary>四个方向按上、下、左、右组成原有的轨道贴图编号。</summary>
    /// <param name="tile">当前轨道。</param>
    internal static int Connections(WorldTile tile)
    {
        int mask = 0;
        if (RailwayStationService.ConnectsTrack(tile, tile.tile_up)) mask |= 8;
        if (RailwayStationService.ConnectsTrack(tile, tile.tile_down)) mask |= 4;
        if (RailwayStationService.ConnectsTrack(tile, tile.tile_left)) mask |= 2;
        if (RailwayStationService.ConnectsTrack(tile, tile.tile_right)) mask |= 1;
        return mask;
    }

    /// <summary>直轨两侧必须有相对的道路中心，排除站台、弯道、路肩和岔轨。</summary>
    /// <param name="tile">轨道格。</param>
    /// <param name="mask">按实际邻轨计算的连接方向。</param>
    internal static bool IsDeck(WorldTile tile, int mask) => tile.building == null && mask switch
    {
        12 => CitySurfaceSystem.IsCenter(tile.tile_left) && CitySurfaceSystem.IsCenter(tile.tile_right),
        3 => CitySurfaceSystem.IsCenter(tile.tile_up) && CitySurfaceSystem.IsCenter(tile.tile_down),
        _ => false
    };

    /// <summary>马车选线、行驶和绘制共用同一种道口。</summary>
    /// <param name="tile">正在检查的地块。</param>
    internal static bool IsDeck(WorldTile tile) => tile?.top_type == TopTileTypes.TrainTrack &&
        IsDeck(tile, Connections(tile));

    /// <summary>直轨两侧只有横穿方向是道路，禁止连续经过两格铁路。</summary>
    /// <param name="from">上一步所在地块。</param>
    /// <param name="to">下一格。</param>
    internal static bool CanStep(WorldTile from, WorldTile to)
        => from.top_type != TopTileTypes.TrainTrack || to.top_type != TopTileTypes.TrainTrack;
}
