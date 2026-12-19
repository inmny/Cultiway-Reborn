using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.SubWorlds.Generation;
using UnityEngine;

namespace Cultiway.Content.SpiritVeins;

internal sealed partial class WonderField
{
    /// <summary>风穴让浮山的外部投影环绕登临台缓慢游移。山上物件采用山体局部坐标。</summary>
    private bool Drift(NaturalSite site)
    {
        if (site.Bed == null || site.Ground == null || site.Months % 3 != 0 || site.Layout.Composition is not { Space: RegionSpace.Floating } plan)
            return false;
        float lift = 0;
        foreach (var source in plan.Nodes)
            if (source.Kind == RegionSource.Wind) lift = Mathf.Max(lift, source.Integrity * plan.Features[source.Part].Life);
        if (lift < .42f) return false;
        float turn = site.Months * Mathf.PI / 72;
        int x = Mathf.RoundToInt(5 * Mathf.Sin(turn));
        int y = Mathf.RoundToInt(3 * Mathf.Sin(turn * 2));
        if (x == site.OffsetX && y == site.OffsetY) return false;

        // 只撤下本次覆盖。已开田、改土、建设的地点不再由山影接管。
        foreach (var pair in site.Bed)
        {
            var cell = World.world.tiles_list[pair.Key];
            if (!footprint.TryGetValue(pair.Key, out var previous) || previous.Site != site) continue;
            var expected = site.Outside?.ContainsKey(pair.Key) == true ? TopTileTypes.Cinder : previous.Cover;
            if (!Soil(cell) || cell.hasBuilding() || cell.top_type != expected || cell.zone?.city != null)
            {
                site.Excluded.Add(pair.Key);
                continue;
            }
            cell.setTileTypes(cell.main_type, string.IsNullOrEmpty(pair.Value) ? null : AssetManager.top_tiles.get(pair.Value));
        }
        site.Bed.Clear();
        site.Outside?.Clear();
        foreach (int key in footprint.Where(e => e.Value.Site == site).Select(e => e.Key).ToArray()) footprint.Remove(key);
        site.OffsetX = x;
        site.OffsetY = y;
        Index(site);
        Landscape(site);
        return true;
    }
}
