using System;
using System.Linq;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.KingdomPolicies;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    private sealed partial class Census
    {
        /// <summary>投入木石与工时的坊巷床位，记录上次支撑它们的住宅数。</summary>
        public int WardBeds, Homes;
        /// <summary>以小麦为单位的田庄原粮与成粮。和原版仓库交割时按实收扣账。</summary>
        public double Grain, Flour;
        /// <summary>田庄生产、磨粮、消费、调出与调入的累计麦粮。</summary>
        public double Reaped, Milled, Eaten, Shipped, Received;
        /// <summary>上一个结算月的口粮需求与在产田块。</summary>
        public double Need;
        public int Fields;
    }

    /// <summary>居民升级居住密度，烧毁住宅按原有比例扣掉床位，重建仍需重新投入。</summary>
    private static int Housing(Census book, int homes)
    {
        if (homes < book.Homes)
            book.WardBeds = (int)((long)book.WardBeds * homes / book.Homes);
        book.Homes = homes;
        book.Blocks = Math.Min(book.Blocks, homes);
        return checked(book.Blocks * 8 + book.WardBeds);
    }

    /// <summary>从共用的百人世界法则取得可用床位。</summary>
    private static int Beds(City city) => WorldLawLibrary.world_law_civ_limit_population_100.isEnabled()
        ? Math.Min(100, city.status.housing_total) : city.status.housing_total;

    /// <summary>从第一座扩建住宅到成片坊巷。实际消耗一份木石和本月的建筑劳力。</summary>
    private static int BuildWard(City city, Census book, int workers)
    {
        if (workers < 4 || WorldLawLibrary.world_law_civ_limit_population_100.isEnabled() ||
            Residents(city) + Math.Max(4, book.Count / 12) < city.status.housing_total ||
            city.getResourcesAmount("wood") < 14 || city.getResourcesAmount("stone") < 12) return 0;
        int homes = city.buildings.Count(b => b.asset.housing_slots > 0 && b.isUsable() && !b.isUnderConstruction());
        Housing(book, homes);
        if (homes == 0) return 0;
        int work = 4;
        if (book.Blocks < homes) book.Blocks++;
        else
        {
            if (book.Fields == 0 || book.Flour < book.Need || city.storages.Count == 0) return 0;
            long limit = Math.Min(200000000L, Math.Min(200000L * homes, 500000L * city.zones.Count));
            work = Math.Min(workers, 4 + book.WardBeds / 128);
            int extra = (int)Math.Min(limit - book.WardBeds, 8L * work);
            if (extra <= 0) return 0;
            book.WardBeds += extra;
        }
        city.takeResource("wood", 4);
        city.takeResource("stone", 2);
        city.setStatusDirty();
        return work;
    }

    /// <summary>田庄代表实物农田周围由名册劳力耕作的田地。原版麦株单独收割，田庄不复制其物品。</summary>
    private static void FarmEstate(City city, Census book, int labour)
    {
        int fields = 0, mills = 0, stores = 0;
        foreach (var zone in city.zones)
        foreach (var tile in zone.tiles)
            if (tile.zone == zone && tile.Type.farm_field && !tile.isOnFire() && !tile.Type.block) fields++;
        foreach (var stock in city.storages)
        {
            if (!stock.isUsable() || stock.isUnderConstruction()) continue;
            stores++;
            if (stock.asset.type == "type_windmill") mills++;
        }
        book.Fields = fields;
        if (stores == 0) return;
        bool harvest = !KingdomPolicyService.Has(city, KingdomPolicyCard.SeasonalFarming) ||
            FarmSeasonRules.HarvestMonth((int)(book.Month % 12) + 1);
        int work = TendFields(book, labour, fields, stores, mills, harvest,
            KingdomPolicyService.Has(city, KingdomPolicyCard.GrainMilling));
        book.Jobs += work;
        // 一次只向实际粮仓交付有空位的成粮，剩下的留作本地供养。
        if (book.Flour <= book.Need + 1 || city.getTotalFood() >= OnRoll(city)) return;
        int spare = (int)Math.Min(64, book.Flour - book.Need);
        int stored = Railways.RailwayFreightService.Deposit(city, "wheat", spare);
        book.Flour -= stored;
        book.Shipped += stored;
    }

    /// <summary>只读田地、工位和可用人数。田庄规模随已交付的坊巷扩大，仓储不足时暂停增产。</summary>
    private static int TendFields(Census book, int labour, int fields, int stores, int mills, bool harvest, bool milling)
    {
        if (labour <= 0 || stores <= 0) return 0;
        int scale = 1 + book.Blocks + book.WardBeds / 16;
        long capacity = 128L * scale * stores;
        int hands = Math.Min(labour / 2, (int)Math.Min(int.MaxValue, (long)fields * scale));
        double collected = harvest ? Math.Min(Math.Max(0, capacity - book.Grain - book.Flour), hands * 4d) : 0;
        book.Grain += collected;
        book.Reaped += collected;
        int jobs = (int)Math.Ceiling(collected / 4);
        int millers = milling ? (int)Math.Min(labour - jobs, 4L * mills * scale) : 0;
        double output = milling ? Math.Min(book.Grain, millers * 12d) : book.Grain;
        book.Grain -= output;
        book.Flour += output;
        book.Milled += output;
        return jobs + (milling ? (int)Math.Ceiling(output / 12) : 0);
    }

    /// <summary>拥挤的城镇出木石、口粮和闲置工时，在陆路可达的同国小城先建移民住处。</summary>
    private static bool Sponsor(City city, Census source, City other, Census target)
    {
        if (WorldLawLibrary.world_law_civ_limit_population_100.isEnabled() ||
            !WorldLawLibrary.world_law_kingdom_expansion.isEnabled() || source.Adults - source.Jobs < 8 ||
            source.Flour < source.Need * 3 + 32 || city.getResourcesAmount("wood") < 14 ||
            city.getResourcesAmount("stone") < 12 || other.storages.Count == 0 || other.zones.Count == 0) return false;
        int homes = other.buildings.Count(b => b.asset.housing_slots > 0 && b.isUsable() && !b.isUnderConstruction());
        if (homes == 0) return false;
        int work = Math.Min(1024, Math.Min(source.Adults - source.Jobs, 8 + target.WardBeds / 64));
        long limit = Math.Min(200000000L, Math.Min(200000L * homes, 500000L * other.zones.Count));
        int beds = (int)Math.Min(work * 4, limit - target.WardBeds);
        if (beds <= 0 || Beds(other) + beds <= Residents(other)) return false;
        double grant = Math.Min(source.Flour - source.Need * 3, beds);
        city.takeResource("wood", 4);
        city.takeResource("stone", 2);
        source.Jobs += work;
        source.Flour -= grant;
        source.Shipped += grant;
        target.Received += grant;
        target.Flour += grant;
        Housing(target, homes);
        target.WardBeds += beds;
        other.status.housing_total += beds;
        other.status.housing_free = Math.Max(0, other.status.housing_total - Residents(other));
        other.status.housing_occupied = other.status.housing_total - other.status.housing_free;
        target.Dirty = true;
        source.Dirty = true;
        other.setStatusDirty();
        return true;
    }

    /// <summary>储备多于三个月的同国邻城按缺口支援一月，供需双方同时入账。</summary>
    private static void SupplyNeighbours(City city, Census book)
    {
        if (city.kingdom == null || book.Need <= book.Flour || city.isInDanger()) return;
        foreach (var other in city.neighbours_cities_kingdom)
        {
            if (other == city || !other.isAlive() || other.kingdom != city.kingdom || other.isInDanger() ||
                other.getTile() is not { } tile || city.getTile()?.isSameIsland(tile) != true) continue;
            var source = Local(other);
            if (Math.Abs(source.Month - book.Month) > 1 || source.Need <= 0) continue;
            double amount = Math.Min(book.Need - book.Flour, source.Flour - source.Need * 3);
            if (amount <= 0) continue;
            source.Flour -= amount;
            source.Shipped += amount;
            source.Dirty = true;
            book.Flour += amount;
            book.Received += amount;
            if (book.Flour >= book.Need) break;
        }
    }
}
