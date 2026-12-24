using System;
using System.Collections.Generic;
using Cultiway.Core;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>同一份描述同时指定远景形态、地面作用和稀有产出。</summary>
    [Flags] internal enum Figure { Disk = 1, Moon = 2, Veil = 4, Ring = 8, Streak = 16, Rain = 32, Fork = 64, Cut = 128, Conjunction = 256 }
    [Flags] internal enum Gift { Clean = 1, Dirty = 2, Wet = 4, Hot = 8, Charge = 16, Impact = 32, Growth = 64, Opening = 128, Wild = 256, Insight = 512 }
    /// <summary>大范围光照、带状移动和地表散落可以独立组合。</summary>
    [Flags] internal enum Reach { Basin = 0, Band = 1, Heaven = 2, Sweep = 4 }
    internal enum Prize { None, Dew, Fruit, Flame, Spring, Blank, Fragment, Stone }

    /// <summary>由通用字段组合。名称只供本地化和保存，执行和画笔不按名称分派。</summary>
    internal sealed class Pattern(string key, Figure image, Gift effects, int element, Epoch favor,
        Prize prize, float sun = 0, float moon = 0, int radius = 16, int months = 3, Reach shape = Reach.Basin)
    {
        public readonly string Key = key;
        public readonly Reach Shape = shape;
        public readonly Figure Image = image;
        public readonly Gift Effects = effects;
        public readonly int Element = element, Radius = radius, Months = months;
        public readonly float Sun = sun, Moon = moon;
        public readonly Epoch Favor = favor;
        public readonly Prize Prize = prize;
        internal bool Has(Gift effect) => (Effects & effect) != 0;
        internal bool Draw(Figure layer) => (Image & layer) != 0;
        internal double Weight(Trends e, int element, string era)
        {
            double w = 1 + (Element == element ? 2 : 0) + ((e.Age & Favor) != 0 ? 3 : 0);
            if (era == "age_sun" && Sun > 0 || era == "age_moon" && Moon > 0) w += 2;
            if (Has(Gift.Dirty)) w *= .2 + e.Pollution * 3;
            if (Has(Gift.Opening)) w *= .18 + e.Pressure * 3;
            if (Has(Gift.Growth)) w *= .6 + e.Abundance;
            return w;
        }
    }

    internal static readonly Pattern[] Patterns ={
        new("Dawn",Figure.Veil|Figure.Ring,Gift.Insight|Gift.Clean,6,Epoch.Schools,Prize.Dew,.4f,0,23,shape:Reach.Band|Reach.Sweep),
        new("Twin",Figure.Disk|Figure.Moon|Figure.Ring,Gift.Clean|Gift.Growth,5,Epoch.Golden,Prize.Fruit,.6f,.6f,shape:Reach.Heaven),
        new("Eclipse",Figure.Disk|Figure.Moon|Figure.Cut,Gift.Dirty|Gift.Wild,7,Epoch.Decline,Prize.None,-.85f,.3f,20,2,shape:Reach.Heaven|Reach.Sweep),
        new("Crimson",Figure.Moon|Figure.Veil,Gift.Dirty|Gift.Wild,7,Epoch.Corruption,Prize.Fruit,-.5f,.8f,shape:Reach.Heaven),
        new("Alignment",Figure.Conjunction|Figure.Ring,Gift.Insight|Gift.Charge,0,Epoch.Golden,Prize.Blank,.2f,.2f,24,4,shape:Reach.Heaven),
        new("Starfall",Figure.Streak|Figure.Rain,Gift.Impact|Gift.Hot,0,Epoch.Fracture,Prize.Stone,0,0,13,2,shape:Reach.Band),
        new("Nectar",Figure.Moon|Figure.Rain,Gift.Clean|Gift.Growth|Gift.Wild,5,Epoch.Beasts,Prize.Dew,0,.8f,18,shape:Reach.Band),
        new("Drizzle",Figure.Rain|Figure.Veil,Gift.Clean|Gift.Wet|Gift.Growth,2,Epoch.Renewal,Prize.Spring,0,0,21,shape:Reach.Band|Reach.Sweep),
        new("Thunder",Figure.Veil|Figure.Fork,Gift.Charge,4,Epoch.Civil,Prize.Blank,0,0,14,2,shape:Reach.Band|Reach.Sweep),
        new("Solstice",Figure.Disk|Figure.Ring,Gift.Hot,3,Epoch.Famine,Prize.Flame,.8f,-.4f,shape:Reach.Heaven),
        new("Aurora",Figure.Veil|Figure.Conjunction,Gift.Clean|Gift.Insight,1,Epoch.Renewal,Prize.Spring,0,.4f,25,5,shape:Reach.Band|Reach.Heaven),
        new("SkyRift",Figure.Fork|Figure.Cut,Gift.Opening,7,Epoch.Fracture,Prize.Fragment,0,0,16,4,shape:Reach.Band)
    };

    /// <summary>一场天象只保存一份轨迹和已结算的游标。每次落点可从种子重建。</summary>
    internal sealed class Sky
    {
        public long Id;
        public double Start;
        public string Key;
        public int Tile, Hits, Seed;
        public float Angle, Extent;
        public int Pulses;
        [JsonIgnore] internal bool Global => (Rule.Shape & Reach.Heaven) != 0;
        [JsonIgnore] internal bool Band => (Rule.Shape & Reach.Band) != 0;
        [JsonIgnore] internal float Radius => Extent > 0 ? Extent : Rule.Radius;
        [JsonIgnore] internal float Depth => Band ? .43f : 1;
        [JsonIgnore] internal Vector2 Cross => new(-Direction.y, Direction.x);
        [JsonIgnore] internal int Steps => Rule.Months * 3;
        private float Travel => (Rule.Shape & Reach.Sweep) == 0 ? .58f : Global ? 2.3f : 1.38f;

        /// <summary>轨迹和散点在同一局部坐标系中取样，长轴横切行进方向。</summary>
        internal Vector2 At(float u, float x, float y)
        {
            var forward = Direction;
            return Center(u) + Radius * (new Vector2(-forward.y, forward.x) * x + forward * (y * Depth));
        }

        internal float Strength(float u, Vector2 p)
        {
            return StrengthAt(p - Center(u), Cross, Direction);
        }

        /// <summary>批量取样时共用已算好的中心和方向。</summary>
        internal float StrengthAt(Vector2 d, Vector2 cross, Vector2 direction)
        {
            float x = Vector2.Dot(d, cross), y = Vector2.Dot(d, direction) / Depth;
            return Mathf.Clamp01((1 - Mathf.Sqrt(x * x + y * y) / Radius) * 1.55f);
        }
        [JsonIgnore] private Pattern definition;
        [JsonIgnore] internal Pattern Rule => definition ??= Array.Find(Patterns, p => p.Key == Key);
        [JsonIgnore] internal WorldTile Origin => World.world.tiles_list[Tile];
        [JsonIgnore] internal float Phase => Mathf.Clamp01((float)((SkyTime - Start) / Rule.Months));
        [JsonIgnore] internal Vector2 Direction => new(Mathf.Cos(Angle), Mathf.Sin(Angle));
        internal Vector2 Center(float u)
        {
            var pos = new Vector2(Origin.x + .5f, Origin.y + .5f) + Direction * ((u - .5f) * Radius * Travel);
            return new Vector2(Mathf.Clamp(pos.x, .5f, MapBox.width - .5f), Mathf.Clamp(pos.y, .5f, MapBox.height - .5f));
        }
        internal Vector2 Point(int index)
        {
            float z = (float)(FortuneSample.Mix(Seed, index, 32) * 1.46291808e-9);
            float u = (index + .5f) / Count;
            float r = Mathf.Sqrt((FortuneSample.Mix(Seed, index, 33) % 1000) * .001f) * .87f;
            for (int k = 0; k < 8; k++, z += 2.4f)
            {
                var p = At(u, Mathf.Cos(z) * r, Mathf.Sin(z) * r);
                if (p.x >= 0 && p.y >= 0 && p.x < MapBox.width && p.y < MapBox.height) return p;
                r *= .82f;
            }
            return Center(u);
        }
        /// <summary>与正式推进共用落地分位，月长改变时重新求距离触地的模拟秒数。</summary>
        internal double HitPhase(int index) => (index+.5)/Count;
        internal double SecondsUntil(int index, double month) =>
            (Start+HitPhase(index)*Rule.Months-month)*30*WorldCalendar.DaySeconds;

        /// <summary>前兆和正式作用认同一个落点，统一取格心。</summary>
        internal Vector2 Landing(int index)
        {
            var p = Point(index);
            return new Vector2(Mathf.Floor(p.x)+.5f, Mathf.Floor(p.y)+.5f);
        }

        [JsonIgnore] internal int Count => Rule.Months * (Rule.Has(Gift.Charge | Gift.Impact | Gift.Opening) ? 6 : 8);
        /// <summary>地脉与日月修炼共用天幕底色和扫过的局部峰值。</summary>
        internal float Influence(float u, Vector2 p)
        {
            float local = Strength(u, p);
            return Global ? .24f + .76f * local : local;
        }
        internal float Cover(WorldTile tile)
        {
            return Influence(Phase, new Vector2(tile.x + .5f, tile.y + .5f));
        }
    }
    public List<Sky> Skies = new();
    internal static double SkyTime => WorldCalendar.CalendarTime(World.world.getCurWorldTime()) / WorldCalendar.DaySeconds / 30d;

    /// <summary>同种子与同一份收支决定候选，不从画层消耗随机数。</summary>
    internal static int Select(Trends e, long seed, long month, int element, string era)
    {
        double sum = 0; foreach (var option in Patterns) sum += option.Weight(e, element, era);
        double roll = new FortuneSample(seed, 0, 0, month, 244, 0).Unit() * sum;
        for (int i = 0; i < Patterns.Length; i++) if ((roll -= Patterns[i].Weight(e, element, era)) <= 0) return i;
        return Patterns.Length - 1;
    }

    private void GatherSky(FortuneWorld world)
    {
        var e = Evolution;
        e.Charge = Math.Min(2, e.Charge + (.012 + .024 * world.Heaven.Full + .01 * e.Activity));
        if (e.Charge < 1 || Skies.Count >= 3 || world.Month - e.LastSky < 18) return;
        long seed = World.world.map_stats.life_dna;
        var rule = Patterns[Select(e, seed, world.Month, world.Heaven.Element, World.world.era_manager?.getCurrentAge()?.id)];
        WorldTile at = null;
        double best = -1;
        for (int i = 0; i < 30; i++)
        {
            var tile = World.world.tiles_list[(int)(FortuneSample.Mix(seed, world.Month, 52 + i) % (uint)(MapBox.width * MapBox.height))];
            if (!tile.Type.ground || tile.Type.block || tile.Type.damage_units) continue;
            var supply = world.Land(tile);
            if (supply == null || supply.Stock.Value < 1) continue;
            var sample = new FortuneSample(seed, 0, tile.tile_id, world.Month, 193, supply.Full * 2 - 1);
            double score = sample.Range(0, 1, 1, 1, out _) + supply.Full * .5 + (supply.Element == rule.Element ? .3 : 0);
            if (Regions.TryGetValue(Cell(tile), out var tide)) score += Math.Min(.6, tide.Peak * .02);
            if (score > best) { at = tile; best = score; }
        }
        if (at != null && Launch(rule, at, world)) e.Charge -= 1;
    }

    internal bool Launch(Pattern rule, WorldTile origin, FortuneWorld world)
    {
        if (origin == null || rule == null) return false;
        var land = world.Land(origin);
        double cost = rule.Months * 2;
        if (Skies.Count >= 3 || land == null || land.Stock.Value < 1 || world.Heaven.Available < cost) return false;
        Evolution.Paid += world.Heaven.Withdraw(cost) + land.Stock.Take(1);
        long id = ++Evolution.Sequence;
        int seed = (int)FortuneSample.Mix(World.world.map_stats.life_dna, id, origin.tile_id);
        float span = Math.Min(MapBox.width, MapBox.height);
        double scale = (rule.Shape & Reach.Heaven) != 0 ? .44 : (rule.Shape & Reach.Band) != 0 ? .29 : .17;
        float radius = Math.Max(rule.Radius, (float)(span * scale * (.78 + .22 * land.Full + .15 * Evolution.Root) * rule.Radius / 19));
        Skies.Add(new Sky { Id = id, Extent = radius, Key = rule.Key, Tile = origin.tile_id, Start = Math.Max(world.Month, SkyTime), Seed = seed, Angle = (seed & 255) * .02454369f });
        Evolution.Emerged++;
        Evolution.LastSky = world.Month;
        Announce(rule.Key, origin);
        return true;
    }

    internal void AdvanceSky(double now)
    {
        for (int i = Skies.Count - 1; i >= 0; i--)
        {
            var sky = Skies[i];
            double part = (now - sky.Start) / sky.Rule.Months;
            while (true)
            {
                double hit = sky.HitPhase(sky.Hits);
                double wave = (sky.Pulses + .5) / sky.Steps;
                if (Math.Min(hit, wave) > Math.Min(1, part)) break;
                if (wave < hit)
                {
                    sky.Pulses++;
                    Weather(sky, (float)wave);
                    continue;
                }
                var p = sky.Landing(sky.Hits++);
                var tile = World.world.GetTile(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
                if (tile != null) Fall(sky, tile);
            }
            if (part < 1) continue;
            Ripen(sky);
            Skies.RemoveAt(i);
        }
    }
}
