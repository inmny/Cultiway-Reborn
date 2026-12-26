using System;
using Cultiway.Const;
using Cultiway.Core;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>累计实际修炼需求。吸收回执只参与判断，地表支出仍只记一笔。</summary>
    internal void PracticeAt(WorldTile tile, double wanted, double acquired)
    {
        Evolution.Demand += wanted;
        Evolution.Shortage += Math.Max(0, wanted - acquired);
        if (acquired <= 0) return;
        var region = Basin(tile);
        region.Cultivation = Math.Min(20, region.Cultivation + Math.Min(acquired, 1) * .06);
        region.Last = FortuneWorld.Current.Month;
    }

    /// <summary>只为实际发生消耗或修炼的区域建立月账。</summary>
    private Tide Basin(WorldTile tile)
    {
        int key = Cell(tile);
        if (!Regions.TryGetValue(key, out var area))
            Regions.Add(key, area = new Tide { Tile = tile.tile_id, Last = FortuneWorld.Current.Month });
        return area;
    }

    /// <summary>只在地脉恢复前前进一个月，接续旧档余时。潮汐只改变源头再生。</summary>
    internal float BeginSupply()
    {
        var e = Evolution;
        e.Capacity = e.Recovery = e.Withdrawn = e.Output = 0;
        foreach (var t in Regions.Values) t.Taken = t.Capacity = 0;
        var entity = ModClass.I.WorldRecord.E;
        if (entity.IsNull) return 1;
        if (!entity.HasComponent<WakanTideStatus>())
            entity.AddComponent(new WakanTideStatus { rise = true, switch_timer = 6000 * TimeScales.SecPerMonth });
        ref var tide = ref entity.GetComponent<WakanTideStatus>();
        if (e.TideMonths <= 0) e.TideMonths = Math.Max(1, (long)Math.Round(tide.switch_timer / TimeScales.SecPerMonth));
        if (--e.TideMonths <= 0)
        {
            tide.rise = !tide.rise;
            e.TideMonths = 6000;
        }
        tide.switch_timer = e.TideMonths * TimeScales.SecPerMonth;
        double amplitude = Math.Sin(Math.PI * e.TideMonths / 6000);
        e.Yield = (.08 + .92 * e.Root) * (1 + (tide.rise ? .32 : -.82) * amplitude);
        return (float)e.Yield;
    }

    /// <summary>相同的地域损耗影响源头和附近洞天的补给。外界气运不能代替净灵。</summary>
    internal float LocalRecovery(int tile) => Regions.TryGetValue(Cell(World.world.tiles_list[tile]), out var region)
        ? (float)(1 - .88 * region.Exhaustion) : 1;

    /// <summary>自然恢复按实际进入脉段的份额记录，容量只算一次。</summary>
    internal void AccountRecovery(int tile, float monthly, float gain)
    {
        Evolution.Capacity += monthly;
        Evolution.Recovery += gain;
        if (Regions.TryGetValue(Cell(World.world.tiles_list[tile]), out var region)) region.Capacity += monthly;
    }

    /// <summary>相对于本地月产能，持续过采会积累损耗。低负荷下始终能休养。</summary>
    internal static double Wear(double previous, double load, double relief)
    {
        double stress = Math.Min(3, Math.Max(0, load - .78));
        return Math.Min(1, Math.Max(0, previous + stress / 84 - relief * Math.Max(.08, 1 - load) / 160));
    }

    /// <summary>在消费账清空前分地区归集。供应只用于测算负荷，不与下游提取相加。</summary>
    internal void CloseSupply()
    {
        var e = Evolution;
        foreach (var pair in WorldWakanService.Withdrawals)
        {
            if (pair.Value <= 0) continue;
            e.Withdrawn += pair.Value;
            var area = Basin(World.world.tiles_list[pair.Key]);
            area.Taken += pair.Value;
            area.Last = FortuneWorld.Current.Month;
        }
        double cap = Math.Max(1, e.Capacity);
        double baseline = cap / Math.Max(1, FortuneWorld.Current.Country.Count);
        foreach (var area in Regions.Values)
        {
            double load = area.Taken / Math.Max(1, baseline * .25 + area.Capacity) + area.Scar / 36;
            area.Exhaustion = Wear(area.Exhaustion, load, 1 + area.Bloom * .02);
        }
        // 根据当月源头能再生的数量估算压力。潮汐低谷仍保留部分深层缓冲。
        double draw = Math.Max(e.Withdrawn, e.Output) / (cap * Math.Max(.42, e.Yield));
        double unmet = e.Demand > 0 ? e.Shortage / e.Demand : 0;
        e.Work += (Math.Min(1, Math.Log(1 + e.Demand - Math.Min(e.Demand, e.Shortage)) / 4) - e.Work) / 24;
        e.Depletion += (Math.Max(unmet, Math.Min(1, draw - 1)) - e.Depletion) / 18;
        e.Root = 1 - Wear(1 - e.Root, draw + .55 * e.Pollution + .25 * e.Pressure, .35 + .65 * (1 - e.Pollution));
        e.Demand = e.Shortage = 0;
    }
}
