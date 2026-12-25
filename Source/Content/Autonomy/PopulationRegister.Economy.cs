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
        /// <summary>读入旧档中尚未落地的播种面积和月份，逐格交给真实作物。</summary>
        public int SpringArea, WinterArea;
        public long SpringSown { get; set; }
        public long WinterSown { get; set; }
        /// <summary>投入过实际木石的水利层数，脱离住房独立结算。</summary>
        public int Irrigation;
        /// <summary>有仓储建筑支撑的粮仓扩建级数。每级另付建材和工月。</summary>
        public int Silos;
        /// <summary>由当地供养的在场居民用粮，区别于仓间转运。</summary>
        public double Relief;
        /// <summary>已付工时的手磨产出、上月供养缺口和累计救济入库。</summary>
        public double HandGround, Deficit, Aid;
        /// <summary>最后出现断供的月份。短期救济不得立即变成迁居配额。</summary>
        public long LastShortage = -12;
        /// <summary>上一轮安全可用的仓房和工位，每月随实际设施更新。</summary>
        public int Stores, Stations;
        /// <summary>可自由分配的家庭劳力，不含个人托管任务。</summary>
        public int Workers;
    }

    /// <summary>已经磨好且可供城内居民食用的粮食。</summary>
    internal static double AvailableFlour(City city) => Local(city).Flour;

    /// <summary>供餐统一折算成麦粮。整件食物多出的营养随领取家庭保存。</summary>
    private static double Serve(City city, Census book, Subspecies species, double wanted)
    {
        if (wanted <= 0 || species == null || !species.needs_food) return 0;
        double given = 0;
        if (book.Flour > 0 && species.getAllowedFoodByDiet().Contains("wheat"))
        {
            given = Math.Min(book.Flour, wanted);
            book.Flour -= given;
        }
        while (given + 1e-7 < wanted && city != null)
        {
            var food = city.getRandomSuitableFood(species);
            if (food == null || food.restore_nutrition <= 0) break;
            double value = food.restore_nutrition / WheatValue;
            int amount = (int)Math.Min(int.MaxValue, Math.Ceiling((wanted - given) / value));
            int taken = SettlementStock.Withdraw(city, food.id, amount);
            if (taken == 0) break;
            given += value * taken;
        }
        if (given > 0) book.Dirty = true;
        return given;
    }

    private static double WheatValue => Math.Max(1, ResourceLibrary.wheat.restore_nutrition);

    /// <summary>短日历下，已经在城里的断粮居民也能领取本地实际余粮。</summary>
    internal static void Relieve(Actor actor)
    {
        if (!WorldLawLibrary.world_law_hunger.isEnabled() || !actor.needsFood()) return;
        var book = Local(actor.city);
        double amount = Serve(actor.city, book, actor.subspecies, 1);
        int nutrition = (int)Math.Floor(amount * WheatValue + 1e-7);
        book.Flour += Math.Max(0, amount - nutrition / WheatValue);
        if (nutrition <= 0) return;
        book.Relief += nutrition / WheatValue;
        actor.addNutritionFromEating(nutrition);
        if (actor.getNutrition() <= actor.subspecies.getMetabolicRate()) return;
        // 重复获得饱食只会续时，旧的饥饿回调仍可能取消工作。按即将到来的本次代谢复核。
        actor.finishStatusEffect("starving");
        actor.justAte();
    }

    /// <summary>外出的居民先吃自带口粮。尚无食物且能够自主行动时才发起一次回村寻路。</summary>
    internal static void SeekMeal(Actor actor)
    {
        var city = actor.city;
        if (actor.inventory.getResource("wheat") > 0 && actor.subspecies.getAllowedFoodByDiet().Contains("wheat"))
        {
            actor.takeFromInventory("wheat", 1);
            actor.addNutritionFromEating((int)WheatValue, pSetJustAte: true);
            return;
        }
        var runner = Core.ActorAI.MainWorldActorTasks.Instance;
        if (runner.Owns(actor) || actor.isWarrior() || actor.has_attack_target ||
            !VillageDutyService.CanChangeAssignment(actor) || city.getTile() is not { } home ||
            !actor.current_tile.isSameIsland(home) || !city.hasSuitableFood(actor.subspecies) && Local(city).Flour < 1) return;
        // 不从远处扣仓。抵达同一城市的有效地格后由下一次代谢或原版进食认领。
        runner.TryJourney(actor, home, false, _ => { });
    }

    /// <summary>空床、粮食缺口和就业共同决定扩建与迁居。保留一季准备时间。</summary>
    private static int HousingPressure(City city, Census book)
    {
        int residents = OnRoll(city) + book.Count;
        int future = Math.Max(4, book.Adults / 16);
        return residents + future - Beds(city);
    }

    /// <summary>一个月的可用工次。每次完成多少份由建筑或实际作物决定。</summary>
    internal const int ShiftsPerMonth = Crafting.Workload.MonthlyShifts;

    private static long Capacity(Census book, int stores) => 128L * stores * (1L + Math.Clamp(book.Silos, 0, 20));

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

    /// <summary>拥挤的城镇出木石、口粮和闲置工时，在陆路可达的同国小城先建移民住处。</summary>
    private static bool Sponsor(City city, Census source, City other, Census target)
    {
        if (WorldLawLibrary.world_law_civ_limit_population_100.isEnabled() ||
            !WorldLawLibrary.world_law_kingdom_expansion.isEnabled() || source.Workers - source.Jobs < 8 ||
            source.Flour < source.Need * 3 + 32 || SettlementStock.Available(city, "wood") < 14 ||
            SettlementStock.Available(city, "stone") < 12 || other.storages.Count == 0 || other.zones.Count == 0) return false;
        int homes = other.buildings.Count(b => b.asset.housing_slots > 0 && b.isUsable() && !b.isUnderConstruction());
        if (homes == 0) return false;
        int work = Math.Min(1024, Math.Min(source.Workers - source.Jobs, 8 + target.WardBeds / 64));
        long limit = Math.Min(200000000L, Math.Min(200000L * homes, 500000L * other.zones.Count));
        int beds = (int)Math.Min(work * 4, limit - target.WardBeds);
        if (beds <= 0 || Beds(other) + beds <= Residents(other)) return false;
        double grant = Math.Min(source.Flour - LocalNeed(city, source) * 3, beds);
        if (grant <= 0 || !SettlementStock.Build(city, 4, 2)) return false;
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

    /// <summary>按本地食性核算所有居民的月需。活跃人物本身仍由原版代谢，不在城册再次扣除。</summary>
    private static double LocalNeed(City city, Census book)
    {
        double need = book.Need;
        foreach (var actor in city.units)
            if (actor.isAlive() && actor.city == city && !actor.isEgg() && actor.needsFood() && actor.subspecies != null &&
                !ModClass.I.SubWorldManager.IsAway(actor))
                need += 4d * actor.subspecies.getMetabolicRate() / Math.Max(1, ResourceLibrary.wheat.restore_nutrition);
        return need;
    }

    /// <summary>运输只装载实体仓已有的成粮。扩建仓内的可用库存先抵本城三个月的需求。</summary>
    internal static int GrainTarget(City city)
    {
        var book = Local(city);
        return (int)Math.Clamp(Math.Ceiling(LocalNeed(city, book) * 3 - book.Flour), 0, int.MaxValue);
    }

    /// <summary>缺粮后先恢复两个完整月份。尚无耕地时须存够一年的粮才可接收新家庭。</summary>
    private static int ReceivingRoom(City city, Census book, int free)
    {
        if (free <= 0 || !WorldLawLibrary.world_law_hunger.isEnabled()) return Math.Max(0, free);
        if (book.LastShortage + 3 > book.Month || book.Deficit > 1e-7 || book.Stores == 0) return 0;
        double need = LocalNeed(city, book);
        double unit = Math.Max(4d / Math.Max(1, ResourceLibrary.wheat.restore_nutrition), need / Math.Max(1, Residents(city)));
        double stock = book.Flour + SettlementStock.Available(city, "wheat");
        int months = book.Fields > 0 && book.Stations > 0 ? 3 : 12;
        return (int)Math.Min(free, Math.Max(0, Math.Floor((stock / months - need) / unit)));
    }

    /// <summary>储备多于三个月的同国邻城按缺口支援至多三个月，供需双方同时入账。</summary>
    private static void SupplyNeighbours(City city, Census book)
    {
        if (city.kingdom == null || city.isInDanger()) return;
        double demand = LocalNeed(city, book);
        double missing = 3 * demand - book.Flour - SettlementStock.Available(city, "wheat");
        if (missing <= 0) return;
        foreach (var other in city.neighbours_cities_kingdom)
        {
            if (other == city || !other.isAlive() || other.kingdom != city.kingdom || other.isInDanger() ||
                other.getTile() is not { } tile || city.getTile()?.isSameIsland(tile) != true) continue;
            var source = Local(other);
            if (Math.Abs(source.Month - book.Month) > 1 || Residents(other) <= 0) continue;
            double reserve = LocalNeed(other, source) * 3;
            int grain = SettlementStock.Available(other, "wheat");
            double budget = Math.Min(missing, source.Flour + grain - reserve);
            if (budget <= 0) continue;
            double amount = Math.Min(budget, source.Flour);
            source.Flour -= amount;
            if (budget - amount >= 1) amount += SettlementStock.Withdraw(other, "wheat", (int)Math.Min(int.MaxValue, budget - amount));
            source.Shipped += amount;
            source.Dirty = true;
            book.Flour += amount;
            book.Received += amount;
            book.Aid += amount;
            book.Dirty = true;
            missing -= amount;
            if (missing <= 0) break;
        }
    }
}
