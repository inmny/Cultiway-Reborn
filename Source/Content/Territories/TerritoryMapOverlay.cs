using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Cultiway.Content.Territories;

/// <summary>在原版地图图层显示各块地区，工作线程只读取已发布的颜色。</summary>
internal static class TerritoryMapOverlay
{
    /// <summary>定制地区地图开关的稳定编号。</summary>
    internal const string ToggleName = "cultiway_territories_layer";
    /// <summary>地区范围、选择和名称变化时通知名称图层重建。</summary>
    internal static int Revision { get; private set; }
    /// <summary>区分不同区域的领域颜色。</summary>
    private static readonly Color32[] palette =
    {
        new(70, 190, 245, 75), new(120, 220, 120, 75), new(220, 130, 245, 75),
        new(245, 150, 80, 75), new(70, 220, 205, 75), new(240, 110, 155, 75)
    };
    /// <summary>当前不可变的显示快照。</summary>
    private static Snapshot snapshot = new(0);

    /// <summary>只在编辑和选择改变时生成地区格子的颜色，不复制全图地形。</summary>
    /// <param name="regions">当前世界的地区。</param>
    /// <param name="selected">正在编辑的地区。</param>
    /// <param name="zoneCount">原版地区格子数量。</param>
    internal static void Publish(IEnumerable<CustomTerritory> regions, CustomTerritory selected, int zoneCount)
    {
        var updated = new Snapshot(zoneCount);
        foreach (CustomTerritory region in regions)
        {
            Color32 color = region == selected ? new Color32(255, 235, 120, 100) : palette[(region.Id - 1) % palette.Length];
            foreach (int zone in region.Zones)
            {
                updated.Ids[zone] = region.Id;
                updated.Colors[zone] = color;
            }
        }
        Volatile.Write(ref snapshot, updated);
        Revision++;
        ModClass.I.CustomMapModeManager.InvalidateCurrentMapMode();
    }

    /// <summary>逐地块读取填色，并仅在不同地区相接的位置描边。</summary>
    /// <param name="tile">原版正在绘制的地块。</param>
    /// <param name="color">输出填色或边线颜色。</param>
    internal static void Render(WorldTile tile, ref Color32 color)
    {
        Paint(Volatile.Read(ref snapshot), tile, ref color);
    }

    /// <summary>手绘地区和行政辖区共用边线算法，图层各自持有独立的颜色表。</summary>
    internal static void Paint(Snapshot view, WorldTile tile, ref Color32 color)
    {
        TileZone zone = tile.zone;
        if ((uint)zone.id >= (uint)view.Ids.Length || view.Ids[zone.id] == 0)
        {
            color = new Color32(0, 0, 0, 0);
            return;
        }
        int id = view.Ids[zone.id];
        color = view.Colors[zone.id];
        if (tile.x % 8 == 0 && IsBorder(zone.zone_left, tile.y)
            || tile.x % 8 == 7 && IsBorder(zone.zone_right, tile.y)
            || tile.y % 8 == 0 && IsBorder(zone.zone_down, tile.x)
            || tile.y % 8 == 7 && IsBorder(zone.zone_up, tile.x))
        {
            if (view.Borders == null) color.a = 230;
            else color = view.Borders[zone.id];
        }

        // 两边沿同一世界坐标画两格、空两格，横竖转角只要有一条实线就保留。
        bool IsBorder(TileZone other, int along)
        {
            if (other == null || (uint)other.id >= (uint)view.Ids.Length) return true;
            if (view.Ids[other.id] == id) return false;
            return view.Kingdoms == null || view.Kingdoms[other.id] != view.Kingdoms[zone.id] || (along & 3) < 2;
        }
    }

    /// <summary>换世界后立即移除旧颜色。</summary>
    internal static void Clear()
    {
        Volatile.Write(ref snapshot, new Snapshot(0));
        Revision++;
    }

    /// <summary>一起发布区域编号和颜色，避免渲染读到编辑中的数据。</summary>
    internal sealed class Snapshot
    {
        /// <summary>按格子编号排列的区域编号。</summary>
        internal readonly int[] Ids;
        /// <summary>按格子编号排列的填色。</summary>
        internal readonly Color32[] Colors;
        /// <summary>仅行政图层记录国家编号和国界颜色，避免同色国家之间出现虚线。</summary>
        internal readonly long[] Kingdoms;
        internal readonly Color32[] Borders;
        /// <summary>分配本世界的格子显示数据。</summary>
        /// <param name="count">格子数量。</param>
        /// <param name="administrative">是否需要区分国界与内部边界。</param>
        internal Snapshot(int count, bool administrative = false)
        {
            Ids = new int[count];
            Colors = new Color32[count];
            if (!administrative) return;
            Kingdoms = new long[count];
            Borders = new Color32[count];
        }
    }
}
