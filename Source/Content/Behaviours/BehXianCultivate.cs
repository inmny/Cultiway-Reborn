using System;
using ai.behaviours;
using Cultiway.Const;
using Cultiway.Core;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Libraries;
using Cultiway.Content.Extensions;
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
            float horizon = Math.Min(schedule.Horizon, (xian.CurrLevel + 1) * TimeScales.DaysPerMonth);
            if (Ways.Rotate(owner)) horizon = Math.Min(horizon, TimeScales.DaysPerMonth);
            rest = DailyWork.Period(person).Limit(horizon);
            if (rest < horizon) Testing.SimulationLab.Active?.Session.Add("activity.short");
        }
        var reason = TrainingPlan.Barrier(person);
        if (reason != WorkClock.Hold.None) return Interrupt(person, reason);
        Testing.SimulationLab.Active?.ArriveAtWork(person);
        float rate = Testing.SimulationLab.Rate("wait", person);
        float days = Math.Min(rest, (float)WorkClock.TakeDays(person, step, rest / rate) * rate);
        // 每次外出最多短收一班。只有第一段有工时且现场仍有料才交割，下一拍再使用旧库存。
        if (days > 0 && activity == CultivationActivityKind.EnvironmentalMeditation &&
            WorkClock.BeginWork(person) && CultivationSettlementService.Gather(owner,
                owner.GetMainCultibook()?.GetCultivateMethod()?.EnvironmentRule, days / rate))
        {
            person.data.set(ContentActorDataKeys.CultivateDays, rest);
            person.timer_action = WorkClock.NextInterval(WorldCalendar.Today, rest / rate);
            ActorActions.Play(person, ActorActionId.Meditate, ActorActionSource.Activity, duration: person.timer_action + .02f);
            return BehResult.RepeatStep;
        }
        // 一处有行功上限时，个人作息也只核销在这里能练的部分。
        var course = CultivateMethods.Active(owner)?.Course;
        if (course != null) days = Math.Min(days, course.Available(owner));
        rest -= days;
        if (days > 0)
        {
            var context = new CultivationTriggerContext(owner, CultivationTriggerKind.ActiveTick, activity,
                days * TimeScales.SecPerDay, remainingActivitySeconds: rest * TimeScales.SecPerDay);
            float before = xian.wakan;
            bool ran = CultivateMethods.TryDispatch(in context);
            if (!person.isAlive()) return BehResult.Stop;
            xian = ref owner.GetCultisys<Xian>();
            var plan = new TrainingPlan(person, xian.CurrLevel, GrowthOutlook.Read(owner));
            if (ran && (xian.wakan > before || ManualTraining.CanStudy(owner)))
                plan.Commit(person, days / rate);
            if ((!ran || xian.wakan <= before) && before < person.stats[BaseStatses.MaxWakan.id] - .1f)
            {
                person.data.set(ContentActorDataKeys.CultivateDays, rest);
                return Interrupt(person, WorkClock.Hold.Supply);
            }
            if (ran && rest <= .0001f && xian.wakan > before && !Ways.Rotate(owner) && plan.Continue(days / rate) &&
                !person.isHungry() && !TrainingPlan.Unsafe(person) &&
                xian.wakan < person.stats[BaseStatses.MaxWakan.id] - .1f)
            {
                var period = DailyWork.Period(person);
                if (period.Cost(TimeScales.DaysPerMonth) == 0)
                {
                    rest = TimeScales.DaysPerMonth;
                    Testing.SimulationLab.Active?.Session.Add("training.continued");
                }
            }
        }
        if (course?.Available(owner) <= .0001f) rest = 0;
        if (person.isAlive() && rest > .0001f && (xian.wakan < person.stats[BaseStatses.MaxWakan.id] - .1f || ManualTraining.CanStudy(owner)))
        {
            person.data.set(ContentActorDataKeys.CultivateDays, rest);
            // 对齐原日历班次。到期仍以真实经过时间核算，最后一段不超过剩余天数。
            float interval = WorkClock.NextInterval(WorldCalendar.Today, rest / rate);
            // 原版等到倒计时严格为负才执行，边界值少量向内取整。
            person.timer_action = Math.Max(0, interval - .00001f);
            ActorActions.Play(person, ActorActionId.Meditate, ActorActionSource.Activity, duration: interval + .02f);
            return BehResult.RepeatStep;
        }
        person.data.set(ContentActorDataKeys.CultivateDays, 0f);
        WorkClock.End(person);
        ActorActions.EndActivity(person, ActorActionId.Meditate);
        return step is BehaviourActionActor completed ? WorkClock.Prepared(person, completed) : BehResult.Continue;
    }
}
