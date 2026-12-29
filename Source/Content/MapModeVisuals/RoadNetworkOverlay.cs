using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.MapModeVisuals;

/// <summary>按地表收集实际路网，只有打开图层时才更新。地图线程只读发布后的路格。</summary>
internal static class RoadNetworkOverlay
{
    private enum Surface : byte { Road, Official, Bridge }
    private static volatile Dictionary<int, Surface> image;
    private static float nextRefresh;

    /// <summary>换世界时释放旧路网并允许立即刷新。</summary>
    internal static void Clear()
    {
        image = null;
        nextRefresh = 0;
    }

    /// <summary>主线程每秒检查一次已铺路格。桥面优先，未施工和被毁的官道路段留空。</summary>
    internal static bool Publish()
    {
        float now = Time.unscaledTime;
        if (now < nextRefresh) return false;
        nextRefresh = now + 1;
        var previous = image;
        var roads = new Dictionary<int, Surface>(previous?.Count ?? 0);
        foreach (var surface in AssetManager.top_tiles.list)
        {
            if (!RoadConstruction.IsRoadSurface(surface)) continue;
            var kind = RoadBridge.IsBridge(surface) ? Surface.Bridge : Surface.Road;
            foreach (var tile in surface.hashset)
                if (tile.top_type == surface && RoadConstruction.HasRoadBed(tile))
                    roads[tile.tile_id] = kind;
        }
        foreach (var route in IntercityRoads.OfficialRoutes())
            foreach (int id in route.tiles)
                if (roads.TryGetValue(id, out var type) && type == Surface.Road)
                    roads[id] = Surface.Official;

        if (previous != null && roads.Count == previous.Count)
        {
            bool same = true;
            foreach (var pair in roads)
                if (!previous.TryGetValue(pair.Key, out var type) || type != pair.Value)
                {
                    same = false;
                    break;
                }
            if (same) return false;
        }
        image = roads;
        return true;
    }

    /// <summary>压暗背景，浅色显示普通道路，金色显示官道，青色显示所有桥面和护栏。</summary>
    internal static void Render(WorldTile tile, ref Color32 color)
    {
        var current = image;
        if (current == null || !current.TryGetValue(tile.tile_id, out var type))
        {
            color = new Color32(12, 20, 34, 124);
            return;
        }
        color = type switch
        {
            Surface.Bridge => new Color32(36, 239, 255, 255),
            Surface.Official => new Color32(255, 165, 24, 255),
            _ => new Color32(255, 249, 221, 243)
        };
    }
}
