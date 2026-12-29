using System.Collections.Generic;
using Cultiway.Core.SubWorlds.Objects;


namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>场地自生的短期建筑。使用相同占地和耐久检查，不开放受保护空间的普通建设权限。</summary>
internal sealed partial class SubWorldRuntime
{
    /// <summary>临时设施和定期退出的采集点，读档按所属记录重连。</summary>
    internal readonly HashSet<int> Temporary = new();
    private readonly List<int> expired = new();

    /// <summary>受当地权限和出入口限制。出世的材料只绑定到本次分配的新建筑。</summary>
    internal int PlaceTemporary(string assetId, int tile, SubWorldResourceState resource = null)
    {
        if (Evacuating || (!AllowsBuilding && Layer == null) || Temporary.Count >= 8 ||
            Connections?.Doors.Exists(d => d.Tile == tile) == true || Buildings.TryGetAtTile(tile, out _)) return 0;
        var asset = AssetManager.buildings.get(assetId);
        if (!ResolvePlacement(asset, tile, out int variant, out bool flip)) return 0;
        if (resource != null)
        {
            int x = Grid.GetX(tile), y = Grid.GetY(tile);
            if (!TryUseTile(x, y - 1, out _) && !TryUseTile(x, y + 1, out _) &&
                !TryUseTile(x - 1, y, out _) && !TryUseTile(x + 1, y, out _)) return 0;
        }
        int id = Place(asset, tile, variant, flip).Value;
        Temporary.Add(id);
        if (resource != null) Resources.Add(id, resource);
        return id;
    }

    /// <summary>一次性采集点在当地耗尽或到期后撤走，不能拆掉同址重建的设施。</summary>
    private void RetireResources(double now)
    {
        if (Temporary.Count == 0) return;
        foreach (int id in Temporary)
            if (Resources.TryGetValue(id, out var item) && (item.Depleted || now >= item.ExpiresAt))
                expired.Add(id);
        foreach (int id in expired)
        {
            if (!Buildings.TryGetBounds(new LocalObjectId(id), out var bounds)) continue;
            TryRemoveBuildingAt(Grid.GetIndex(bounds.MinX, bounds.MinY));
        }
        expired.Clear();
    }
}
