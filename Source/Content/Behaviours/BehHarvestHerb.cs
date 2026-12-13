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
        var target = pActor.beh_actor_target;
        if (target.isAlive())
        {
            float power = CitizenJobs.GetHerbGatheringPower(pActor);
            if (!BehFindTargetForCollector.CanHarvest(pActor, target.a, power))
            {
                pActor.beh_actor_target = null;
                return BehResult.RestartTask;
            }
            if (pActor.isInAttackRange(target)) pActor.tryToAttack(target);
            if (target.isAlive()) return BehResult.RestartTask;
        }

        ModClass.LogInfo($"[{pActor.city?.name}] Harvested herb");
        return BehResult.Continue;
    }
}
