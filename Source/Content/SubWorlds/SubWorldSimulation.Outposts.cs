using System.Linq;
using Cultiway.Content.Extensions;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.SubWorlds;

internal sealed partial class SubWorldSimulation
{
    /// <summary>失去归属时保留旧址。施工只在本地交互完成后推进。</summary>
    private static void CheckOutpost(SubWorldRuntime space)
    {
        var state = space.Outpost;
        if (state == null || !state.Claimed) return;
        if (WorldboxGame.I.Sects.get(space.SectId)?.isRekt() != false)
        {
            space.Tasks.RemoveTarget(state.Hall);
            if (space.Buildings.TryGet(new LocalObjectId(state.Hall), out var relic))
                relic.GetComponent<SubWorldVisual>().State = SubWorldVisualState.Ruin;
            state.Claimed = false;
            space.SectId = 0;
            state.Worksite = state.WorkDone = 0;
            state.Founder = 0;
            state.Name = null;
        }
        else if (state.Worksite != 0 && state.WorkDone >= WorkPerBuilding) space.CompleteWorksite();
    }

    /// <summary>开采过的天然空间可设驻点，先修旧址。共用选址、通路检查、施工任务和宗门权限。</summary>
    private static bool ContinueBuilding(SubWorldRuntime space, Actor visitor, long local)
    {
        var sect = visitor.GetExtend().sect;
        if (sect == null || !visitor.CanBuildSectBuilding(sect) ||
            !space.Resources.Values.Any(r => r.Region > 0 && r.Harvests > 0)) return false;
        if (space.Outpost?.Claimed != true)
        {
            if (!visitor.CanManageSect(sect)) return false;
            if (space.Outpost == null)
            {
                int entry = space.SpawnPoints.GetRequired(SubWorldSpawnPointNames.Entry);
                int core = space.SpawnPoints.GetRequired(SubWorldSpawnPointNames.Spring);
                var tower = AssetManager.buildings.get($"watch_tower_{Actors.EasternHuman.id}");
                space.Outpost = new SubWorldSettlement { Gate = 0, SpringWakan = 0 };
                if (!TryFindSite(space, tower, entry, core, core, false, out int tile) ||
                    !space.TryPlaceBuilding(tower.id, tile, out var id))
                {
                    space.Outpost = null;
                    return false;
                }
                space.Outpost.Hall = id.Value;
            }
            if (!space.MarkWorksite(space.Outpost.Hall)) return false;
            space.SectId = sect.getID();
            space.Outpost.Claimed = true;
            space.Outpost.Name = sect.name;
            space.Outpost.Founder = visitor.id;
        }
        return space.Outpost?.Worksite > 0 && space.SectId == sect.getID() &&
               space.Tasks.TryStart(ActorTaskPlan.Build, local, space.Outpost.Worksite);
    }
}
