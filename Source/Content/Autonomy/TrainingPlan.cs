using System;
using Cultiway.Const;
using Cultiway.Core;

namespace Cultiway.Content.Autonomy;

/// <summary>个人今年预留的修行时间。只在选择工作和实际闭关时读取，意向不发放收益。</summary>
internal readonly struct TrainingPlan
{
    /// <summary>按本人错开的年度编号，避免全城元旦一起闭关。</summary>
    private readonly int year;
    /// <summary>本人本年已经坐定的日数，包含到场后发现缺灵的时间。</summary>
    private readonly float worked;
    /// <summary>按身份、境界与寿命估计的年度投入。</summary>
    private readonly float budget;
    /// <summary>本月是否倾向主动闭关。</summary>
    internal readonly bool Wants;
    /// <summary>已经明显落后于年度计划。</summary>
    internal readonly bool Behind;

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
        double due = budget * (today / 360 - year);
        Behind = due - worked >= 20;
        var choice = new FortuneSample(World.world.map_stats.life_dna, 0, actor.id,
            (long)(today / TimeScales.DaysPerMonth), 0x534954, 0);
        Wants = Behind || worked < budget && choice.Unit() < (devoted ? .8 : .25);
    }

    /// <summary>记录实际坐定，跨年只将新年度的部分带入本年。</summary>
    internal void Commit(Actor actor, float days)
    {
        double inYear = WorldCalendar.Today + actor.id % 360 - year * 360d;
        actor.data.set("cw.practice.year", year);
        actor.data.set("cw.practice.days", worked + (float)Math.Min(inYear, days));
    }

    /// <summary>只在已有进展时原地续期，不在空地上消耗整年。</summary>
    internal bool Continue(float current) => Behind && budget - worked - current >= TimeScales.DaysPerMonth;

    /// <summary>紧急事件立即归还任务。保留此前确认的工量和实际剩余天数。</summary>
    internal static bool Unsafe(Actor actor) => !actor.isAlive() || actor.needsFood() && actor.isStarving() ||
        actor.under_forces || actor.has_attack_target && actor.isEnemyTargetAlive() ||
        actor.getHealth() < actor.getMaxHealth() * .5f || actor.current_tile == null;
}
