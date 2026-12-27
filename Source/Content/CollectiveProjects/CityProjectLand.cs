using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Cultiway.Content.CollectiveProjects;

/// <summary>仅在城市有可用能力时打开规划范围。领土按分区成员变化重建，环境由相邻城市共用。</summary>
internal sealed class CityProjectLand
{
    /// <summary>城市消失后引用随之释放。</summary>
    private static ConditionalWeakTable<City, CityProjectLand> cities = new();
    /// <summary>交界处的无主区域只维护一份危险地块。</summary>
    private static readonly Dictionary<TileZone, ZoneHazards> environment = new();
    /// <summary>原版区域按自有、相邻顺序去重，保持候选次序。</summary>
    private readonly List<TileZone> zones = new();
    /// <summary>本次收集遇到的合法区域。</summary>
    private readonly HashSet<TileZone> current = new();
    /// <summary>普通规划共用地块列表。</summary>
    internal readonly List<WorldTile> Tiles = new();
    /// <summary>只用于规划。执行和验收通过当前归属重新取范围。</summary>
    internal readonly HashSet<int> Allowed = new();

    /// <summary>换图后释放城市、区域和地块引用。</summary>
    internal static void Clear()
    {
        cities = new();
        environment.Clear();
        CultivationField.ClearSites();
    }

    /// <summary>只标记已经访问过的分区。地图初始化和无人有能力时无需建索引。</summary>
    internal static void Invalidate(TileZone zone)
    {
        CultivationField.Invalidate(zone);
        if (zone != null && environment.TryGetValue(zone, out var record)) record.Recheck = 0;
    }

    /// <summary>连同相邻区域的主权变化一起检查。两种规划可以共享同一城的合法范围。</summary>
    internal static CityProjectLand For(City city)
    {
        var land = cities.GetValue(city, static _ => new CityProjectLand());
        land.current.Clear();
        bool changed = false;
        land.Include(city, city.zones, ref changed);
        land.Include(city, city.neighbour_zones, ref changed);
        if (land.zones.Count > land.current.Count)
        {
            land.zones.RemoveRange(land.current.Count, land.zones.Count - land.current.Count);
            changed = true;
        }
        if (changed)
        {
            land.Allowed.Clear();
            land.Tiles.Clear();
        }
        return land;
    }

    /// <summary>保持区域次序以便同分候选轮换，区域改属其他城时立即排除。</summary>
    private void Include(City city, IEnumerable<TileZone> source, ref bool changed)
    {
        foreach (TileZone zone in source)
        {
            if (!CityCollectiveProjectOwnerAdapter.Allows(city, zone) || !current.Add(zone)) continue;
            int index = current.Count - 1;
            if (index == zones.Count) zones.Add(zone);
            else if (zones[index] == zone) continue;
            else zones[index] = zone;
            changed = true;
        }
    }

    /// <summary>只在有候选或需要经营用地时建立范围。</summary>
    internal void PrepareTiles(City city)
    {
        if (Allowed.Count > 0) return;
        CityCollectiveProjectOwnerAdapter.AddZones(zones, city, Tiles, Allowed);
    }

    /// <summary>只读取受影响区域。直接写入热量等字段的原版行为由错峰复查补足。</summary>
    internal void CollectHazards(ICollection<WorldTile> output)
    {
        double now = World.world.getCurWorldTime();
        foreach (var zone in zones)
        {
            if (!environment.TryGetValue(zone, out var record))
                environment.Add(zone, record = new ZoneHazards());
            if (record.Recheck <= now)
            {
                record.Hazards.Clear();
                foreach (var tile in zone.tiles)
                    if (CityMagicUtilityProjectRules.EvaluateHazard(tile) > 0) record.Hazards.Add(tile);
                record.Recheck = now + 6 + zone.centerTile.tile_id % 11;
            }
            foreach (var tile in record.Hazards)
                if (CityMagicUtilityProjectRules.EvaluateHazard(tile) > 0) output.Add(tile);
        }
    }

    /// <summary>记录候选地块，最后评分仍读取实际火势与地表。</summary>
    private sealed class ZoneHazards
    {
        /// <summary>有潜在净化收益的地块。</summary>
        internal readonly List<WorldTile> Hazards = new();
        /// <summary>下次复查的模拟时刻。</summary>
        internal double Recheck;
    }
}
