using Cultiway.Abstract;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using strings;

namespace Cultiway.Content;

public class CitizenJobs : ExtendLibrary<CitizenJobAsset, CitizenJobs>
{
    [CloneSource(nameof(S_ActorJob.gatherer_herbs))]
    public static CitizenJobAsset HerbCollector { get; private set; }
    protected override bool AutoRegisterAssets() => true;
    protected override void OnInit()
    {
        HerbCollector.priority_no_food = 0;
        HerbCollector.should_be_assigned = actor => GetHerbGatheringPower(actor) > 0f;
    }

    /// <summary>读取采集者实际拥有的修为，无修为时为零。</summary>
    /// <param name="actor">准备领取或执行灵药采集的人物。</param>
    internal static float GetHerbGatheringPower(Actor actor)
    {
        lock (EntityStoreLock.GlobalLock)
            return actor.TryGetExtend(out var extend) && Cultisyses.HasAnyCultisys(extend) ? extend.GetPowerLevel() : 0f;
    }

    protected override void PostInit(CitizenJobAsset asset)
    {
        var library = (CitizenJobLibrary)cached_library;
        if (asset.common_job)
        {
            if (asset.priority_no_food > 0) library.list_priority_high_food.Add(asset);

            if (asset.priority > 0)
                library.list_priority_high.Add(asset);
            else
                library.list_priority_normal.Add(asset);

            asset.unit_job_default = asset.id;
        }
    }
}
