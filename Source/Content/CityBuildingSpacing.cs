namespace Cultiway.Content;

/// <summary>按实际占地检查城建和城墙周围的一格间距。</summary>
internal static class CityBuildingSpacing
{
    /// <summary>检查建筑占地及外面一圈，城墙自带的箭塔可以贴着墙体。</summary>
    /// <param name="anchor">建筑中心格。</param>
    /// <param name="asset">准备建造或扩建的建筑。</param>
    /// <param name="wallTower">本次是否在墙上建造箭塔。</param>
    internal static bool Fits(WorldTile anchor, BuildingAsset asset, bool wallTower = false)
    {
        var footprint = asset.fundament;
        int left = anchor.x - footprint.left, right = anchor.x + footprint.right;
        int bottom = anchor.y - footprint.bottom, top = anchor.y + footprint.top;
        for (int y = bottom - 1; y <= top + 1; y++)
        for (int x = left - 1; x <= right + 1; x++)
        {
            var tile = World.world.GetTile(x, y);
            if (tile == null) continue;
            if (!wallTower && tile.top_type?.wall == true) return false;

            var building = tile.building;
            if (!IsStructure(building)) continue;
            // 原选址和扩建规则已检查占地内可以替换的建筑，留距只约束会留下的建筑。
            if (wallTower || !Overlaps(building, left, right, bottom, top)) return false;
        }
        return true;
    }

    /// <summary>判断地块上的建筑是否需要留出城建间距。</summary>
    /// <param name="building">当前占用地块的对象。</param>
    private static bool IsStructure(Building building)
        => building != null && !building.asset.flora && building.asset.type != "type_mineral";

    /// <summary>判断现有建筑是否与新占地相交。</summary>
    /// <param name="building">可能被施工替换的建筑。</param>
    /// <param name="left">新占地的左边。</param>
    /// <param name="right">新占地的右边。</param>
    /// <param name="bottom">新占地的下边。</param>
    /// <param name="top">新占地的上边。</param>
    private static bool Overlaps(Building building, int left, int right, int bottom, int top)
    {
        var anchor = building.current_tile;
        var footprint = building.asset.fundament;
        return anchor.x - footprint.left <= right && anchor.x + footprint.right >= left
               && anchor.y - footprint.bottom <= top && anchor.y + footprint.top >= bottom;
    }
}
