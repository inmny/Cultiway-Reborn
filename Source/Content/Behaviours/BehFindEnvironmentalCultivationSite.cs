using ai.behaviours;
using ai;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Skills;
using Cultiway.Content.Extensions;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Behaviours;

/// <summary>根据主修功法的环境规则选定附近修炼地点。</summary>
public sealed class BehFindEnvironmentalCultivationSite : BehaviourActionActor
{
    [Hotfixable]
    public override BehResult execute(Actor pActor)
    {
        var owner = pActor.GetExtend();
        var method = CultivateMethods.Active(owner);
        var rule = method?.EnvironmentRule;
        if (rule == null) return BehXianCultivate.Interrupt(pActor, WorkClock.Hold.Terrain);
        if (!WorkClock.TakePrepared(pActor))
        {
            Testing.SimulationLab.Active?.DepartForWork(pActor);
            var site = method.Course != null ? method.Course.Site(owner, method) : CultivationEnvironmentService.ResolveSite(owner, method);
            if (site == null) return BehXianCultivate.Interrupt(pActor, WorkClock.Hold.Terrain);
            pActor.beh_tile_target = site;
            // 无位移时不消耗额外行为拍。真正的身法仍等原动作完成后交给寻路。
            if (site != pActor.current_tile && ActionSimulation.TryTravelShortcut(pActor, site))
            {
                WorkClock.Prepare(pActor, site.tile_id);
                pActor.timer_action = ActionSimulation.TravelPreparation;
                return BehResult.RepeatStep;
            }
        }
        if (pActor.beh_tile_target == pActor.current_tile) return WorkClock.Prepared(pActor, this);

        var destination = pActor.beh_tile_target;
        ExecuteEvent result = pActor.goTo(
            destination,
            rule.WalkOnWater,
            rule.WalkOnBlocks,
            rule.WalkOnLava);
        if (result != ExecuteEvent.False) return BehResult.Continue;

        WorkClock.Defer(pActor, typeof(TrainingPlan), WorkClock.Hold.Route,
            destination.tile_id, 30);
        pActor.beh_tile_target = pActor.current_tile;
        return BehResult.Continue;
    }
}
