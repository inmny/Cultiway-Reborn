using ai;
using ai.behaviours;
using Cultiway.Content.Autonomy;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Behaviours;

/// <summary>每次开始日常吐纳时只选择一次地点，沿用原版寻路，野外失败时再试住所。</summary>
internal sealed class BehFindMeditationSite : BehCityActor
{
    public override BehResult execute(Actor actor)
    {
        Testing.SimulationLab.Active?.DepartForWork(actor);
        Building home = actor.getHomeBuilding();
        if (home != null && !home.isUsable()) home = null;
        WorldTile origin = home?.current_tile ?? actor.current_tile;
        if (origin == null) return BehResult.Stop;
        WorldTile target = CultivationEnvironmentService.ResolveMeditationSite(actor.GetExtend(), origin);
        if (target == null) return BehXianCultivate.Interrupt(actor, Autonomy.WorkClock.Hold.Terrain);
        if (home == null || target != origin)
        {
            if (home == null && !CultivationEnvironmentService.CanMeditateOutside(actor, target))
            {
                target = Autonomy.Workshop.Site(actor, out _);
                if (target == null) return BehResult.Stop;
            }
            actor.beh_building_target = null;
            actor.beh_tile_target = target;
            if (target == actor.current_tile || actor.goTo(target) != ExecuteEvent.False)
            {
                Core.Testing.ExperimentSession.Current?.Add("site.outside");
                return target == actor.current_tile ? WorkClock.Prepared(actor, this) : BehResult.Continue;
            }
            Core.Testing.ExperimentSession.Current?.Add("site.fallback");
        }
        if (home == null || home.current_tile.isOnFire()) return BehResult.Stop;
        actor.beh_building_target = home;
        actor.beh_tile_target = home.current_tile;
        Core.Testing.ExperimentSession.Current?.Add("site.home");
        if (actor.current_tile == home.current_tile) return WorkClock.Prepared(actor, this);
        return actor.goTo(home.current_tile) == ExecuteEvent.False ? BehResult.Stop : BehResult.Continue;
    }
}

/// <summary>在住所沿用原版进出建筑的动作。露天修炼到达时再次检查现场。</summary>
internal sealed class BehMeditationShelter : BehCityActor
{
    private readonly bool enter;
    private readonly BehaviourActionActor action;

    internal BehMeditationShelter(bool enter)
    {
        this.enter = enter;
        action = enter ? new BehStayInBuildingTarget() : new BehExitBuilding();
    }

    public override BehResult execute(Actor actor)
    {
        if (actor.beh_building_target is { } home)
            return home.isUsable() && (!enter || !home.current_tile.isOnFire()) ? action.execute(actor) : BehResult.Stop;
        if (enter && !CultivationEnvironmentService.CanMeditateOutside(actor, actor.current_tile)) return BehResult.Stop;
        actor.beh_tile_target = null;
        return enter ? WorkClock.Prepared(actor, this) : BehResult.Continue;
    }
}
