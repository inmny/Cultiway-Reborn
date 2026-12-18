using System.Collections.Generic;
using Cultiway.Content.Railways;
using Cultiway.Core.Pathfinding;

namespace Cultiway.Content;

/// <summary>直桥在两岸之间一次成跨，只改变地表，不填海、不挖地。</summary>
internal static class RoadBridge
{
    /// <summary>不计两岸，连续水面最多四格。</summary>
    internal const int Limit = 4;

    /// <summary>区分桥面和普通铺装，不能把相邻木桥当作下一座桥的岸。</summary>
    internal static bool IsDeck(WorldTile tile) => tile?.top_type != null &&
        (tile.top_type == TopTileTypes.BridgeHorizontal || tile.top_type == TopTileTypes.BridgeVertical);

    /// <summary>沿同一轴向进退一格。</summary>
    private static WorldTile Step(WorldTile tile, bool horizontal, bool forward) => horizontal
        ? forward ? tile.tile_right : tile.tile_left
        : forward ? tile.tile_up : tile.tile_down;

    /// <summary>保留码头、船坞、其他设施和永久冰层。</summary>
    private static bool Water(WorldTile tile) => tile?.main_type?.ocean == true && tile.main_type.liquid &&
        tile.top_type == null && tile.Type.liquid && !tile.Type.lava && !tile.Type.block &&
        !tile.isTemporaryFrozen() && tile.building == null && !tile.isOnFire();

    /// <summary>只接受实际陆地，不能借桥、浮冰或地基延长跨度。</summary>
    private static bool Bank(WorldTile tile) => tile?.main_type?.ground == true && !tile.main_type.liquid &&
        !tile.main_type.mountains && !tile.main_type.summit && tile.Type.ground && !tile.Type.block &&
        !tile.Type.lava && !tile.Type.liquid && !tile.Type.wall && !tile.Type.damage_units &&
        !tile.isOnFire() && (tile.building == null || tile.building.asset.flora);

    /// <summary>从任意水格向两侧找岸，返回整跨的水格数。</summary>
    private static int Measure(WorldTile center, bool horizontal, out WorldTile first)
    {
        first = center;
        int length = 1;
        for (int side = 0; side < 2; side++)
        {
            var tile = Step(center, horizontal, side != 0);
            while (Water(tile))
            {
                if (++length > Limit) return 0;
                if (side == 0) first = tile;
                tile = Step(tile, horizontal, side != 0);
            }
            if (!Bank(tile)) return 0;
        }
        return length;
    }

    /// <summary>两种方向都可跨越时优先较短者。两端同时看得到陆地才允许落桥。</summary>
    private static bool Locate(WorldTile tile, out bool horizontal, out WorldTile first, out int length)
    {
        horizontal = false; first = null; length = 0;
        if (!Water(tile)) return false;
        int width = Measure(tile, true, out var left);
        int height = Measure(tile, false, out var bottom);
        horizontal = width != 0 && (height == 0 || width <= height);
        first = horizontal ? left : bottom;
        length = horizontal ? width : height;
        return length > 0;
    }

    /// <summary>仅用于官道和商道规划，普通单位不能在待建水面步行。</summary>
    internal static bool CanSpan(WorldTile tile) => Locate(tile, out _, out _, out _);

    /// <summary>水面上必须直行，不能以拐弯或沿河铺路绕过跨度限制。</summary>
    internal static bool CanStep(WorldTile from, WorldTile to)
    {
        bool horizontal = from.y == to.y;
        return RailwayCrossing.CanStep(from, to) && Along(from, horizontal) && Along(to, horizontal);
    }

    /// <summary>规划时统一桥向，已经建好的桥按地皮朝向判断。</summary>
    private static bool Along(WorldTile tile, bool horizontal)
    {
        if (IsDeck(tile)) return horizontal == (tile.top_type == TopTileTypes.BridgeHorizontal);
        return !tile.main_type.liquid || Locate(tile, out var across, out _, out _) && horizontal == across;
    }

    /// <summary>在正式施工前复核整条路线。逐跨检查两岸、方向和长度，防止分帧选线时地形改变。</summary>
    internal static bool BuildRoute(List<WorldTile> path)
    {
        for (int i = 0; i < path.Count; i++)
        {
            if (i > 0 && !CanStep(path[i - 1], path[i])) return false;
            if (!path[i].Type.liquid) continue;
            if (i == 0 || !Locate(path[i], out bool horizontal, out var first, out int length) ||
                i + length >= path.Count) return false;
            bool forward = first == path[i] && (length > 1 || path[i - 1] == Step(first, horizontal, false));
            if (path[i - 1] != Step(path[i], horizontal, !forward)) return false;
            for (int n = 0; n < length; n++)
                if (Step(path[i + n], horizontal, forward) != path[i + n + 1]) return false;
            i += length - 1;
        }
        foreach (var tile in path)
            if (tile.Type.liquid && !Paint(tile, null)) return false;
        return true;
    }

    /// <summary>单击水格，铺满两岸间的桥面。</summary>
    internal static bool Paint(WorldTile tile, string power)
    {
        if (!Locate(tile, out bool horizontal, out var first, out int length)) return false;
        var deck = horizontal ? TopTileTypes.BridgeHorizontal : TopTileTypes.BridgeVertical;
        for (int i = 0; i < length; i++, first = Step(first, horizontal, true))
            Change(first, deck);
        return true;
    }

    /// <summary>只拆除同一方向的整跨，保留河床和两端道路。</summary>
    internal static bool Erase(WorldTile tile, string power)
    {
        if (!IsDeck(tile)) return false;
        var deck = tile.top_type;
        bool horizontal = deck == TopTileTypes.BridgeHorizontal;
        while (Step(tile, horizontal, false)?.top_type == deck) tile = Step(tile, horizontal, false);
        while (tile?.top_type == deck)
        {
            Change(tile, null);
            tile = Step(tile, horizontal, true);
        }
        return true;
    }

    /// <summary>通知原版重新计算陆地连通性，航路也要使用新的桥下通道。</summary>
    private static void Change(WorldTile tile, TopTileType deck)
    {
        var old = tile.Type;
        tile.setTopTileType(deck);
        MapAction.checkTileState(tile, old, true);
        WaterConnectivityUpdater.RequestRebuild();
    }
}
