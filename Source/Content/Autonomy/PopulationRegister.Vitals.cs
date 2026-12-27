using System;
using System.Linq;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    private sealed partial class Census
    {
        /// <summary>按原因拆分的名册自然死亡累计。旧档的历史总数仍在 Lost 中。</summary>
        public long Aged, Starved, Arrived;
        /// <summary>有实际传染源时开始暴露，离开传染源后按月恢复。</summary>
        public int Exposure;
        /// <summary>因城内疫病死亡的居民。</summary>
        public long PlagueDeaths;
    }

    /// <summary>接触城内实际患者才传播，停供与拥挤加大暴露，康复后逐月消退。</summary>
    private static void Epidemic(City city, Census book)
    {
        int carriers = 0;
        if (city != null)
            foreach (var member in city.units)
                if (member.isAlive() && member.hasTrait("plague")) carriers++;
        int pressure = carriers == 0 ? -15 : Math.Min(30, carriers * 4) + (Residents(city) >= Beds(city) ? 5 : 0);
        book.Exposure = Math.Max(0, Math.Min(100, book.Exposure + pressure));
        if (book.Exposure == 0) return;
        int deaths = 0;
        foreach (var row in book.Residents)
        {
            if (row.People == 0 || row.Original()?.saved_traits?.Contains("immune") == true ||
                World.world.subspecies.get(row.Subspecies)?.getActorBirthTraits()?.getTraitsAsStrings()?.Contains("immune") == true) continue;
            int risk = book.Exposure * (row.Shortfall > 0 ? 3 : 1);
            deaths += row.ApplyRisk(risk / 10000d, book.Month, 29, AttackType.Plague);
        }
        if (deaths == 0) return;
        book.Residents.RemoveAll(row => row.People == 0);
        book.PlagueDeaths += deaths;
        book.Lost += deaths;
        World.world.map_stats.deaths_plague += deaths;
        RecordDeaths(deaths);
        HistoryFacts.CityLoss(city, deaths);
    }

    /// <summary>只登记由城册确实分配了编号的出生。原版出生仍由 BabyHelper 入账。</summary>
    private static void RecordBirths(int count)
    {
        Testing.SimulationLab.Active?.Flow("vital.born.roll", count);
        World.world.map_stats.creaturesBorn += count;
        World.world.game_stats.data.creaturesBorn += count;
    }

    /// <summary>实际除名时记账，换层和迁居不经过这里。</summary>
    private static void RecordDeaths(int count)
    {
        World.world.map_stats.deaths += count;
        World.world.game_stats.data.creaturesDied += count;
    }

    /// <summary>采用原版超龄风险曲线，按月折算存活概率。选中具体永久编号后交割。</summary>
    private static int OldAgeLoss(Cohort row, int year, long month)
    {
        int over = year - row.Year - row.Lifespan;
        if (over <= 0 || row.Lifespan <= 0 || row.People == 0) return 0;
        row.Immortal ??= row.Original()?.saved_traits?.Contains("immortal") == true ||
            World.world.subspecies.get(row.Subspecies)?.getActorBirthTraits()?.getTraitsAsStrings()?.Contains("immortal") == true;
        if (row.Immortal.Value) return 0;
        double annual = Math.Min(.9, 1 / (1 + Math.Exp(-5 * (over / (double)row.Lifespan - .5))));
        return row.ApplyRisk(1 - Math.Pow(1 - annual, 1d / 12), month, 33, AttackType.Age);
    }
}
