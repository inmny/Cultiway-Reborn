using ai.behaviours;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Behaviours;

public class BehFindTargetForCollector : BehCityActor
{
    /// <summary>灵药搜索沿用原来的最低目标修为。</summary>
    private const float MinimumHerbPower = 3f;

    public override BehResult execute(Actor pActor)
    {
        float power = CitizenJobs.GetHerbGatheringPower(pActor);
        if (power < MinimumHerbPower)
        {
            pActor.beh_actor_target = null;
            pActor.endJob();
            return BehResult.Stop;
        }
        if (CanHarvest(pActor, pActor.beh_actor_target?.a, power)) return BehResult.Continue;

        temp_actors.Clear();
        foreach (var plant in Finder.getUnitsFromChunk(pActor.current_tile, 3))
            if (CanHarvest(pActor, plant, power)) temp_actors.Add(plant);
        pActor.beh_actor_target = Toolbox.getClosestActor(temp_actors, pActor.current_tile);
        return pActor.beh_actor_target != null ? BehResult.Continue : BehResult.Stop;
    }

    /// <summary>旧目标和新目标都需要在同一座岛上，且灵药修为不能高于采集者。</summary>
    /// <param name="collector">正在采集灵药的人物。</param>
    /// <param name="plant">要检查的灵药，可能还没有目标。</param>
    /// <param name="collectorPower">采集者的当前修为。</param>
    internal static bool CanHarvest(Actor collector, Actor plant, float collectorPower)
    {
        if (collectorPower < MinimumHerbPower || plant == null || plant == collector || plant.asset != Actors.Plant ||
            !collector.canAttackTarget(plant) || !plant.current_tile.isSameIsland(collector.current_tile)) return false;
        lock (EntityStoreLock.GlobalLock)
        {
            if (!plant.TryGetExtend(out var extend)) return false;
            float herbPower = extend.GetPowerLevel();
            return herbPower >= MinimumHerbPower && herbPower <= collectorPower;
        }
    }
}
