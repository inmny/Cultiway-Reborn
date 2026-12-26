using System;
using ai.behaviours;
using Cultiway.Const;
using Cultiway.Core;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Libraries;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Behaviours;

/// <summary>各类闭关共用有效在岗日和结束动作，功法决定能否修炼及消耗。</summary>
public class BehXianCultivate : BehCityActor
{
    /// <summary>执行标准吐纳。</summary>
    [Hotfixable]
    public override BehResult execute(Actor pObject) => Meditate(pObject, this, CultivationActivityKind.Meditation);

    /// <summary>归还当前姿态与计时权，保留本人已经投入的实际天数。</summary>
    internal static BehResult Interrupt(Actor person, WorkClock.Hold reason)
    {
        WorkClock.End(person);
        ActorActions.EndActivity(person, ActorActionId.Meditate);
        if (reason is WorkClock.Hold.Supply or WorkClock.Hold.Terrain)
            WorkClock.Defer(person, typeof(TrainingPlan), reason, person.current_tile?.tile_id ?? -1, 5);
        var session = Testing.SimulationLab.Active?.Session;
        session?.Add("training.interrupted");
        session?.Add("training.stop." + reason);
        return BehResult.Stop;
    }

    /// <summary>剩余工量按天保存。只在功法入口换算成当前日长下的秒数。</summary>
    internal static BehResult Meditate(Actor person, object step, CultivationActivityKind activity)
    {
        var owner = person.GetExtend();
        ref var xian = ref owner.GetCultisys<Xian>();
        person.data.get(ContentActorDataKeys.CultivateDays, out float rest, 0f);
        if (rest <= 0)
        {
            var schedule = new TrainingPlan(person, xian.CurrLevel, GrowthOutlook.Read(owner));
            rest = Math.Min(schedule.Horizon, (xian.CurrLevel + 1) * TimeScales.DaysPerMonth);
        }
        var reason = TrainingPlan.Barrier(person);
        if (reason != WorkClock.Hold.None) return Interrupt(person, reason);
        Testing.SimulationLab.Active?.ArriveAtWork(person);
        float rate = Testing.SimulationLab.Rate("wait", person);
        float days = Math.Min(rest, (float)WorkClock.TakeDays(person, step, rest / rate) * rate);
        rest -= days;
        if (days > 0)
        {
            var context = new CultivationTriggerContext(owner, CultivationTriggerKind.ActiveTick, activity,
                days * TimeScales.SecPerDay, remainingActivitySeconds: rest * TimeScales.SecPerDay);
            float before = xian.wakan;
            bool ran = CultivateMethods.TryDispatch(in context);
            if (!person.isAlive()) return BehResult.Stop;
            var plan = new TrainingPlan(person, xian.CurrLevel, GrowthOutlook.Read(owner));
            plan.Commit(person, days / rate);
            if ((!ran || xian.wakan <= before) && before < person.stats[BaseStatses.MaxWakan.id] - .1f)
            {
                person.data.set(ContentActorDataKeys.CultivateDays, rest);
                return Interrupt(person, WorkClock.Hold.Supply);
            }
            if (ran && rest <= .0001f && xian.wakan > before && plan.Continue(days / rate) &&
                !person.isHungry() && !TrainingPlan.Unsafe(person) &&
                xian.wakan < person.stats[BaseStatses.MaxWakan.id] - .1f)
            {
                rest = TimeScales.DaysPerMonth;
                Testing.SimulationLab.Active?.Session.Add("training.continued");
            }
        }
        if (person.isAlive() && rest > .0001f && (xian.wakan < person.stats[BaseStatses.MaxWakan.id] - .1f || ManualTraining.CanStudy(owner)))
        {
            person.data.set(ContentActorDataKeys.CultivateDays, rest);
            // 对齐原日历班次。到期仍以真实经过时间核算，最后一段不超过剩余天数。
            double today = WorldCalendar.Today;
            double until = (Math.Floor(today / WorldCalendar.ShiftDays) + 1) * WorldCalendar.ShiftDays - today;
            if (until < .001) until += WorldCalendar.ShiftDays;
            float interval = (float)Math.Min(until, rest / rate) * TimeScales.SecPerDay;
            person.timer_action = Core.Performance.SimulationPeriod.RepeatDelay(person, interval);
            ActorActions.Play(person, ActorActionId.Meditate, ActorActionSource.Activity, duration: interval + .02f);
            return BehResult.RepeatStep;
        }
        person.data.set(ContentActorDataKeys.CultivateDays, 0f);
        WorkClock.End(person);
        ActorActions.EndActivity(person, ActorActionId.Meditate);
        return BehResult.Continue;
    }
}
