using ai.behaviours;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Behaviours;

public class BehHarvestHerb : BehaviourActionActor
{
    public override void create()
    {
        base.create();
        null_check_actor_target = true;
    }

    [Hotfixable]
    public override BehResult execute(Actor pActor)
    {
        var plant = pActor.beh_actor_target?.a;
        if (plant == null || plant.asset != Actors.Plant) return BehResult.Stop;
        if ((pActor.current_position - plant.current_position).sqrMagnitude > 6.25f) return BehResult.RestartTask;
        bool picked = Crafting.PlantHarvest.Pick(pActor, plant);
        pActor.beh_actor_target = null;
        return picked ? BehResult.Continue : BehResult.Stop;
    }
}
