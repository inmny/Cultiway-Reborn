using System.Collections.Generic;
using Cultiway.Content.Railways;
using Cultiway.Core.Pathfinding;

namespace Cultiway.Content;

/// <summary>桥面材料对应的最大连续水格数，不计两岸。</summary>
internal enum BridgeGrade
{
    /// <summary>土路上的木桥。</summary>
    Wood = 4,
    /// <summary>石板路上的石桥。</summary>
    Stone = 8,
    /// <summary>柏油路上的钢桥。</summary>
    Steel = 16
}

/// <summary>直桥在两岸之间一次成跨，只改变地表，不填海、不挖地。</summary>
internal static class RoadBridge
{
    /// <summary>车辆瞭望和撤离时可能遇到的最长桥面。</summary>
    internal const int Limit = (int)BridgeGrade.Steel;

    /// <summary>返回桥面横向占用的格数。</summary>
    internal static int Width(BridgeGrade grade) => grade switch
    {
        BridgeGrade.Steel => 3,
        BridgeGrade.Stone => 2,
        _ => 1
    };

    /// <summary>识别所有材料的东西向桥面。</summary>
    /// <param name="deck">准备判断的地表。</param>
    internal static bool IsHorizontal(TopTileType deck) => deck != null &&
        (deck == TopTileTypes.BridgeHorizontal || deck == TopTileTypes.StoneBridgeHorizontal ||
         deck == TopTileTypes.SteelBridgeHorizontal || deck == TopTileTypes.StoneBridgeHorizontalBottom ||
         deck == TopTileTypes.StoneBridgeHorizontalTop || deck == TopTileTypes.SteelBridgeHorizontalBottom ||
         deck == TopTileTypes.SteelBridgeHorizontalTop);

    /// <summary>区分桥面和普通铺装，不能把相邻桥面当作下一座桥的岸。</summary>
    internal static bool IsDeck(WorldTile tile) => tile?.top_type != null &&
        IsBridge(tile.top_type);

    /// <summary>识别中心桥面和四种边缘护栏地皮。</summary>
    internal static bool IsBridge(TopTileType deck) => deck != null &&
        (IsHorizontal(deck) || deck == TopTileTypes.BridgeVertical || deck == TopTileTypes.StoneBridgeVertical ||
         deck == TopTileTypes.SteelBridgeVertical || deck == TopTileTypes.StoneBridgeVerticalLeft ||
         deck == TopTileTypes.StoneBridgeVerticalRight || deck == TopTileTypes.SteelBridgeVerticalLeft ||
         deck == TopTileTypes.SteelBridgeVerticalRight);

    /// <summary>按材料和走向选择实际铺设的地皮。</summary>
    /// <param name="grade">桥面材料。</param>
    /// <param name="horizontal">是否为东西向。</param>
    internal static TopTileType Deck(BridgeGrade grade, bool horizontal) => grade switch
    {
        BridgeGrade.Steel => horizontal ? TopTileTypes.SteelBridgeHorizontal : TopTileTypes.SteelBridgeVertical,
        BridgeGrade.Stone => horizontal ? TopTileTypes.StoneBridgeHorizontal : TopTileTypes.StoneBridgeVertical,
        _ => horizontal ? TopTileTypes.BridgeHorizontal : TopTileTypes.BridgeVertical
    };

    /// <summary>按桥面边缘选择带护栏的地皮，first 和 last 是两侧边缘。</summary>
    internal static TopTileType EdgeDeck(BridgeGrade grade, bool horizontal, bool first, bool last)
    {
        if (grade == BridgeGrade.Wood || (!first && !last)) return Deck(grade, horizontal);
        if (horizontal)
            return grade == BridgeGrade.Steel
                ? (first ? TopTileTypes.SteelBridgeHorizontalBottom : TopTileTypes.SteelBridgeHorizontalTop)
                : (first ? TopTileTypes.StoneBridgeHorizontalBottom : TopTileTypes.StoneBridgeHorizontalTop);
        return grade == BridgeGrade.Steel
            ? (first ? TopTileTypes.SteelBridgeVerticalLeft : TopTileTypes.SteelBridgeVerticalRight)
            : (first ? TopTileTypes.StoneBridgeVerticalLeft : TopTileTypes.StoneBridgeVerticalRight);
    }

    /// <summary>返回同一材料和方向的中心、边缘桥面资产。</summary>
    internal static IEnumerable<TopTileType> AllDecks(BridgeGrade grade, bool horizontal)
    {
        yield return Deck(grade, horizontal);
        if (grade != BridgeGrade.Wood)
        {
            yield return EdgeDeck(grade, horizontal, true, false);
            yield return EdgeDeck(grade, horizontal, false, true);
        }
    }

    /// <summary>沿同一轴向进退一格。</summary>
    private static WorldTile Step(WorldTile tile, bool horizontal, bool forward) => horizontal
        ? forward ? tile.tile_right : tile.tile_left
        : forward ? tile.tile_up : tile.tile_down;

    /// <summary>沿桥面的另一条平行线移动。</summary>
    private static WorldTile Parallel(WorldTile tile, bool horizontal, int offset)
    {
        while (offset != 0)
        {
            bool forward = offset > 0;
            tile = horizontal
                ? (forward ? tile.tile_up : tile.tile_down)
                : (forward ? tile.tile_right : tile.tile_left);
            if (tile == null) return null;
            offset += forward ? -1 : 1;
        }
        return tile;
    }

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
    private static int Measure(WorldTile center, bool horizontal, BridgeGrade grade, out WorldTile first)
    {
        first = center;
        int length = 1;
        for (int side = 0; side < 2; side++)
        {
            var tile = Step(center, horizontal, side != 0);
            while (Water(tile))
            {
                if (++length > (int)grade) return 0;
                if (side == 0) first = tile;
                tile = Step(tile, horizontal, side != 0);
            }
            if (!Bank(tile)) return 0;
        }
        return length;
    }

    /// <summary>两种方向都可跨越时优先较短者。两端同时看得到陆地才允许落桥。</summary>
    private static bool Locate(WorldTile tile, BridgeGrade grade, out bool horizontal, out WorldTile first, out int length)
    {
        horizontal = false; first = null; length = 0;
        if (!Water(tile)) return false;
        int width = Measure(tile, true, grade, out var left);
        int height = Measure(tile, false, grade, out var bottom);
        horizontal = width != 0 && (height == 0 || width <= height);
        first = horizontal ? left : bottom;
        length = horizontal ? width : height;
        return length > 0;
    }

    /// <summary>找到包含点击格的整幅并行桥面，所有排都必须跨过同一段水。</summary>
    private static bool LocateWide(WorldTile center, BridgeGrade grade, out bool horizontal,
        out List<WorldTile> starts, out int length)
    {
        horizontal = false;
        starts = null;
        length = 0;
        if (!Locate(center, grade, out horizontal, out _, out length)) return false;
        int width = Width(grade);
        for (int begin = -width + 1; begin <= 0; begin++)
        {
            var candidate = new List<WorldTile>(width);
            bool valid = true;
            for (int offset = begin; offset < begin + width; offset++)
            {
                var row = Parallel(center, horizontal, offset);
                if (!Locate(row, grade, out bool rowHorizontal, out var rowStart, out int rowLength) ||
                    rowHorizontal != horizontal || rowLength != length)
                {
                    valid = false;
                    break;
                }
                candidate.Add(rowStart);
            }
            if (valid)
            {
                starts = candidate;
                return true;
            }
        }
        return false;
    }

    /// <summary>仅用于道路规划，普通单位不能在待建水面步行。</summary>
    /// <param name="tile">选线经过的水格。</param>
    /// <param name="grade">当前可用的桥梁材料。</param>
    internal static bool CanSpan(WorldTile tile, BridgeGrade grade) => Locate(tile, grade, out _, out _, out _);

    /// <summary>水面上必须直行，不能以拐弯或沿河铺路绕过跨度限制。</summary>
    internal static bool CanStep(WorldTile from, WorldTile to)
    {
        bool horizontal = from.y == to.y;
        return RailwayCrossing.CanStep(from, to) && Along(from, horizontal) && Along(to, horizontal);
    }

    /// <summary>规划时统一桥向，已经建好的桥按地皮朝向判断。</summary>
    private static bool Along(WorldTile tile, bool horizontal)
    {
        if (IsDeck(tile)) return horizontal == IsHorizontal(tile.top_type);
        return !tile.main_type.liquid || Locate(tile, BridgeGrade.Steel, out var across, out _, out _) && horizontal == across;
    }

    /// <summary>在正式施工前复核整条路线。逐跨检查两岸、方向和长度，防止分帧选线时地形改变。</summary>
    /// <param name="path">含桥头的完整路线。</param>
    /// <param name="grade">开工时可用的桥梁材料。</param>
    internal static bool BuildRoute(List<WorldTile> path, BridgeGrade grade)
    {
        for (int i = 0; i < path.Count; i++)
        {
            if (i > 0 && !CanStep(path[i - 1], path[i])) return false;
            if (!path[i].Type.liquid) continue;
            if (i == 0 || !LocateWide(path[i], grade, out bool horizontal, out var starts, out int length) ||
                i + length >= path.Count) return false;
            var first = starts[Width(grade) / 2];
            bool forward = first == path[i] && (length > 1 || path[i - 1] == Step(first, horizontal, false));
            if (path[i - 1] != Step(path[i], horizontal, !forward)) return false;
            for (int n = 0; n < length; n++)
                if (Step(path[i + n], horizontal, forward) != path[i + n + 1]) return false;
            i += length - 1;
        }
        // 全线通过检查后按已核实的路线铺桥，避免施工途中重新选向。
        for (int i = 1; i < path.Count; i++)
            if (path[i].Type.liquid && LocateWide(path[i], grade, out bool horizontal, out var starts, out int length))
                foreach (var start in starts)
                {
                    var current = start;
                    for (int n = 0; n < length; n++)
                    {
                        Change(current, EdgeDeck(grade, horizontal, starts.IndexOf(start) == 0,
                            starts.IndexOf(start) == starts.Count - 1));
                        current = Step(current, horizontal, true);
                    }
                }
        return true;
    }

    /// <summary>单击水格铺满两岸，点击已有桥面时只允许整跨升级。</summary>
    /// <param name="tile">水面或桥面。</param>
    /// <param name="grade">要铺设的材料。</param>
    internal static bool Paint(WorldTile tile, BridgeGrade grade)
    {
        if (IsDeck(tile)) return Upgrade(tile, grade);
        if (!LocateWide(tile, grade, out bool horizontal, out var starts, out int length)) return false;
        foreach (var start in starts)
        {
            var current = start;
            for (int i = 0; i < length; i++)
            {
                int row = starts.IndexOf(start);
                Change(current, EdgeDeck(grade, horizontal, row == 0, row == starts.Count - 1));
                current = Step(current, horizontal, true);
            }
        }
        return true;
    }

    /// <summary>桥头道路换铺时一并升级相接的旧桥，忽略从桥侧经过的道路。</summary>
    /// <param name="bank">刚换铺的陆地路格。</param>
    /// <param name="grade">新路面对应的桥梁等级。</param>
    internal static void UpgradeFromBank(WorldTile bank, BridgeGrade grade)
    {
        foreach (var next in bank.neighbours)
            if (IsDeck(next) && CanStep(bank, next)) Upgrade(next, grade);
    }

    /// <summary>路面升级时沿原方向换整跨桥面，不降低已建桥梁的等级。</summary>
    /// <param name="tile">原有桥面。</param>
    /// <param name="grade">新路面对应的桥梁等级。</param>
    internal static bool Upgrade(WorldTile tile, BridgeGrade grade)
    {
        if (!IsDeck(tile)) return false;
        var anchor = tile;
        bool horizontal = IsHorizontal(tile.top_type);
        var old = tile.top_type;
        if (grade == BridgeGrade.Wood || old == Deck(grade, horizontal) || old == Deck(BridgeGrade.Steel, horizontal))
            return false;
        while (Step(tile, horizontal, false) is { } previous && IsSameDeck(previous.top_type, old)) tile = previous;
        var end = tile;
        int length = 0;
        while (end != null && IsSameDeck(end.top_type, old))
        {
            if (++length > (int)grade || !end.main_type.ocean || !end.main_type.liquid) return false;
            end = Step(end, horizontal, true);
        }
        if (!Bank(Step(tile, horizontal, false)) || !Bank(end)) return false;
        var deck = Deck(grade, horizontal);
        var rows = new List<WorldTile>();
        int targetWidth = Width(grade);
        for (int begin = -targetWidth + 1; begin <= 0 && rows.Count == 0; begin++)
        {
            var candidate = new List<WorldTile>(targetWidth);
            bool valid = true;
            for (int offset = begin; offset < begin + targetWidth; offset++)
            {
                var row = Parallel(anchor, horizontal, offset);
                if (row == null) { valid = false; break; }
                if (IsSameDeck(row.top_type, old))
                {
                    var rowStart = row;
                    while (Step(rowStart, horizontal, false) is { } previous && IsSameDeck(previous.top_type, old)) rowStart = previous;
                    var rowEnd = rowStart;
                    int rowLength = 0;
                    while (rowEnd != null && IsSameDeck(rowEnd.top_type, old)) { rowLength++; rowEnd = Step(rowEnd, horizontal, true); }
                    if (rowLength != length) { valid = false; break; }
                    candidate.Add(rowStart);
                }
                else if (Locate(row, grade, out bool rowHorizontal, out var rowStart, out int rowLength) &&
                         rowHorizontal == horizontal && rowLength == length)
                    candidate.Add(rowStart);
                else { valid = false; break; }
            }
            if (valid) rows = candidate;
        }
        if (rows.Count != targetWidth) return false;
        foreach (var row in rows)
        {
            var current = row;
            for (int i = 0; i < length; i++)
            {
                int rowIndex = rows.IndexOf(row);
                Change(current, EdgeDeck(grade, horizontal, rowIndex == 0, rowIndex == rows.Count - 1));
                current = Step(current, horizontal, true);
            }
        }
        return true;
    }

    /// <summary>只拆除同一方向的整跨，保留河床和两端道路。</summary>
    internal static bool Erase(WorldTile tile, string power)
    {
        if (!IsDeck(tile)) return false;
        var deck = tile.top_type;
        bool horizontal = IsHorizontal(deck);
        while (Step(tile, horizontal, false) is { } previous && IsSameDeck(previous.top_type, deck)) tile = previous;
        var rows = new List<WorldTile> { tile };
        for (int offset = 1; offset < Width(BridgeGradeFrom(deck)) && rows.Count < Width(BridgeGradeFrom(deck)); offset++)
            foreach (int sign in new[] { -1, 1 })
            {
                if (rows.Count >= Width(BridgeGradeFrom(deck))) break;
                var row = Parallel(tile, horizontal, sign * offset);
                if (row == null || !IsSameDeck(row.top_type, deck)) continue;
                while (Step(row, horizontal, false) is { } previous && IsSameDeck(previous.top_type, deck)) row = previous;
                rows.Add(row);
            }
        foreach (var row in rows)
        {
            var current = row;
            while (current != null && IsSameDeck(current.top_type, deck))
            {
                Change(current, null);
                current = Step(current, horizontal, true);
            }
        }
        return true;
    }

    /// <summary>从已登记的桥面资产还原材料等级。</summary>
    private static BridgeGrade BridgeGradeFrom(TopTileType deck) =>
        deck == TopTileTypes.SteelBridgeHorizontal || deck == TopTileTypes.SteelBridgeVertical ||
        deck == TopTileTypes.SteelBridgeHorizontalBottom || deck == TopTileTypes.SteelBridgeHorizontalTop ||
        deck == TopTileTypes.SteelBridgeVerticalLeft || deck == TopTileTypes.SteelBridgeVerticalRight ? BridgeGrade.Steel :
        deck == TopTileTypes.StoneBridgeHorizontal || deck == TopTileTypes.StoneBridgeVertical ||
        deck == TopTileTypes.StoneBridgeHorizontalBottom || deck == TopTileTypes.StoneBridgeHorizontalTop ||
        deck == TopTileTypes.StoneBridgeVerticalLeft || deck == TopTileTypes.StoneBridgeVerticalRight ? BridgeGrade.Stone :
        BridgeGrade.Wood;

    /// <summary>比较同一桥梁中的中心格和边缘护栏格。</summary>
    private static bool IsSameDeck(TopTileType left, TopTileType right) =>
        IsBridge(left) && IsBridge(right) && IsHorizontal(left) == IsHorizontal(right) &&
        BridgeGradeFrom(left) == BridgeGradeFrom(right);

    /// <summary>通知原版重新计算陆地连通性，航路也要使用新的桥下通道。</summary>
    private static void Change(WorldTile tile, TopTileType deck)
    {
        var old = tile.Type;
        tile.setTopTileType(deck);
        MapAction.checkTileState(tile, old, true);
        WaterConnectivityUpdater.RequestRebuild();
    }
}
