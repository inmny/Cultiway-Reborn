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
    /// <summary>驻地守军在本地失守才会损失阵防，攻方需派有权限的成员实际修复。</summary>
    private static void Assault(SubWorldRuntime space, Actor attacker, Actor defender, UnityEngine.Vector3 foot, float amount)
    {
        if (space.Outpost is not { Claimed:true } post || space.Layer == null ||
            defender.GetExtend().sect?.getID() != space.SectId || attacker.GetExtend().sect is not { } rival ||
            rival.getID() == space.SectId || !space.TryGetUseTile(post.Hall, out int tile) ||
            (foot - space.GetTileCenter(tile)).sqrMagnitude > 100) return;
        space.Layer.Fortification = UnityEngine.Mathf.Max(0, space.Layer.Fortification - amount / defender.getMaxHealth());
        if (space.Layer.Fortification > .001f) return;
        space.Layer.Defeats++;
        Vacate(space);
        space.Layer.Contender = rival.getID();
    }

    private static void Vacate(SubWorldRuntime space)
    {
        var state = space.Outpost;
        space.Tasks.RemoveTarget(state.Hall);
        if (space.Buildings.TryGet(new LocalObjectId(state.Hall), out var relic))
            relic.GetComponent<SubWorldVisual>().State = SubWorldVisualState.Ruin;
        state.Claimed = false;
        space.SectId = 0;
        state.Worksite = state.WorkDone = 0;
        state.Founder = 0;
        state.Name = null;
    }

    /// <summary>失去归属时保留旧址。施工只在本地交互完成后推进。</summary>
    private static void CheckOutpost(SubWorldRuntime space)
    {
        var state = space.Outpost;
        if (state == null || !state.Claimed) return;
        if (WorldboxGame.I.Sects.get(space.SectId)?.isRekt() != false)
        {
            Vacate(space);
        }
        else if (state.Worksite != 0 && state.WorkDone >= WorkPerBuilding)
        {
            space.CompleteWorksite();
            if (space.Layer == null) return;
            if (space.Layer.Fortification <= .001f) space.Layer.Captures++;
            space.Layer.Contender = null;
            space.Layer.Fortification = 1;
        }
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
            if (space.Layer?.Contender is { } contender && contender != sect.getID() &&
                ModClass.I.SubWorldManager.GetVisitors(space).Any(p => p.Actor.isAlive() &&
                    p.Actor.GetExtend().sect?.getID() == contender)) return false;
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
