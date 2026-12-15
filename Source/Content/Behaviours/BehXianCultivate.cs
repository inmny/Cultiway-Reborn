using Cultiway.Core.Visuals.ActorActions;
using ai.behaviours;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Behaviours;

public class BehXianCultivate : BehCityActor
{
    private const float TickInterval = 1f;

    [Hotfixable]
    public override BehResult execute(Actor pObject)
    {
        pObject.data.get(ContentActorDataKeys.CultivateTime_float, out var time, -TimeScales.SecPerMonth);

        var actor_extend = pObject.GetExtend();
        ref var xian = ref actor_extend.GetCultisys<Xian>();
        if (time <= -TimeScales.SecPerMonth)
        {
            time = (xian.CurrLevel + 1) * TimeScales.SecPerMonth;
        }

        if (time > 0)
        {
            float elapsed = System.Math.Min(time, Autonomy.WorkClock.Take(pObject, this) * Testing.SimulationLab.Rate("wait", pObject));
            time -= elapsed;

            var context = new Libraries.CultivationTriggerContext(
                actor_extend,
                Libraries.CultivationTriggerKind.ActiveTick,
                Libraries.CultivationActivityKind.Meditation,
                elapsed, remainingActivitySeconds: time);
            if (elapsed > 0) CultivateMethods.TryDispatch(in context);
            if (xian.wakan < pObject.stats[BaseStatses.MaxWakan.id] && time > 0f)
            {
                pObject.data.set(ContentActorDataKeys.CultivateTime_float, time);
                pObject.timer_action = Core.Performance.SimulationPeriod.RepeatDelay(pObject, TickInterval / Testing.SimulationLab.Rate("wait", pObject));
                ActorActions.Play(pObject, ActorActionId.Meditate, ActorActionSource.Activity, duration: TickInterval + .02f);
                return BehResult.RepeatStep;
            }
        }

        pObject.data.set(ContentActorDataKeys.CultivateTime_float, -TimeScales.SecPerMonth);
        Autonomy.WorkClock.End(pObject);
        ActorActions.EndActivity(pObject, ActorActionId.Meditate);
        return BehResult.Continue;
    }
}
