using System;
using System.Linq;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.VillageDuties;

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
        /// <summary>各季实播面积和播种月。无季节政策的轮作也记录生长期。</summary>
        public int SpringArea, WinterArea;
        public long SpringSown, WinterSown;
        /// <summary>投入过实际木石的水利层数，脱离住房独立结算。</summary>
        public int Irrigation;
        /// <summary>有仓储建筑支撑的粮仓扩建级数。每级另付建材和工月。</summary>
        public int Silos;
        /// <summary>由当地供养的在场居民用粮，区别于仓间转运。</summary>
        public double Relief;
    }

    /// <summary>已经磨好且可供城内居民食用的粮食。</summary>
    internal static double AvailableFlour(City city) => Local(city).Flour;

    /// <summary>先取本地食物，按实际取得的营养结算。田庄只取已磨成的麦粮。</summary>
    internal static void Relieve(Actor actor)
    {
        var city = actor.city;
        var meal = city.getRandomSuitableFood(actor.subspecies);
        if (meal != null && meal.restore_nutrition > 0)
        {
            if (SettlementStock.Withdraw(city, meal.id, 1) == 1)
            {
                actor.addNutritionFromEating(meal.restore_nutrition);
                return;
            }
        }
        var book = Local(city);
        if (book.Flour < 1) return;
        book.Flour--;
        book.Relief++;
        book.Dirty = true;
        actor.addNutritionFromEating(ResourceLibrary.wheat.restore_nutrition);
    }

    /// <summary>空床、粮食缺口和就业共同决定扩建与迁居。保留一季准备时间。</summary>
    private static int HousingPressure(City city, Census book)
    {
        int residents = OnRoll(city) + book.Count;
        int future = Math.Max(4, book.Adults / 16);
        return residents + future - Beds(city);
    }

    /// <summary>一个农户在一个完整工作月内可完成八块地的播种或收割。</summary>
    private const int plotsPerMonth = 8;

    /// <summary>按真实耕地、已投入的灌溉和仓储发包。收割时再次检查当月土地和工人。</summary>
    private static int EstateCycle(City city, Census book, int labour, int fields, int stores, int mills)
    {
        int month = (int)(book.Month % 12) + 1;
        bool seasonal = KingdomPolicyService.Has(city, KingdomPolicyCard.SeasonalFarming);
        int season = seasonal ? FarmSeasonRules.SowingSeason(month) : FarmSeasonRules.Spring;
        int jobs = 0;
        double target = Math.Max(16, book.Need * 15 + OnRoll(city));
        if (!city.isInDanger() && fields > 0 && labour >= 8 && book.Irrigation < 20 && book.Need * 6 > (long)fields * FarmScale(book) * 4 &&
            SettlementStock.Available(city, "wood") >= 14 && SettlementStock.Available(city, "stone") >= 12 &&
            SettlementStock.Build(city, 4, 2))
        {
            book.Irrigation++;
            jobs = 4;
        }
        if (!city.isInDanger() && labour - jobs >= 4 && book.Silos < 20 && Capacity(book, stores) < target &&
            SettlementStock.Available(city, "wood") >= 8 && SettlementStock.Available(city, "stone") >= 4 &&
            SettlementStock.Build(city, 4, 2))
        {
            book.Silos++;
            jobs += 4;
        }
        int land = (int)Math.Min(int.MaxValue, (long)fields * FarmScale(book));
        int mature = 0;
        void Crop(int kind, ref int area, ref long sown)
        {
            area = Math.Min(area, land);
            long age = book.Month - sown;
            if (area > 0 && age >= 12) area = 0;
            if (area > 0 && (seasonal ? FarmSeasonRules.CanHarvest(kind, age, month) : age >= 2))
            {
                mature += area;
                area = 0;
            }
            if (season != kind || area != 0 || mature > 0) return;
            int desired = (int)Math.Ceiling(Math.Max(0, target - book.Flour - book.Grain) / 4);
            area = Math.Min(desired, Math.Min(land, (labour - jobs) * plotsPerMonth));
            if (area == 0) return;
            jobs += (area + plotsPerMonth - 1) / plotsPerMonth;
            sown = book.Month;
        }
        Crop(FarmSeasonRules.Winter, ref book.WinterArea, ref book.WinterSown);
        Crop(FarmSeasonRules.Spring, ref book.SpringArea, ref book.SpringSown);
        int toHarvest = Math.Min(mature, (int)Math.Ceiling(Math.Max(0, target - book.Flour - book.Grain) / 4));
        // 同一人整个收获月可以工作多天。按实收面积扣工月，未分配的工月才可制粉。
        int plots = Math.Min(toHarvest, (labour - jobs) * plotsPerMonth);
        bool milling = KingdomPolicyService.Has(city, KingdomPolicyCard.GrainMilling);
        return jobs + TendFields(book, labour - jobs, plots, stores, mills, plots > 0, milling);
    }

    /// <summary>每轮水利扩建提高一层可经营田地的密度，农田消失时停止收获。</summary>
    private static int FarmScale(Census book) => 1 << Math.Max(0, Math.Min(20, book.Irrigation));

    /// <summary>仓容按已完成的仓库和扩建计算，水利和民居都不直接产出库位。</summary>
    private static long Capacity(Census book, int stores) => 128L * stores * (1L << Math.Max(0, Math.Min(20, book.Silos)));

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
            HousingPressure(city, book) < 0 ||
            SettlementStock.Available(city, "wood") < 14 || SettlementStock.Available(city, "stone") < 12) return 0;
        int homes = city.buildings.Count(b => b.asset.housing_slots > 0 && b.isUsable() && !b.isUnderConstruction());
        Housing(book, homes);
        if (homes == 0) return 0;
        int work = 4;
        if (book.Blocks < homes)
        {
            if (!SettlementStock.Build(city, 4, 2)) return 0;
            book.Blocks++;
        }
        else
        {
            if (book.Fields == 0 || book.Flour < book.Need || city.storages.Count == 0) return 0;
            long limit = Math.Min(200000000L, Math.Min(200000L * homes, 500000L * city.zones.Count));
            work = Math.Min(workers, 4 + book.WardBeds / 128);
            int extra = (int)Math.Min(limit - book.WardBeds, 8L * work);
            if (extra <= 0 || !SettlementStock.Build(city, 4, 2)) return 0;
            book.WardBeds += extra;
        }
        city.setStatusDirty();
        return work;
    }

    /// <summary>田庄代表实物农田周围由名册劳力耕作的田地。原版麦株单独收割，田庄不复制其物品。</summary>
    private static void FarmEstate(City city, Census book, int labour)
    {
        int fields = 0, mills = 0, stores = 0;
        foreach (var zone in city.zones)
        foreach (var tile in zone.tiles)
            if (tile.zone == zone && tile.Type.farm_field && !tile.Type.block && VillageDutyService.SafeWorkSite(city, tile)) fields++;
        foreach (var stock in city.storages)
        {
            if (!stock.isUsable() || stock.isUnderConstruction() || !VillageDutyService.SafeWorkSite(city, stock.current_tile)) continue;
            stores++;
            if (stock.asset.type == "type_windmill" && FamilyFarmService.OpenMillPlaces(stock) > 0) mills++;
        }
        book.Fields = fields;
        if (stores == 0) return;
        int work = EstateCycle(city, book, labour, fields, stores, mills);
        book.Jobs += work;
        // 一次只向实际粮仓交付有空位的成粮，剩下的留作本地供养。
        if (city.isInDanger() || book.Flour <= book.Need * 9 + 1 || city.getTotalFood() >= OnRoll(city)) return;
        int spare = (int)Math.Min(64, book.Flour - book.Need * 9);
        int stored = SettlementStock.Deposit(city, "wheat", spare);
        book.Flour -= stored;
        book.Shipped += stored;
    }

    /// <summary>只读田地、工位和可用人数。已成熟的面积按水利折算完成，仓储不足时暂停增产。</summary>
    private static int TendFields(Census book, int labour, int fields, int stores, int mills, bool harvest, bool milling)
    {
        if (labour <= 0 || stores <= 0) return 0;
        long capacity = Capacity(book, stores);
        int plots = harvest ? Math.Min(fields, labour * plotsPerMonth) : 0;
        double collected = Math.Min(Math.Max(0, capacity - book.Grain - book.Flour), plots * 4d);
        book.Grain += collected;
        book.Reaped += collected;
        int jobs = (int)Math.Ceiling(collected / (4 * plotsPerMonth));
        int millers = milling ? (int)Math.Min(labour - jobs, 4L * mills * FarmScale(book) * plotsPerMonth) : 0;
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
            source.Flour < source.Need * 3 + 32 || SettlementStock.Available(city, "wood") < 14 ||
            SettlementStock.Available(city, "stone") < 12 || other.storages.Count == 0 || other.zones.Count == 0) return false;
        int homes = other.buildings.Count(b => b.asset.housing_slots > 0 && b.isUsable() && !b.isUnderConstruction());
        if (homes == 0) return false;
        int work = Math.Min(1024, Math.Min(source.Adults - source.Jobs, 8 + target.WardBeds / 64));
        long limit = Math.Min(200000000L, Math.Min(200000L * homes, 500000L * other.zones.Count));
        int beds = (int)Math.Min(work * 4, limit - target.WardBeds);
        if (beds <= 0 || Beds(other) + beds <= Residents(other)) return false;
        double grant = Math.Min(source.Flour - source.Need * 3, beds);
        if (!SettlementStock.Build(city, 4, 2)) return false;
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
