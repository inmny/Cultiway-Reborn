using System;
using Cultiway.Const;
using Cultiway.Core;
using Cultiway.Core.ActorAI;

namespace Cultiway.Content.Autonomy;

/// <summary>个人今年预留的修行时间。只在选择工作和实际闭关时读取，意向不发放收益。</summary>
internal readonly struct TrainingPlan
{
    /// <summary>同一班次内稳定，保留五班中的两个普通岗位机会。</summary>
    internal static bool Routine(long id, double today) =>
        ((long)Math.Floor(today / WorldCalendar.ShiftDays) + id) % 5 is 0 or 2;

    /// <summary>日期以万分之一日记录，长存档不用单精度绝对时间。</summary>
    private const long Scale = 10000;
    private const string DateKey = "cw.practice.stamp";
    private const string BalanceKey = "cw.practice.balance";
    /// <summary>本次评估的连续需求。</summary>
    internal readonly ActivityWindow Window;

    /// <summary>按本人错开的年度编号，避免全城元旦一起闭关。</summary>
    private readonly int year;
    /// <summary>本人本年已经坐定的日数，包含到场后发现缺灵的时间。</summary>
    private readonly float worked;
    /// <summary>按身份、境界与寿命估计的年度投入。</summary>
    private readonly float budget;
    /// <summary>按本人本年的真实投入推算本次可持续的日数，只用于安排，不预支收入。</summary>
    internal float Horizon => Math.Clamp(Window.Balance, TimeScales.DaysPerMonth, 3 * TimeScales.DaysPerMonth);

    /// <summary>本月是否倾向主动闭关。</summary>
    internal readonly bool Wants;
    /// <summary>已经明显落后于年度计划。</summary>
    internal readonly bool Behind;
    /// <summary>依年度预算与已完成日数推算下个应开工日。错峰年度跨界时重新判断。</summary>
    internal readonly double ReviewDay;

    /// <summary>使用同一日历意向，反复换工不刷新随机机会。只有下次实际工作才写回。</summary>
    internal TrainingPlan(Actor actor, int level, GrowthOutlook outlook)
    {
        double today = WorldCalendar.Today + actor.id % 360;
        year = (int)(today / 360);
        actor.data.get("cw.practice.year", out int saved, -1);
        actor.data.get("cw.practice.days", out float done, 0);
        worked = saved == year ? done : 0;
        bool devoted = actor.hasTrait(ActorTraits.Cultivator.id);
        budget = Math.Min(270, (devoted ? 150 : 60) + 24 * level + (outlook.Urgent ? 90 : 0));
        double now = WorldCalendar.Today;
        actor.data.get(DateKey, out long stamp, -1L);
        actor.data.get(BalanceKey, out float balance, 0f);
        // 老档仅首次用旧的年度完成量估计需要。首次派工才建立基点，询价没有副作用。
        if (stamp < 0) balance = (float)(budget * (today / 360 - year) - worked);
        float daily = budget / 360;
        Window = new ActivityWindow(now, stamp < 0 ? now : stamp / (double)Scale, balance,
            daily, Minimum(daily),
            Math.Min(budget, 3 * TimeScales.DaysPerMonth));
        ReviewDay = Window.Opens;
        Behind = Window.Due <= now;
        var choice = new FortuneSample(World.world.map_stats.life_dna, 0, actor.id,
            (long)(today / TimeScales.DaysPerMonth), 0x534954, 0);
        Wants = ReviewDay <= now || Window.Balance > 0 && choice.Unit() < (devoted ? .8 : .25);
    }

    private static float Minimum(float daily) => Math.Min((float)WorldCalendar.ShiftDays * 2, daily * TimeScales.DaysPerMonth);

    /// <summary>只在实际加入调度时初始化，换年不会抹去尚未兑现的承诺。</summary>
    internal void Enroll(Actor actor)
    {
        actor.data.get(DateKey, out long stamp, -1L);
        if (stamp < 0) Settle(actor, 0);
    }

    /// <summary>以有收益或实际研读的时段核销需求，等待、缺料和取消不抵扣。</summary>
    private void Settle(Actor actor, float days)
    {
        actor.data.set(DateKey, (long)Math.Round(WorldCalendar.Today * Scale));
        actor.data.set(BalanceKey, Window.After(days, TimeScales.DaysPerMonth));
    }

    /// <summary>记录实际坐定，跨年只将新年度的部分带入本年。</summary>
    internal void Commit(Actor actor, float days)
    {
        Settle(actor, days);
        float daily = budget / 360;
        if (daily > 0)
        {
            var next = new ActivityWindow(WorldCalendar.Today, WorldCalendar.Today,
                Window.After(days, TimeScales.DaysPerMonth), daily, Minimum(daily), budget);
            PersonalPlans.Main.Reschedule(actor, next.Opens);
        }
        double inYear = WorldCalendar.Today + actor.id % 360 - year * 360d;
        actor.data.set("cw.practice.year", year);
        actor.data.set("cw.practice.days", worked + (float)Math.Min(inYear, days));
    }

    /// <summary>只在已有进展时原地续期，不在空地上消耗整年。</summary>
    internal bool Continue(float current) => Wants && Window.Balance - current > 0;

    /// <summary>高危行动让位于脱险和恢复，不按状态持续时间反复预约闭关。</summary>
    internal static WorkClock.Hold Barrier(Actor actor)
    {
        if (!actor.isAlive() || actor.current_tile == null || ModClass.I.SubWorldManager?.IsAway(actor) == true)
            return WorkClock.Hold.Away;
        if (actor.needsFood() && actor.isStarving()) return WorkClock.Hold.Food;
        if (actor.has_attack_target && actor.isEnemyTargetAlive()) return WorkClock.Hold.Battle;
        if (actor.under_forces) return WorkClock.Hold.Movement;
        return actor.getHealth() < actor.getMaxHealth() * .5f ? WorkClock.Hold.Injury : WorkClock.Hold.None;
    }

    /// <summary>到场和日常安排使用同一人物条件。</summary>
    internal static bool Unsafe(Actor actor) => Barrier(actor) != WorkClock.Hold.None;

    /// <summary>最近枯竭或没有落点时短暂停留，换位置或重获供应后立即重新判断。</summary>
    internal static bool Ready(Actor actor)
    {
        if (Unsafe(actor)) return false;
        var reason = WorkClock.Blocked(actor, typeof(TrainingPlan), out int tile);
        if (tile != actor.current_tile.tile_id) return true;
        if (reason == WorkClock.Hold.Terrain) return false;
        return reason != WorkClock.Hold.Supply || WorldWakanService.GetClean(tile) > 0 ||
            WorldWakanService.GetDirty(tile) > 0;
    }
}
