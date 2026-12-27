using System;
using Cultiway.Const;
using Cultiway.Content.KingdomPolicies;

namespace Cultiway.Content.FamilyFarming;

public static partial class FamilyFarmService
{
    /// <summary>每月四次基础消耗。战斗、生育和每次代谢量照旧。</summary>
    internal const double DaysPerMeal = 30d / 4;
    /// <summary>按当前日长折算的模拟秒。</summary>
    internal static float NutritionInterval => (float)(DaysPerMeal * TimeScales.SecPerDay);

    /// <summary>当前可食库存与下次收割前的需要。原粮、运途和作物只影响生产，不算进现粮。</summary>
    internal readonly struct FoodReserve
    {
        /// <summary>可直接食用的仓储份数。</summary>
        internal readonly int Food;
        /// <summary>需要周转的口粮，含补充营养和收割后的加工余量。</summary>
        internal readonly int Required;
        /// <summary>居民正运送的原粮和麦粮。</summary>
        internal readonly int InTransit;
        /// <summary>预计一年内可采收的麦株。</summary>
        internal readonly int Crops;
        /// <summary>提前备粮，尤其关注无库存时的原粮加工。</summary>
        internal bool Shortage => Food < Required;
        /// <summary>当月生产看近期能否维持，长期闭关还要看季节缺口和替班能力。</summary>
        internal readonly int Hands;
        internal readonly double Monthly, Ready;
        internal readonly bool Crowded, Recovering;
        /// <summary>按能维持的天数估算，原粮与在途物资不会凭空成为口粮。</summary>
        internal double Days => Monthly > 0 ? 30 * Ready / Monthly : double.MaxValue;
        /// <summary>短期需要保留的现场劳力。只影响派工，不提供任何额外工时。</summary>
        internal int Essential => Monthly <= 0 ? 0 : Math.Min(Hands,
            (int)Math.Min(int.MaxValue, Math.Ceiling(Monthly / Autonomy.PopulationRegister.ShiftsPerMonth)));
        /// <summary>紧缺且没有充足的替班者时优先保留生产能力。</summary>
        internal bool Urgent => Monthly > 0 && (Days < 30 || Recovering && Days < 90);

        /// <summary>只保存用来决定本轮劳动优先级的数量。</summary>
        internal FoodReserve(int food, FarmState state, double flour)
        {
            Food = food;
            Required = state.RequiredFood;
            InTransit = state.InTransit;
            Crops = state.StandingCrops;
            Monthly = state.Monthly;
            Ready = food + flour;
            Hands = state.Hands;
            Crowded = state.Crowded;
            Recovering = state.Recovering;
        }
    }

    /// <summary>人口、在田作物与背包按村庄轮换复查，派工和磨粮共用同一份估计。</summary>
    internal static FoodReserve Reserve(City city)
    {
        var state = State(city);
        double now = World.world.getCurWorldTime();
        if (now >= state.NextEstimate || state.DayLength != TimeScales.SecPerDay)
        {
            state.DayLength = TimeScales.SecPerDay;
            state.NextEstimate = now + Math.Min(15, TimeScales.SecPerMonth / 4);
            EstimateDemand(city, state);
        }
        return new FoodReserve(city.getTotalFood(), state, Autonomy.PopulationRegister.AvailableFlour(city));
    }

    /// <summary>结合真实代谢、幼儿储备及每批麦子的最早收获月。按一份麦粮的营养折算缺口。</summary>
    private static void EstimateDemand(City city, FarmState state)
    {
        int transit = 0, need = 0, population = 0, metabolism = 0, hands = 0;
        int meal = Math.Max(1, ResourceLibrary.wheat.restore_nutrition);
        foreach (Actor actor in city.units)
        {
            if (actor.city != city || !actor.isAlive()) continue;
            if (actor.canWork() && !actor.isWarrior() && !actor.isFighting() && !ModClass.I.SubWorldManager.IsAway(actor))
                hands++;
            if (actor.inventory.hasResources())
                foreach (var cargo in actor.inventory.getResources())
                    if (FamilyCropCatalog.IsFarmResource(cargo.Key)) transit += cargo.Value.amount;
            if (!actor.needsFood() || actor.isEgg()) continue;
            population++;
            metabolism += actor.subspecies.getMetabolicRate();
            int reserve = actor.isBaby() ? SimGlobals.m.nutrition_start_level_baby : SimGlobals.m.nutrition_cost_new_baby;
            need += Math.Max(0, reserve - actor.getNutrition());
        }
        // 下次只有少数麦子能收时，仍需为后续月份存粮。每个地块只计一株。
        Array.Clear(state.Harvest, 0, state.Harvest.Length);
        Array.Clear(state.Fresh, 0, state.Fresh.Length);
        bool seasonal = KingdomPolicyService.Has(city, KingdomPolicyCard.SeasonalFarming);
        int month = Date.getCurrentMonth();
        state.StandingCrops = 0;
        foreach (var zone in city.zones)
        foreach (var building in zone.buildings_all)
        {
            if (!building.asset.wheat || building.current_tile.zone != zone || !building.isUsable()) continue;
            int wait = FamilyCropCalendar.MonthsToHarvest(building, seasonal, month);
            if (wait >= state.Harvest.Length) continue;
            string product = FamilyCropCatalog.Product(building);
            if (product == RawGrainId) state.Harvest[wait] += Yield(building);
            else if (product != null && AssetManager.resources.get(product).food) state.Fresh[wait] += Yield(building);
            state.StandingCrops++;
        }
        // 每月先扣需求，下一月再计可能到仓的麦粮。加工受实际工位和在途工作限制。
        bool milling = KingdomPolicyService.Has(city, KingdomPolicyCard.GrainMilling);
        int throughput = 0;
        foreach (var store in city.storages)
            if (store.isUsable() && !store.isUnderConstruction()) throughput += OpenMillPlaces(store) * MillingRate(store);
        double pending = city.getResourcesAmount(RawGrainId) + Autonomy.PopulationRegister.StoredGrain(city);
        double monthly = metabolism * (double)TimeScales.SecPerMonth / NutritionInterval / meal;
        if (WorldLawLibrary.world_law_hunger.isEnabled()) monthly += Autonomy.PopulationRegister.MonthlyFood(city);
        state.Hands = hands;
        state.Monthly = WorldLawLibrary.world_law_hunger.isEnabled() ? monthly : 0;
        Autonomy.PopulationRegister.Pressure(city, out state.Crowded, out state.Recovering);
        // 已入田庄库的成粮只抵扣名册本地需求。实体仓库仍需保留周转粮。
        double reserveGrain = Autonomy.PopulationRegister.AvailableFlour(city);
        double deficit = (double)need / meal - reserveGrain, peak = Math.Max(0, deficit);
        int workers = WorkCapacity(city, hands) + Autonomy.PopulationRegister.Adults(city);
        if (throughput == 0 && !city.isInDanger()) throughput = workers;
        for (int i = 0; i < state.Harvest.Length; i++)
        {
            deficit += monthly;
            peak = Math.Max(peak, deficit);
            int m = 1 + (month - 1 + i) % 12;
            int shifts = VillageDuties.VillageDutyService.AllowsWork(city, m)
                ? Crafting.Workload.Throughput(int.MaxValue, workers, 1) : 0;
            int reaped = (int)Math.Min(state.Harvest[i], (long)shifts * BundleSize);
            shifts -= (int)Math.Ceiling((double)reaped / BundleSize);
            int fresh = Math.Min(state.Fresh[i], shifts);
            shifts -= fresh;
            deficit -= fresh;
            if (milling) pending += reaped;
            else deficit -= reaped;
            double processed = Math.Min(pending, Math.Min(shifts, throughput * Autonomy.PopulationRegister.ShiftsPerMonth));
            deficit -= processed;
            pending -= processed;
        }
        state.RequiredFood = (int)Math.Min(int.MaxValue, Math.Max(1, population + Math.Ceiling(peak)));
        state.InTransit = transit;
    }
}
