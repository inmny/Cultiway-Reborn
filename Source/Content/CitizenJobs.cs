using Cultiway.Abstract;
using strings;

namespace Cultiway.Content;

[Dependency(typeof(ActorJobs))]
public class CitizenJobs : ExtendLibrary<CitizenJobAsset, CitizenJobs>
{
    [CloneSource(nameof(S_ActorJob.gatherer_herbs))]
    public static CitizenJobAsset HerbCollector { get; private set; }
    protected override bool AutoRegisterAssets() => true;
    protected override void OnInit()
    {
        HerbCollector.priority_no_food = 0;
        HerbCollector.unit_job_default = ActorJobs.HerbCollector.id;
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

            if (AssetManager.job_actor.get(asset.unit_job_default) == null)
                ModClass.LogError($"职位 {asset.id} 无法找到工作 {asset.unit_job_default}");
        }
    }
}