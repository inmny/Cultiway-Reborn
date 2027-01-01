using ai.behaviours;
using Cultiway.Content.Behaviours;

namespace Cultiway.Content;

/// <summary>村庄的补种树木和养蜂采蜜任务。</summary>
public partial class ActorTasks
{
    /// <summary>伐木交付后，寻找空地并补种一棵当地树木。</summary>
    public static BehaviourTaskActor VillagePlantTree { get; private set; }

    /// <summary>补种沿用原版移动和动作等待，不在村庄调度里直接生成树木。</summary>
    private static void InitVillageOccupationTasks()
    {
        VillagePlantTree.locale_key = "Cultiway.Village.PlantTree";
        VillagePlantTree.setIcon("ui/Icons/citizen_jobs/iconCitizenJobWoodcutter");
        VillagePlantTree.addBeh(new BehFindVillageTreeSite());
        VillagePlantTree.addBeh(new BehGoToTileTarget());
        VillagePlantTree.addBeh(new BehWait(2f));
        VillagePlantTree.addBeh(new BehPlantVillageTree());
        VillagePlantTree.addBeh(new BehWait(3f));

        // 保留原版采蜜动画、采收、交货和需求检查。空巢和新址只做养护，不进入采收。
        var honey = AssetManager.tasks_actor.get("collect_honey");
        int find = honey.list.FindIndex(b => b is BehCityActorFindBuilding { _type: "type_hive" });
        if (find < 0 || find + 2 >= honey.list.Count || honey.list[find + 1] is not BehGetTargetBuildingMainTile ||
            honey.list[find + 2] is not BehGoToTileTarget) return;
        int extract = honey.list.FindIndex(find + 3, b => b is BehExtractResourcesFromBuilding);
        if (extract < 0) return;
        honey.locale_key = "Cultiway.Village.KeepBees";
        var rest = honey.list.GetRange(find + 2, honey.list.Count - find - 2);
        honey.list.RemoveRange(find, honey.list.Count - find);
        honey.addBeh(new BehChooseHive());
        honey.list.Add(rest[0]);
        honey.addBeh(new BehWait(2f));
        honey.addBeh(new BehTendHive());
        int harvest = extract - find - 2;
        honey.list.AddRange(rest.GetRange(1, harvest - 1));
        honey.addBeh(new BehCheckHiveHarvest());
        honey.list.AddRange(rest.GetRange(harvest, rest.Count - harvest));
    }
}
