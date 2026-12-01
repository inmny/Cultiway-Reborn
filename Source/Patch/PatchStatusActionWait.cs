using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>让状态造成的等待跟随持有状态，和原版自身的等待同时生效。</summary>
internal static class PatchStatusActionWait
{
    /// <summary>原版检查等待之后，按仍有效的状态决定是否继续本帧行动。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.u8_checkUpdateTimers))]
    private static void Check(Actor __instance)
    {
        if (__instance._update_done || !__instance.TryGetExtend(out var owner)) return;
        foreach (StatusRelation relation in owner.E.GetRelations<StatusRelation>())
        {
            if (!StatusService.IsActive(relation.status) || !relation.status.HasComponent<StatusActionWait>()) continue;
            __instance.skipUpdates();
            return;
        }
    }
}
