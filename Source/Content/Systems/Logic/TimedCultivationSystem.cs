using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Systems.Logic;

/// <summary>按月结算无需占用角色任务的修炼方式。</summary>
public sealed class TimedCultivationSystem : QuerySystem<Xian, ActorBinder>
{
    private static float UpdateInterval => TimeScales.SecPerMonth;
    private readonly List<ActorExtend> pendingActors = new();

    public TimedCultivationSystem()
    {
        Filter.AnyTags(Tags.Get<TimedCultivationTag>());
        Filter.WithoutAnyTags(Tags.Get<TagRecycle>());
    }

    protected override void OnUpdate()
    {
        if (Tick.deltaTime <= 0) return;
        for (int month = 0; month < Cultiway.Core.Performance.SimulationTime.Months; month++) SettleMonth();
    }

    /// <summary>每跨过一个日历月界，按本月实际资格结算一次。</summary>
    private void SettleMonth()
    {
        pendingActors.Clear();
        Query.ForEachComponents((ref Xian xian, ref ActorBinder binder) =>
        {
            Actor actor = binder.Actor;
            if (actor != null && actor.isAlive() && ModClass.I.SubWorldManager?.IsAway(actor) != true) pendingActors.Add(actor.GetExtend());
        });

        for (var i = 0; i < pendingActors.Count; i++)
        {
            var context = new CultivationTriggerContext(
                pendingActors[i],
                CultivationTriggerKind.TimedTick,
                elapsedSeconds: UpdateInterval);
            int periods = Testing.SimulationLab.Active?.Periods(pendingActors[i].Base) ?? 1;
            for (int period = 0; period < periods; period++)
                if (!CultivateMethods.TryDispatch(in context)) break;
        }
    }
}
