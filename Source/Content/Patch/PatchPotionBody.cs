using ai;
using Cultiway.Content.ExternalPotions;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>原版换身会紧接着移除旧身体。生成幽灵等单纯复制行为不会触发移交。</summary>
internal static class PatchPotionBody
{
    /// <summary>只记录同一帧、同一次原版复制的两个编号，换图时清空。</summary>
    internal static (long from, long to, int frame) Pending;

    /// <summary>承运人报废可以跳过原版死亡计数。只有车船确实离场且还握有运单时才卸下原件。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.die))]
    private static void Discarded(Actor __instance, bool pCountDeath)
    {
        if (pCountDeath || __instance.data == null || __instance.isAlive() || ModClass.I.WorldSaves.Restoring) return;
        if (PotionWorld.Book.Packs.TryGetValue(__instance.id, out var bag) && bag.Count == 1 && bag[0].Origin > 0)
            PotionSources.Death(__instance);
    }

    /// <summary>原版完成复制时，新身体已经有独立编号。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ActorTool), nameof(ActorTool.copyUnitToOtherUnit))]
    private static void Copied(Actor __0, Actor __1)
    {
        Pending = __0?.data != null && __1?.data != null ? (__0.id, __1.id, Time.frameCount) : default;
    }

    /// <summary>只在原版确认移除旧身时移动魔药记录，不触发死亡掉落。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(ActionLibrary), nameof(ActionLibrary.removeUnit))]
    private static void Replaced(Actor __0)
    {
        var pair = Pending;
        Pending = default;
        if (__0?.data == null || pair.from != __0.id || pair.frame != Time.frameCount ||
            ModClass.I.WorldSaves.Restoring) return;
        var next = World.world.units.get(pair.to);
        if (next == null || !next.isAlive() || !PotionWorld.Book.ReplaceBody(pair.from, pair.to)) return;
        PotionSources.Forget(pair.from);
        PotionWorld.Track(pair.to);
        next.setStatsDirty();
    }
}
