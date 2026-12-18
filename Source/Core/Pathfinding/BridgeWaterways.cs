using System.Collections.Generic;

namespace Cultiway.Core.Pathfinding;

/// <summary>只为船连接桥两侧的水域，不改变原版的陆地分区。</summary>
internal sealed class BridgeWaterways
{
    /// <summary>一段水面通过相邻桥洞能到达的其他水面。</summary>
    private readonly Dictionary<MapRegion, List<MapRegion>> exits = new();
    /// <summary>桥下的船按相通的水域选港，不能使用桥面所在的陆地区域。</summary>
    private readonly Dictionary<WorldTile, MapRegion> waterBelow = new();
    /// <summary>多座桥串联的水域共享同一份名单。</summary>
    private readonly Dictionary<TileIsland, List<TileIsland>> groups = new();

    /// <summary>先沿相邻桥格找出水口，再连接水口所属的水域。只扫描桥和紧邻的格子。</summary>
    /// <param name="decks">下方仍有水的桥格。</param>
    internal static BridgeWaterways Build(IEnumerable<WorldTile> decks)
    {
        var result = new BridgeWaterways();
        var visited = new HashSet<WorldTile>();
        var span = new List<WorldTile>();
        var shores = new HashSet<MapRegion>();
        foreach (var start in decks)
        {
            if (!visited.Add(start)) continue;
            span.Clear();
            span.Add(start);
            shores.Clear();
            for (int i = 0; i < span.Count; i++)
            {
                foreach (var tile in span[i].neighbours)
                {
                    if (tile.Type.ocean && tile.region?.type == TileLayerType.Ocean) shores.Add(tile.region);
                    else if (RoadTravelSpeed.Underpass(tile) && visited.Add(tile)) span.Add(tile);
                }
            }

            MapRegion first = null;
            foreach (var shore in shores)
            {
                if (first == null)
                {
                    first = shore;
                    foreach (var tile in span) result.waterBelow[tile] = first;
                    continue;
                }
                result.Connect(first, shore);
                result.Connect(shore, first);
                result.Join(first.island, shore.island);
            }
        }
        return result;
    }

    /// <summary>登记可直接通航的水口，平行桥只算一次。</summary>
    /// <param name="from">入口。</param>
    /// <param name="to">出口。</param>
    private void Connect(MapRegion from, MapRegion to)
    {
        if (!exits.TryGetValue(from, out var list)) exits[from] = list = new List<MapRegion>();
        if (!list.Contains(to)) list.Add(to);
    }

    /// <summary>将较小的一组水域并入较大的一组。</summary>
    /// <param name="a">桥一侧的水域。</param>
    /// <param name="b">桥另一侧的水域。</param>
    private void Join(TileIsland a, TileIsland b)
    {
        if (a == null || b == null || a == b) return;
        if (!groups.TryGetValue(a, out var left)) groups[a] = left = new List<TileIsland> { a };
        if (!groups.TryGetValue(b, out var right)) groups[b] = right = new List<TileIsland> { b };
        if (left == right) return;
        if (left.Count < right.Count) (left, right) = (right, left);
        foreach (var island in right) groups[island] = left;
        left.AddRange(right);
    }

    /// <summary>查询附近可穿桥到达的水面。</summary>
    /// <param name="region">船所在的区域。</param>
    internal List<MapRegion> Exits(MapRegion region) =>
        region != null && exits.TryGetValue(region, out var list) ? list : null;

    /// <summary>把船所在格换成水域，普通陆地没有对应水域。</summary>
    /// <param name="tile">船或泊位所在格。</param>
    internal MapRegion Water(WorldTile tile) => tile?.Type?.ocean == true ? tile.region :
        RoadTravelSpeed.Underpass(tile) && waterBelow.TryGetValue(tile, out var region) ? region : null;

    /// <summary>列出经桥连通的所有水域，没有跨域桥时沿用原版。</summary>
    /// <param name="island">起点水域。</param>
    internal List<TileIsland> Group(TileIsland island) =>
        island != null && groups.TryGetValue(island, out var list) ? list : null;

    /// <summary>两个水格之间是否有连续水路。</summary>
    /// <param name="from">船所在格。</param>
    /// <param name="to">目标水格。</param>
    internal bool Connected(WorldTile from, WorldTile to)
    {
        var a = Water(from)?.island;
        var b = Water(to)?.island;
        return a != null && b != null && (a == b || Group(a) is { } group && group == Group(b));
    }
}
