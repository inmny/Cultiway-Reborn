using System;
using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Content.Libraries;

namespace Cultiway.Content;

/// <summary>沿用地块分区补足稀有地貌。只在主线程按需取样，不缓存个人倍率或余额。</summary>
internal static partial class CultivationField
{
    /// <summary>只跟随活分区存活；每个八格见方的分区最多留一份地表摘要。</summary>
    private static readonly Dictionary<TileZone, Survey> Surveys = new();

    /// <summary>主图在重建和换图时统一清理。一次查找取得同一分区的资料。</summary>
    private static Survey Region(TileZone zone)
    {
        if (!Surveys.TryGetValue(zone, out var record)) Surveys.Add(zone, record = new Survey());
        return record;
    }

    /// <summary>重建主图时原版可能复用分区对象，旧的取用压力随地图一起释放。</summary>
    internal static void ClearSites() => Surveys.Clear();

    /// <summary>地表通知只标脏，不在原版建图和火焰传播时扫描。</summary>
    internal static void Invalidate(TileZone zone)
    {
        if (zone == null || !Surveys.TryGetValue(zone, out var survey)) return;
        survey.Until = 0;
        survey.Values?.Clear();
    }

    /// <summary>保守按入门可及圈判断能否开工，远程询价按来源声明的半衰期折损。只作估计。</summary>
    internal static float Expected(CultivationResourceAsset source, float stock, float travel) =>
        travel > 0 && source?.HalfLifeDays > 0 ? stock * (float)Math.Pow(.5, travel / source.HalfLifeDays) : stock;

    internal static bool Useful(CultivationResourceAsset source, WorldTile tile)
    {
        if (source?.Local == null || tile == null) return false;
        if (source.Local(tile.tile_id) >= source.Signal) return true;
        return source.Coverage != null && source.Coverage(tile) >= source.Signal;
    }

    /// <summary>一次真实的大额入地才唤起地区调查。每个分区、来源只保留一个高点。</summary>
    internal static void Signal(CultivationResourceAsset source, int tile, float amount)
    {
        if (source?.Local == null || amount < source.Signal || World.world?.tiles_list is not { } cells ||
            (uint)tile >= (uint)cells.Length || cells[tile]?.zone is not { } zone) return;
        var record = Region(zone);
        record.Notice(source, cells[tile]);
        Core.Testing.ExperimentSession.Current?.Add("ecology.notice");
        record.Until = 0;
    }

    /// <summary>换工时只查询已经发现且仍有库存的附近线索，不触发全图搜索。</summary>
    internal static bool Nearby(WorldTile origin, CultivationResourceAsset source)
    {
        if (origin?.zone == null || source?.Local == null) return false;
        bool Known(TileZone zone) => zone != null && Surveys.TryGetValue(zone, out var record) &&
            record.Peaks.TryGetValue(source, out var tile) && Useful(source, tile);
        if (Known(origin.zone)) return true;
        foreach (var neighbor in origin.zone.neighbours_all) if (Known(neighbor)) return true;
        return false;
    }

    /// <summary>同班次勘察共用局部地貌，不缓存余额、天气、人物和各类正式交割。</summary>
    internal static float Preview(WorldTile tile, SiteAspect part, double today)
    {
        if (tile.zone == null) return Quality(tile, part);
        var sample = Region(tile.zone);
        var values = sample.Values ??= new();
        if (today >= sample.Expires || today < sample.Expires - WorldCalendar.ShiftDays)
        {
            values.Clear();
            sample.Expires = today + WorldCalendar.ShiftDays;
        }
        long key = ((long)tile.tile_id << 8) | (byte)part;
        if (values.TryGetValue(key, out var read)) return read;
        float value = Quality(tile, part);
        if (values.Count < 128) values.Add(key, value);
        return value;
    }

    /// <summary>记录实际取用量，只用于估计后续竞争，不额外收费。</summary>
    internal static void Draw(WorldTile tile, CultivationResourceAsset resource, float amount)
    {
        if (tile?.zone == null || amount <= 0) return;
        var survey = Region(tile.zone);
        double now = WorldCalendar.Today;
        survey.Usage[resource] = (survey.Load(resource, now) + amount, now);
    }

    /// <summary>邻域共享资源，近期拥挤只影响择地，不影响已到场者的兑换率。</summary>
    internal static float Pressure(WorldTile tile, CultivationResourceAsset resource, float stock) =>
        tile.zone != null && Surveys.TryGetValue(tile.zone, out var place)
            ? Math.Min(1, place.Load(resource, WorldCalendar.Today) / (100 + stock)) : 0;

    /// <summary>每种地表只推荐一个落点，另补一处局部浊气集中点。入选后仍按实际规则复查。</summary>
    private sealed class Survey
    {
        /// <summary>下一次重新采样的日历日。</summary>
        internal double Until;
        /// <summary>每个用过的分区最多保留 128 项，过期后复用存储。</summary>
        internal Dictionary<long, float> Values;
        internal double Expires;
        /// <summary>区域内的地表代表点及浊气集中点。</summary>
        internal readonly List<WorldTile> Sites = new();
        /// <summary>按资源种类分开保留实际使用量和时间。</summary>
        internal readonly Dictionary<CultivationResourceAsset, (float Taken, double At)> Usage = new();

        internal readonly Dictionary<CultivationResourceAsset, WorldTile> Peaks = new();

        /// <summary>候选只作线索，实到时库存及脚点会复验。</summary>
        internal void Notice(CultivationResourceAsset source, WorldTile tile)
        {
            float value = source.Local(tile.tile_id);
            if (value > 0 && (!Peaks.TryGetValue(source, out var old) || value > source.Local(old.tile_id)))
                Peaks[source] = tile;
        }

        /// <summary>一月内的已取量随时间淡出。</summary>
        internal float Load(CultivationResourceAsset resource, double now) =>
            Usage.TryGetValue(resource, out var value) && now >= value.At ?
                value.Taken * (float)Math.Exp((value.At - now) / 30) : 0;

        /// <summary>使用真实地表分类与余额，有限期内复用结果。</summary>
        internal void Refresh(TileZone zone, double day)
        {
            if (Until > day) return;
            Until = day + 20 + zone.centerTile.tile_id % 11;
            Sites.Clear();
            var seen = new HashSet<(TileTypeBase, bool, bool, bool)>();
            // 每类来源首次遇到时补一个相邻安全落脚点。各途径共用这一份地区摘要。
            SiteAspect found = 0;
            Peaks.Clear();
            foreach (var tile in zone.tiles)
            {
                if (tile?.Type == null) continue;
                if (seen.Add((tile.Type, tile.isOnFire(), tile.isFrozen(), tile.hasBuilding()))) Sites.Add(tile);
                for (int bit = 1; bit <= (int)SiteAspect.Cold; bit <<= 1)
                {
                    var part = (SiteAspect)bit;
                    if ((found & part) != 0 || Source(tile, part) <= .5f) continue;
                    foreach (var edge in tile.neighbours)
                    {
                        if (edge?.Type == null || !edge.Type.ground || edge.Type.block || edge.hasBuilding() ||
                            edge.Type.damage_units || edge.isOnFire()) continue;
                        if (!Sites.Contains(edge)) Sites.Add(edge);
                        found |= part;
                        break;
                    }
                }
            }
            foreach (var resource in Libraries.Manager.CultivationResourceLibrary.list)
            {
                if (resource.Local == null) continue;
                foreach (var tile in zone.tiles) if (tile?.Type != null) Notice(resource, tile);
            }
        }
    }

    /// <summary>对现有分区和相邻分区各读一次，绝不遍历全图。</summary>
    internal static void Explore(TileZone zone, Action<WorldTile> inspect, bool extend = false, Action<CultivationResourceAsset, WorldTile> peak = null)
    {
        if (zone == null) return;
        double day = WorldCalendar.Today;
        void Visit(TileZone part)
        {
            if (part?.centerTile == null) return;
            var survey = Region(part);
            survey.Refresh(part, day);
            foreach (var site in survey.Sites) inspect(site);
            if (peak != null)
                foreach (var item in survey.Peaks) peak(item.Key, item.Value);
        }
        Visit(zone);
        foreach (var neighbor in zone.neighbours_all) Visit(neighbor);
        if (!extend) return;
        // 限于第二圈，仍经原距离、敌我、风险和到场校验。仅长期失配才分配。
        var seen = new HashSet<TileZone>(zone.neighbours_all) { zone };
        foreach (var near in zone.neighbours_all)
            foreach (var other in near.neighbours_all)
                if (seen.Add(other)) Visit(other);
    }
}
