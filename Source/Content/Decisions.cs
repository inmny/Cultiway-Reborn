using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Sects;
using Cultiway.Core.CollectiveProjects;
using Cultiway.Utils.Extension;

namespace Cultiway.Content
{
    [Dependency(typeof(ActorTasks), typeof(SectJobs))]
    public class Decisions : ExtendLibrary<DecisionAsset, Decisions>
    {
        protected override bool AutoRegisterAssets()
        {
            return true;
        }
        public static DecisionAsset CivTravelToCity { get; private set; }
        public static DecisionAsset FindSectJob { get; private set; }
        /// <summary>允许组织应急工程打断普通民生任务的高优先级决策。</summary>
        public static DecisionAsset ExecuteEmergencyCollectiveProject { get; private set; }
        protected override void OnInit()
        {
            InitCivs();
            ExternalPotions.PotionRites.PreferFamily("find_lover");
            ExternalPotions.PotionRites.PreferFamily("check_lover_city");
            ExternalPotions.PotionRites.PreferFamily("sexual_reproduction_try");
            var founding = AssetManager.decisions_library.get("king_check_new_city_foundation");
            var weight = founding.weight_calculate_custom;
            founding.weight_calculate_custom = actor => (weight?.Invoke(actor) ?? founding.weight) *
                (Autonomy.PopulationRegister.Crowded(actor.kingdom) ? 4f : 1f);
            founding.has_weight_custom = true;
        }
        private void InitCivs()
        {
            CivTravelToCity.priority = NeuroLayer.Layer_1_Low;
            CivTravelToCity.path_icon = "ui/Icons/iconCity";
            CivTravelToCity.cooldown = 5;
            CivTravelToCity.unique = true;
            CivTravelToCity.action_check_launch = (Actor pActor) => pActor.city.hasZones();
            CivTravelToCity.weight = 0.5f;
            CivTravelToCity.list_civ = true;
            CivTravelToCity.task_id = ActorTasks.TravelToCity.id;

            FindSectJob.priority = NeuroLayer.Layer_3_High;
            FindSectJob.path_icon = "ui/Icons/iconShowTasks";
            FindSectJob.cooldown = SectConst.SectConstructionDecisionCooldown;
            FindSectJob.cooldown_on_launch_failure = true;
            FindSectJob.action_check_launch = SectJobService.HasAssignableJob;
            FindSectJob.weight = 1.8f;
            FindSectJob.task_id = ActorTasks.FindSectJob.id;

            ExecuteEmergencyCollectiveProject.priority = NeuroLayer.Layer_3_High;
            ExecuteEmergencyCollectiveProject.path_icon = "ui/Icons/iconWarning";
            ExecuteEmergencyCollectiveProject.cooldown = 1;
            ExecuteEmergencyCollectiveProject.cooldown_on_launch_failure = true;
            ExecuteEmergencyCollectiveProject.action_check_launch = actor =>
                CollectiveProjectService.HasAssignableProject(actor.GetExtend(), true);
            ExecuteEmergencyCollectiveProject.weight = 4f;
            ExecuteEmergencyCollectiveProject.list_civ = true;
            ExecuteEmergencyCollectiveProject.task_id = ActorTasks.ExecuteEmergencyCollectiveProject.id;
        }
        protected override void GlobalPostInit()
        {
            base.GlobalPostInit();
            var list_only_civ = AssetManager.decisions_library.list_only_civ.ToList();
            var list_only_children = AssetManager.decisions_library.list_only_children.ToList();
            var list_only_city =AssetManager.decisions_library.list_only_city.ToList();
            var list_only_animal =AssetManager.decisions_library.list_only_animal.ToList();
            var list_others = AssetManager.decisions_library.list_others.ToList();
            var current_index = AssetManager.decisions_library.list.Count;
            foreach (var asset in assets_added)
            {
                asset.decision_index = current_index++;
                asset.priority_int_cached = (int)asset.priority;
                asset.has_weight_custom = asset.weight_calculate_custom != null;
                if (!asset.unique)
                {
                    if (asset.list_baby)
                    {
                        list_only_children.Add(asset);
                    }
                    else if (asset.list_animal)
                    {
                        list_only_animal.Add(asset);
                    }
                    else if (asset.list_civ)
                    {
                        list_only_civ.Add(asset);
                    }
                    else
                    {
                        list_others.Add(asset);
                    }
                }
            }
            AssetManager.decisions_library.list_only_civ = list_only_civ.ToArray();
            AssetManager.decisions_library.list_only_children = list_only_children.ToArray();
            AssetManager.decisions_library.list_only_city = list_only_city.ToArray();
            AssetManager.decisions_library.list_only_animal = list_only_animal.ToArray();
            AssetManager.decisions_library.list_others = list_others.ToArray();
        }
    }
}
