using ai.behaviours;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Behaviours;

public class BehFindTargetForCollector : BehCityActor
{
    public override BehResult execute(Actor pActor)
    {
        if (pActor.beh_actor_target != null && isTargetOk(pActor, pActor.beh_actor_target.a)) return BehResult.Continue;

        pActor.beh_actor_target = GetClosestPlantActor(pActor);
        if (pActor.beh_actor_target != null) return BehResult.Continue;

        return BehResult.Stop;
    }

    private Actor GetClosestPlantActor(Actor collector)
    {
        temp_actors.Clear();
        foreach (var actor in Finder.getUnitsFromChunk(collector.current_tile, 3))
        {
            if (isTargetOk(collector, actor))
                temp_actors.Add(actor);
        }

        return Toolbox.getClosestActor(temp_actors, collector.current_tile);
    }

    private bool isTargetOk(Actor pActor, Actor pTarget)
    {
        return pTarget != null && pTarget != pActor && !pTarget.isRekt() && pTarget.isAlive() &&
               pTarget.asset == Actors.Plant && pTarget.current_tile.isSameIsland(pActor.current_tile) &&
               Crafting.PlantHarvest.Ready(pTarget) && Crafting.PlantHarvest.Kind(pTarget) != null;
    }
}
