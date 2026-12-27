using System;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.VillageDuties;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Performance;
using Cultiway.Core.Testing;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>派工前的直线下界。到达仍由正式寻路、阻挡、体力和危险判定。</summary>
    internal static double TravelDays(Actor actor, WorldTile destination, int reach) =>
        new TripEstimate(actor).Days(destination.pos, reach);

    /// <summary>一次派工批次冻结移动能力和时钟。各候选复用纯数值，无须逐点查人物属性。</summary>
    internal readonly struct TripEstimate
    {
        private readonly UnityEngine.Vector2Int origin;
        private readonly double step, speed, day;

        internal TripEstimate(Actor actor)
        {
            origin = actor.current_tile.pos;
            step = SimulationTime.LogicSeconds;
            speed = SpeedOf(actor);
            day = WorldCalendar.DaySeconds;
        }

        /// <summary>同一行程下界同时用于工期和紧急拦截。</summary>
        internal static float SpeedOf(Actor actor) => Math.Max(.01f, Math.Max(1, actor.stats["speed"] *
            (actor.ai?.task?.speed_multiplier ?? 1f)) * PathfindingConfig.Default.WalkSpeedScale * SimGlobals.m.unit_speed_multiplier);

        internal double Days(UnityEngine.Vector2Int position, int reach = 0)
        {
            double distance = Math.Max(0, Math.Sqrt((origin - position).sqrMagnitude) - reach);
            double travel = distance / speed;
            return (distance == 0 ? 0 : step > 0 ? (Math.Ceiling(travel / step) + 1) * step : travel) / day;
        }
    }

    /// <summary>不替移动预支收益。用本人代谢、在途、在岗与返回时间核定口粮。</summary>
    internal static int FoodBudget(double days, int rate, int nutrition, int restore) =>
        (int)Math.Ceiling(Math.Max(0, (Math.Ceiling(days / FamilyFarmService.DaysPerMeal) + 1) * rate - nutrition)
            / Math.Max(1, restore));

    /// <summary>自愿远行才领取随身成粮，库存不足时推迟。救急和已在外的任务不向家乡远程扣粮。</summary>
    internal static bool PrepareTravel(Actor actor, WorldTile target, ActorTaskPlan plan)
    {
        var city = actor.city;
        if (plan.Meets != TaskNeed.None || city == null || actor.current_tile?.zone?.city != city ||
            target.zone?.city == city || !actor.needsFood() || !WorldLawLibrary.world_law_hunger.isEnabled() ||
            actor.subspecies == null || !actor.subspecies.getAllowedFoodByDiet().Contains("wheat")) return true;
        double days = 2 * TravelDays(actor, target, 0) + plan.UseSeconds / WorldCalendar.DaySeconds;
        int want = FoodBudget(days, actor.subspecies.getMetabolicRate(), actor.getNutrition(), (int)WheatValue)
            - actor.inventory.getResource("wheat");
        if (want <= 0) return true;
        if (want > 4 || SettlementStock.Available(city, "wheat") < want) return false;
        int taken = SettlementStock.Withdraw(city, "wheat", want);
        if (taken > 0)
        {
            actor.addToInventory("wheat", taken);
            ExperimentSession.Current?.Add("meal.packed", taken);
        }
        return taken == want;
    }

    /// <summary>优先找最近的安全补给点。城册与原版库存都在进入本城后通过 Serve 交割。</summary>
    private static WorldTile SupplyPoint(Actor actor)
    {
        var city = actor.city;
        var diet = actor.subspecies.getAllowedFoodByDiet();
        bool local = diet.Contains("wheat") && Local(city).Flour >= 1;
        int nearest = int.MaxValue;
        WorldTile point = null;
        foreach (var store in city.storages)
        {
            var tile = store.current_tile;
            if (!store.isUsable() || store.isUnderConstruction() || !VillageDutyService.SafeWorkSite(city, tile) ||
                !tile.isSameIsland(actor.current_tile)) continue;
            int distance = Toolbox.SquaredDistTile(actor.current_tile, tile);
            if (distance >= nearest) continue;
            foreach (string food in diet)
            {
                if (!local && (store.getResourcesAmount(food) <= 0 || SettlementStock.Available(city, food) <= 0)) continue;
                point = tile;
                nearest = distance;
                break;
            }
        }
        if (point != null || !local) return point;
        var home = city.getTile();
        return home != null && VillageDutyService.SafeWorkSite(city, home) && home.isSameIsland(actor.current_tile) ? home : null;
    }

    /// <summary>途中先吃随身口粮。到达后按本人的实际位置、食性和剩余库存服务一次。</summary>
    internal static void SeekMeal(Actor actor)
    {
        if (actor.inventory.getResource("wheat") > 0 && actor.subspecies.getAllowedFoodByDiet().Contains("wheat"))
        {
            actor.takeFromInventory("wheat", 1);
            actor.addNutritionFromEating((int)WheatValue, pSetJustAte: true);
            ExperimentSession.Current?.Add("meal.carried");
            return;
        }
        var tasks = MainWorldActorTasks.Instance;
        if (tasks.Owns(actor) || actor.isWarrior() || actor.has_attack_target ||
            !VillageDutyService.CanChangeAssignment(actor)) return;
        var point = SupplyPoint(actor);
        if (point == null) return;
        long id = actor.id;
        var city = actor.city;
        bool Valid() => actor.data?.id == id && actor.city == city && city.isAlive() &&
            VillageDutyService.SafeWorkSite(city, point);
        bool Reached() => VillageDutyService.SafeWorkSite(city, actor.current_tile);
        tasks.Travel(actor, point, ActorTaskPlan.Supply, result =>
        {
            if (result != ActorTaskResult.Completed || !Valid() || !Reached() || !actor.isAlive()) return;
            int before = actor.getNutrition();
            if (NeedsMeal(actor)) Relieve(actor);
            ExperimentSession.Current?.Add(actor.getNutrition() > before ? "meal.received" : "meal.unserved");
        }, Reached, Valid);
    }

    /// <summary>出发与领用共用提前量。营养回升后不会因为旧的饥饿图标再次领取。</summary>
    internal static bool NeedsMeal(Actor actor) =>
        actor.isHungry() || actor.getNutrition() <= actor.subspecies.getMetabolicRate() * 4;
}
