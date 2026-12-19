using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>让状态造成的等待跟随持有状态，和原版自身的等待同时生效。</summary>
internal static class PatchStatusActionWait
{
    /// <summary>缓存查询本身，实体数量由仓库实时取得，存档恢复和多状态叠加自动生效。</summary>
    private static ArchetypeQuery waiting;
    /// <summary>首次进入及切换实体仓库时重建一次查询。</summary>
    private static EntityStore store;

    /// <summary>地图交还实体仓库前断开最后的查询引用。</summary>
    internal static void Clear()
    {
        store = null;
        waiting = null;
    }

    /// <summary>原版检查等待之后，按仍有效的状态决定是否继续本帧行动。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.u8_checkUpdateTimers))]
    private static void Check(Actor __instance)
    {
        if (__instance._update_done) return;
        var current = ModClass.I?.W;
        if (current == null) return;
        if (!ReferenceEquals(store, current))
        {
            store = current;
            waiting = store.Query<StatusActionWait>().WithDisabled();
        }
        if (waiting.Count == 0 || !__instance.TryGetExtend(out var owner)) return;
        foreach (StatusRelation relation in owner.E.GetRelations<StatusRelation>())
        {
            if (relation.status.IsNull || !relation.status.HasComponent<StatusActionWait>() || !StatusService.IsActive(relation.status)) continue;
            __instance.skipUpdates();
            return;
        }
    }
}
