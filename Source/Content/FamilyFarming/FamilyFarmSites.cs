using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Content.FamilyFarming;

/// <summary>以城区为中心排列矩形田块，分批检查相邻位置。</summary>
internal sealed class FamilyFarmSites
{
    /// <summary>田块最外沿距离城区边缘最多三十二格。</summary>
    internal const int Reach = 32;
    /// <summary>城区中心和横纵半径。</summary>
    internal readonly (int cx, int cy, int hx, int hy) Bounds;
    /// <summary>不同田块尺寸各自的候选与进度，供全村家庭共用。</summary>
    private readonly Dictionary<(int width, int height), Search> searches = new();

    /// <summary>在一个区块内居中或贴边摆放整田，保持农户指定的长宽。</summary>
    internal static IEnumerable<(int x, int y)> InZone(int x, int y, int width, int height)
    {
        int dx = Config.CITY_ZONE_SIZE - width, dy = Config.CITY_ZONE_SIZE - height;
        if (dx < 0 || dy < 0) yield break;
        for (int i = 0; i <= dx; i++)
        for (int j = 0; j <= dy; j++)
            yield return (x + i, y + j);
    }

    /// <summary>常规田网落空时，轮流检查最多四个本地区块。地格间隔仍由原来的整田检查决定。</summary>
    internal IEnumerable<(int x, int y)> LocalSites(List<int> parts, int width, int height)
    {
        if (width > Config.CITY_ZONE_SIZE || height > Config.CITY_ZONE_SIZE) yield break;
        var search = ForSize(width, height);
        int budget = 16;
        for (int i = 0; i < Math.Min(4, parts.Count); i++)
        {
            if (search.Zone >= parts.Count) search.Zone = 0;
            var zone = World.world.zone_calculator.getZoneByID(parts[search.Zone]);
            int index = 0;
            foreach (var position in InZone(zone.x * Config.CITY_ZONE_SIZE, zone.y * Config.CITY_ZONE_SIZE, width, height))
            {
                if (index++ < search.Offset) continue;
                if (budget-- == 0) yield break;
                search.Offset = index;
                yield return position;
            }
            search.Offset = 0;
            search.Zone++;
        }
    }

    /// <summary>一种尺寸的有序候选，不保存到世界存档。</summary>
    private sealed class Search
    {
        /// <summary>按距城区远近排列的左下角。</summary>
        internal List<(int x, int y)> Positions;
        /// <summary>下一次继续检查的位置。</summary>
        internal int Cursor;
        /// <summary>当前检查的本地区块和区块内位置。</summary>
        internal int Zone, Offset;
    }

    /// <summary>有城墙规划时从墙外开始找地。</summary>
    internal readonly bool HasWall;

    /// <summary>建立当前城区的找地进度。</summary>
    /// <param name="bounds">城区中心和横纵半径。</param>
    internal FamilyFarmSites((int cx, int cy, int hx, int hy) bounds, bool hasWall)
    {
        Bounds = bounds;
        HasWall = hasWall;
    }

    /// <summary>田块必须完整位于城区周边，不能只让最近一角靠近。</summary>
    /// <param name="plot">需要检查的矩形。</param>
    internal bool Contains(FamilyFarmPlot plot) => plot.X >= Bounds.cx - Bounds.hx - Reach &&
        plot.Y >= Bounds.cy - Bounds.hy - Reach && plot.X + plot.Width - 1 <= Bounds.cx + Bounds.hx + Reach &&
        plot.Y + plot.Height - 1 <= Bounds.cy + Bounds.hy + Reach;

    /// <summary>矩形到城区边缘的格数，城区范围内为零。</summary>
    /// <param name="plot">用于比较远近的矩形。</param>
    internal int Distance(FamilyFarmPlot plot) => Math.Max(0, Math.Max(
        Math.Max(Bounds.cx - Bounds.hx - (plot.X + plot.Width - 1), plot.X - Bounds.cx - Bounds.hx),
        Math.Max(Bounds.cy - Bounds.hy - (plot.Y + plot.Height - 1), plot.Y - Bounds.cy - Bounds.hy)));

    /// <summary>田网和本地区块按相同尺寸分别记录进度。</summary>
    private Search ForSize(int width, int height)
    {
        if (!searches.TryGetValue((width, height), out var search))
        {
            search = new Search { Positions = Arrange(width, height) };
            searches.Add((width, height), search);
        }
        return search;
    }

    /// <summary>每次最多检查十六个候选，随后从原位置继续，不重复从城心扫描。</summary>
    internal IEnumerable<(int x, int y)> Next(int width, int height)
    {
        var search = ForSize(width, height);
        for (int n = 0, count = Math.Min(16, search.Positions.Count); n < count; n++)
        {
            if (search.Cursor >= search.Positions.Count) search.Cursor = 0;
            yield return search.Positions[search.Cursor++];
        }
    }

    /// <summary>旧田释放后优先重新利用靠近城区的空位。</summary>
    internal void Reset() { foreach (var search in searches.Values) search.Cursor = search.Zone = search.Offset = 0; }

    /// <summary>沿城墙外侧逐排找地，单格菜地逐格检查。异形城墙外接矩形中的空位留到最后。</summary>
    private List<(int x, int y)> Arrange(int width, int height)
    {
        int gap = width == 1 && height == 1 ? 0 : 1;
        int stepX = width + gap, stepY = height + gap;
        int anchorX = Bounds.cx - width / 2, anchorY = Bounds.cy - height / 2;
        int columns = (Bounds.hx + Reach) / stepX + 1;
        int rows = (Bounds.hy + Reach) / stepY + 1;
        var plots = new List<(int x, int y, int distance, int side)>();
        var plot = new FamilyFarmPlot { Width = width, Height = height };
        for (int row = -rows; row <= rows; row++)
        for (int column = -columns; column <= columns; column++)
        {
            plot.X = anchorX + column * stepX;
            plot.Y = anchorY + row * stepY;
            if (!Contains(plot) || plot.X < 1 || plot.Y < 1 || plot.X + width >= MapBox.width ||
                plot.Y + height >= MapBox.height) continue;
            int distance = Distance(plot);
            if (HasWall && distance == 0) distance = Reach + 1;
            int side = distance == 0 ? Math.Abs(row) :
                plot.Y + height <= Bounds.cy - Bounds.hy ? 0 : plot.Y > Bounds.cy + Bounds.hy ? 1 :
                plot.X < Bounds.cx - Bounds.hx ? 2 : 3;
            plots.Add((plot.X, plot.Y, distance, side));
        }
        return plots.OrderBy(p => p.distance).ThenBy(p => p.side).ThenBy(p => p.y).ThenBy(p => p.x)
            .Select(p => (p.x, p.y)).ToList();
    }
}
