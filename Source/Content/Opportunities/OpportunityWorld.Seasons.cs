using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Chronicles;
using Newtonsoft.Json;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>长期变化可以重叠。原版纪元仍由游戏维护。</summary>
    [Flags]
    internal enum Epoch { None = 0, Renewal = 1, Golden = 2, Schools = 4, Beasts = 8, Corruption = 16, Decline = 32, Famine = 64, Fracture = 128, Civil = 256 }

    /// <summary>随本世界保存的数值与游标。以月计时，不保存显示对象。</summary>
    internal sealed class Trends
    {
        public double Abundance, Decade, Pollution, Pressure, Activity, Society, Wildlife, Practice;
        public Epoch Age;
        public long Since, LastSky, LastMonth = long.MinValue;
        public double Charge;
        /// <summary>只记累计量，按边计数，穿越按实际人物交接计数。</summary>
        public long Rifts, Candidates, OpenedLinks, RenewedLinks, ClosedLinks, Crossings, Unfolded;
        /// <summary>按真实迁入、出发、入界及成功采获分别计量。</summary>
        public int Migrated, Informed, Departures, Expeditions, Imports;
        public int Emerged, Delivered, Retired, Rescued, Awakened, Gathered, Changes, Peak;
        public long Sequence;
        public double Paid, Purified;
        /// <summary>本源只影响再生能力。月度收支不含脉段间转账。</summary>
        public double Root = 1, Yield = 1, Recovery, Capacity, Withdrawn, Output, Demand, Shortage, Work, Depletion;
        public long TideMonths;
        public int FloodYears, LeanYears, RecoveryYears, DecliningYears, Escapes, Visits, Dispatched, Arrived, Bargains, Pursuits, Blows, Dropped, Captured;
    }
    public Trends Evolution = new();

    /// <summary>天时只在所属世界采样一次。其他线程可以独立复算纯数值分类。</summary>
    internal static Epoch Classify(Epoch old, double supply, double trend, double pollution, double social,
        double wild, double study, double stress, double activity)
    {
        Epoch next = 0;
        void Include(Epoch flag, double value, double high, double low)
        {
            if (value >= ((old & flag) == 0 ? high : low)) next |= flag;
        }
        Include(Epoch.Renewal, trend, .055, .015);
        Include(Epoch.Golden, Math.Min(supply, .46 + activity * .4 - pollution * .4), .62, .51);
        Include(Epoch.Schools, study, 3, 1.5);
        Include(Epoch.Beasts, wild, 1, .5);
        Include(Epoch.Corruption, pollution, .42, .23);
        Include(Epoch.Decline, -trend, .055, .015);
        Include(Epoch.Famine, 1 - supply, .84, .72);
        Include(Epoch.Fracture, stress, .4, .2);
        Include(Epoch.Civil, social, .65, .48);
        return next;
    }

    /// <summary>按脉段和区域采样，不展开名册。储量短期跟随供需，十年平均用来识别逆转。</summary>
    private void Seasons(FortuneWorld world)
    {
        var e = Evolution;
        if (e.LastMonth >= world.Month) return;
        bool first = e.LastMonth == long.MinValue;
        e.LastMonth = world.Month;
        double land = 0, dirty = 0, beast = 0, stir = 0, wealth = 0;
        foreach (var area in world.Country.Values) land += area.Full;
        foreach (var segment in world.Sections.Values) land += segment.Full;
        int count = Math.Max(1, world.Country.Count + world.Sections.Count);
        foreach (var tide in Regions.Values)
        {
            beast += tide.Wild;
            dirty += tide.Loss + tide.Scar * .25;
            stir += tide.Cultivation;
        }
        foreach (var city in world.Cities.Values) wealth += city.Full;
        // 地运是可支用的储备。另取真实脉段充盈和纯度，防止未消耗的账面余额掩盖地表枯竭。
        var field = WorldboxGame.I.SpiritVeins;
        double flux = 0, waste = 0;
        foreach (var vein in field.Sections)
        {
            flux += vein.FillRatio * vein.Purity;
            waste += vein.FillRatio * (1 - vein.Purity);
        }
        double density = field.Sections.Count == 0 ? land / count : flux / field.Sections.Count;
        double raw = density * (.54 + .46 * e.Root) * (1 - .68 * e.Depletion);
        dirty += 12 * Math.Sqrt(count) * waste / Math.Max(1, field.Sections.Count);
        double normal = Math.Sqrt(count);
        e.Abundance = first ? raw : e.Abundance + (raw - e.Abundance) / 18;
        e.Decade = first ? raw : e.Decade + (raw - e.Decade) / 120;
        e.Pollution += (Math.Min(1, dirty / (normal * 12)) - e.Pollution) / 18;
        e.Wildlife += (beast / (normal * 6) - e.Wildlife) / 18;
        e.Society += (wealth / Math.Max(1, world.Cities.Count) - e.Society) / 24;
        e.Activity += (Math.Min(1, stir / normal + e.Work * .5) - e.Activity) / 12;
        e.Practice += (Beacons.Length - e.Practice) / 24;
        if (world.Month % 12 != 0) return;
        var next = Classify(e.Age, e.Abundance, e.Abundance - e.Decade, e.Pollution, e.Society, e.Wildlife,
            e.Practice, e.Pressure, e.Activity);
        if ((next & Epoch.Golden) != 0) e.FloodYears++;
        if ((next & Epoch.Famine) != 0) e.LeanYears++;
        if ((next & Epoch.Renewal) != 0) e.RecoveryYears++;
        if ((next & Epoch.Decline) != 0) e.DecliningYears++;
        if (next == e.Age) return;
        int began = (int)(next & ~e.Age);
        e.Age = next; e.Since = world.Month; e.Changes++;
        for (int bit = 1; bit <= 256; bit *= 2)
            if ((began & bit) != 0) Announce(((Epoch)bit).ToString(), World.world.GetTile(MapBox.width / 2, MapBox.height / 2));
    }

    /// <summary>同一事实产生地图消息和可追查的史册记录。</summary>
    private long Announce(string name, WorldTile at, long cause = 0)
    {
        if (at == null || !WorldChronicle.Active) return 0;
        var time = World.world.getCurWorldTime();
        var where = new HistoryStamp(time, WorldCalendar.Year(time), x: at.x, y: at.y);
        long id = WorldChronicle.Book.Append(new Fact(where, "Phenomenon", new[] { new Witness("area:" + Cell(at), "", "place") }, name, cause: cause <= WorldChronicle.Book.Total ? cause : 0, major: true)).Id;
        Notify(WorldLogs.LogPhenomenon, name, at, "", "", name.StartsWith("Sky/", StringComparison.Ordinal));
        return id;
    }

    internal bool During(Epoch flag) => (Evolution.Age & flag) != 0;

    /// <summary>日月修炼从现有环境规则取加成，身处界外者不误用主图坐标。</summary>
    internal float Radiance(Actor actor, WorldTile tile, bool sun)
    {
        if (actor == null || tile == null || Skies.Count == 0 || ModClass.I.SubWorldManager.IsAway(actor)) return 1;
        float light = 1;
        foreach (var sky in Skies)
        {
            float power = sky.Cover(tile);
            light += power * (sun ? sky.Rule.Sun : sky.Rule.Moon);
        }
        return Math.Max(.1f, Math.Min(2, light));
    }
}
