using System;
using System.Collections.Generic;

namespace Cultiway.Content.VillageMilitary;

/// <summary>可由国家军制选用的阵型。</summary>
public enum BattleShape { Line, Wings, Square, Column }

/// <summary>计算阵型宽度和各人的占格，地图放置时再整体转向。</summary>
internal static class BattleGrid
{
    /// <summary>预览、手动放置和自动行军使用同一宽度。</summary>
    internal static int Width(int area, BattleShape shape) => Math.Max(2, (int)Math.Ceiling(
        Math.Sqrt(area * (shape switch { BattleShape.Square => 1d, BattleShape.Column => .16d, _ => 4d }))));

    /// <summary>以实际占地的中心格为轴顺时针旋转。偶数边固定选靠左下的中心格，避免转动时换轴。</summary>
    internal static void PlaceAt(Dictionary<long, (int x, int y)[]> grid, int x, int y, int turns)
    {
        if (grid.Count == 0) return;
        int left = int.MaxValue, right = int.MinValue, bottom = int.MaxValue, top = int.MinValue;
        foreach (var cells in grid.Values)
        foreach (var cell in cells)
        {
            left = Math.Min(left, cell.x);
            right = Math.Max(right, cell.x);
            bottom = Math.Min(bottom, cell.y);
            top = Math.Max(top, cell.y);
        }
        int pivotX = left + (right - left) / 2, pivotY = bottom + (top - bottom) / 2;
        foreach (var cells in grid.Values)
        for (int i = 0; i < cells.Length; i++)
        {
            int a = cells[i].x - pivotX, b = cells[i].y - pivotY;
            cells[i] = (turns & 3) switch
            {
                1 => (x + b, y - a),
                2 => (x - a, y - b),
                3 => (x - b, y + a),
                _ => (x + a, y + b)
            };
        }
    }

    /// <summary>根据朝向和每人占地换行，返回主格在前的完整坐标。宽度不足时拒绝整次部署。</summary>
    internal static bool Pack(IEnumerable<(long id, int cells)> members, int x, int y, int endX, int endY,
        Dictionary<long, (int x, int y)[]> result, BattleShape shape = BattleShape.Line)
    {
        result.Clear();
        bool horizontal = Math.Abs(endX - x) >= Math.Abs(endY - y);
        int stepX = horizontal ? (endX >= x ? 1 : -1) : 0;
        int stepY = horizontal ? 0 : (endY >= y ? 1 : -1);
        int length = 1 + Math.Max(Math.Abs(endX - x), Math.Abs(endY - y));
        int column = 0, row = 0, depth = 0;
        foreach (var member in members)
        {
            int width = member.cells == 4 ? 2 : 1;
            if (width > length || result.ContainsKey(member.id) || member.cells is not (1 or 2 or 4))
            {
                result.Clear();
                return false;
            }
            if (column + width > length)
            {
                row += depth + (shape == BattleShape.Wings ? 1 : 0);
                column = depth = 0;
            }
            var cells = new (int x, int y)[member.cells];
            int bend = shape == BattleShape.Wings ? Math.Abs(2 * column + width - length) / 5 : 0;
            for (int i = 0; i < cells.Length; i++)
            {
                int across = column + i % width, behind = row + bend + i / width;
                cells[i] = (x + across * stepX + behind * stepY, y + across * stepY - behind * stepX);
            }
            result.Add(member.id, cells);
            depth = Math.Max(depth, member.cells / width);
            column += width;
        }
        return result.Count != 0;
    }
}
