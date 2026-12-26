using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.SpiritVeins;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Persistence;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Testing;
using Newtonsoft.Json;

namespace Cultiway.Content;

/// <summary>每份存档一组天地、地脉与组织账户。主线程按月结算，只把数值快照送给工作线程。</summary>
public sealed class FortuneWorld
{
    /// <summary>同一节点可接收、传递、庇护和主动支取。倾向使用已有八维元素编号。</summary>
    public sealed class Pool
    {
        public FortuneBalance Stock;
        public int Element = -1;
        public long Month;
        /// <summary>本月帝道修炼已支取的额度。公共庇护保留两成，月支取不超过一成。</summary>
        public double Drawn;
        [JsonIgnore] public double Available => Math.Max(0,Math.Min(Stock.Value - Stock.Capacity * .2,
            Stock.Capacity * .1 - Drawn));

        public double Withdraw(double request)
        {
            var amount = Stock.Take(Math.Min(request, Available));
            Drawn += amount;
            return amount;
        }

        [JsonIgnore] internal double Flow;
        [JsonIgnore] public double Full => Stock.Capacity > 0 ? Stock.Value / Stock.Capacity : 0;

        internal void Begin(long month, double capacity, double production, int element = -1)
        {
            if (Stock.Capacity == 0) Stock.Value = capacity * .3;
            Stock.Refill(capacity, production);
            Element = element;
            Month = month;
            Flow = Drawn = 0;
        }

        internal double Give(Pool target, double amount) => target == null || target == this
            ? 0 : Stock.Give(ref target.Stock, amount);

        internal void Check()
        {
            if (!(Stock.Capacity >= 0 && Stock.Capacity <= 1e12 && Stock.Value >= 0 && Stock.Value <= Stock.Capacity) ||
                !(Drawn >= 0 && Drawn <= Stock.Capacity) || Element < -1 || Element > 7) throw new InvalidDataException("气运储备无效");
        }
    }

    /// <summary>小世界独有的天运、地运和本地月份。暂停时不推进。</summary>
    public sealed class Local
    {
        public Pool Sky = new(), Land = new();
        public long Month;
    }

    public Pool Heaven = new();
    public Dictionary<int, Pool> Sections = new(), Country = new();
    public Dictionary<long, Pool> Cities = new(), Nations = new(), Sects = new();
    public Dictionary<long, Local> Spaces = new();
    public long Month;
    public double Turned, Returned;
    public static FortuneWorld Current { get; private set; } = new();

    internal static void Initialize(WorldSaveCoordinator saves)
    {
        OpportunityWorld.Initialize(saves);
        saves.World.Register(new SaveSection<MapBox, FortuneWorld>("fortune", "天地气运", 1,
            _ => Current, (_, x) => Current = x, x => x.Validate()) { BeforeActors = true });
        saves.WorldCleared += () => Current = new();
    }

    private void Validate()
    {
        if (!(Turned >= 0 && Returned >= 0) || double.IsInfinity(Turned + Returned))
            throw new InvalidDataException("气运收支无效");
        Heaven.Check();
        foreach (var pool in Sections.Values.Concat(Country.Values).Concat(Cities.Values)
                     .Concat(Nations.Values).Concat(Sects.Values)) pool.Check();
        foreach (var local in Spaces.Values) { local.Sky.Check(); local.Land.Check(); }
    }

    private static Pool Get<T>(Dictionary<T, Pool> group, T id)
    {
        if (!group.TryGetValue(id, out var pool)) group.Add(id, pool = new Pool());
        return pool;
    }

    private static void Prune<T>(Dictionary<T, Pool> group, long month, Pool sky)
    {
        foreach (var key in group.Where(x => x.Value.Month != month).Select(x => x.Key).ToArray())
        {
            var lost = group[key];
            lost.Give(sky, lost.Stock.Value * .35);
            group.Remove(key);
        }
    }

    /// <summary>十年一次主气变化，强弱按百年缓慢起落。</summary>
    private static void Season(Pool sky, long seed, long month, int size)
    {
        double cycle = 1 + .45 * Math.Sin(month * Math.PI / 600 + (seed & 255) * .025);
        sky.Begin(month, 400 + 60d * size, (4 + size) * cycle, (int)(FortuneSample.Mix(seed, month / 120, 70) % 8));
    }

    /// <summary>有供给的脉段用本身编号。普通地区按相邻三十二格共享一个账户。</summary>
    public Pool Land(WorldTile tile)
    {
        if (tile == null) return null;
        var section = WorldboxGame.I.SpiritVeins?.GetSectionAtTile(tile.tile_id);
        if (section != null && Sections.TryGetValue(section.Id, out var p)) return p;
        Country.TryGetValue((tile.x >> 5) | ((tile.y >> 5) << 16), out var area);
        return area;
    }

    private static int Element(SpiritVeinSection section)
    {
        int best = 0;
        for (int i = 1; i < 8; i++) if (section.Composition[i] > section.Composition[best]) best = i;
        return best;
    }

    private void Ground(SpiritVeinManager field)
    {
        foreach (var s in field.Sections)
        {
            var pool = Get(Sections, s.Id);
            pool.Begin(Month, 40 + Math.Sqrt(Math.Max(0,s.Capacity)), .3 + s.FillRatio * s.Purity, Element(s));
            Heaven.Give(pool, pool.Element == Heaven.Element ? 1.4 : .6);
        }
        // 锁定起始水位，限制累计支出和入流，本月收到的量不继续向下游传递。
        foreach (var s in field.Sections)
        {
            var p = Sections[s.Id];
            foreach (int id in s.DownstreamSectionIds)
            {
                if (!Sections.TryGetValue(id,out var q) || q.Month != Month || p.Full <= q.Full) continue;
                double flow = Math.Min((p.Full - q.Full) * s.Patency * 4,
                    Math.Min(p.Stock.Value + Math.Min(0, p.Flow), q.Stock.Capacity - q.Stock.Value - Math.Max(0, q.Flow)));
                if (flow <= 0) continue;
                p.Flow -= flow;
                q.Flow += flow;
            }
        }
        foreach (var s in field.Sections)
        {
            var pool = Sections[s.Id];
            pool.Stock.Value = Math.Min(pool.Stock.Capacity, Math.Max(0, pool.Stock.Value + pool.Flow));
            if (pool.Full > .90) pool.Give(Heaven, .5);
        }
        Prune(Sections, Month, Heaven);
    }

    private void Society()
    {
        foreach (var kingdom in World.world.kingdoms.list)
        {
            if (kingdom.cities.Count == 0) continue;
            Get(Nations, kingdom.id).Begin(Month, 120 + 60 * Math.Sqrt(kingdom.cities.Count), 0);
        }
        foreach (var city in World.world.cities.list)
        {
            if (!city.isAlive() || city.getTile() is not { } tile) continue;
            double population = Math.Max(0, (double)city.units.Count + PopulationRegister.Count(city));
            double fed = Math.Min(population, Math.Max(0,city.countFoodTotal()));
            double income = Math.Sqrt(fed) * .65 + Math.Log(1d + Math.Max(0,city.amount_gold)) * .08;
            var pool = Get(Cities,city.id);
            pool.Begin(Month, 60 + 15 * Math.Sqrt(population), income);
            Land(tile)?.Give(pool, .5);
            if (city.kingdom != null && Nations.TryGetValue(city.kingdom.id,out var country))
                pool.Give(country, income * .3);
            if (fed == 0) pool.Stock.Take(.05 * pool.Stock.Value);
            if (pool.Full > .8) pool.Give(Land(tile), .25);
        }
        foreach (var sect in WorldboxGame.I.Sects.list)
        {
            var pool = Get(Sects, sect.getID());
            var land = Land(sect.GetResidenceTile());
            double size = Math.Sqrt(Math.Max(0,sect.countUnits()));
            pool.Begin(Month, 45 + size * 12, size * .4, land?.Element ?? -1);
            land?.Give(pool, .2);
        }
        Prune(Cities, Month, Heaven);
        Prune(Nations, Month, Heaven);
        Prune(Sects, Month, Heaven);
    }

    /// <summary>按当前空间结算；快慢空间不能重复支取同一份主图月度收入。</summary>
    internal void Advance(SpiritVeinManager field)
    {
        long due = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        if (Heaven.Stock.Capacity == 0) Month = due - 1;
        // 旧档、外部调时和长时间未打开的洞天只需追到饱和，不补跑万年空账。
        if (due - Month > 240) Month = due - 240;
        if (Month < due && Spaces.Count > 0)
        {
            var spaces = ModClass.I.SubWorldManager.Worlds;
            foreach (long id in Spaces.Keys.Where(id => !spaces.Any(s => s.InstanceId == id)).ToArray())
            {
                var unused = Spaces[id];
                unused.Sky.Give(Heaven, unused.Sky.Stock.Value * .25);
                Spaces.Remove(id);
            }
        }
        while (Month < due)
        {
            Month++;
            int width = MapBox.width, height = MapBox.height;
            Season(Heaven, World.world.map_stats.life_dna, Month, field.Sections.Count + (width+31)/32*((height+31)/32));
            for (int y = 0; y < height; y += 32)
            for (int x = 0; x < width; x += 32)
            {
                int cell = (x >> 5) | ((y >> 5) << 16);
                var area = Get(Country,cell);
                area.Begin(Month, 50, .15, (int)(FortuneSample.Mix(World.world.map_stats.life_dna,cell,17)%8));
                Heaven.Give(area,area.Element == Heaven.Element ? .65 : .25);
            }
            Ground(field);
            Society();
            OpportunityWorld.Current.Month(this);
            ExperimentSession.Current?.Add("fortune.month",1);
        }
    }

    internal void AdvanceLocal(SubWorldRuntime space)
    {
        long month = (long)Qiyun.Month(space.Clock.LocalTime);
        if (!Spaces.TryGetValue(space.InstanceId, out var state))
            Spaces.Add(space.InstanceId, state = new Local { Month = month - 1 });
        if (month - state.Month > 240) state.Month = month - 240;
        while (state.Month < month)
        {
            Season(state.Sky, space.Seed, ++state.Month, 1);
            state.Land.Begin(state.Month, 90, .3, (int)((uint)space.Seed % 8));
            state.Sky.Give(state.Land, 1);
            if (state.Land.Full > .95) state.Land.Give(state.Sky,.7);
        }
    }

    internal Pool Government(Actor actor)
    {
        if (actor == null || ModClass.I.SubWorldManager.IsAway(actor)) return null;
        if (actor.kingdom?.king == actor && Nations.TryGetValue(actor.kingdom.id, out var crown)) return crown;
        if (actor.city?.leader == actor && Cities.TryGetValue(actor.city.id, out var town)) return town;
        return null;
    }
}
