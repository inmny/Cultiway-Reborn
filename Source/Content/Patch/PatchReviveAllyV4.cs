using Cultiway.Content.Combat.SkillV4;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>让回生读取原版死亡与回收结果，原版照常处理死亡。</summary>
internal static class PatchReviveAllyV4
{
    /// <summary>在原版移除归属和装备前留存将死的人物资料。</summary>
    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), nameof(Actor.die))]
    private static void Capture(Actor __instance, bool pDestroy, AttackType pType, bool pCountDeath,
        out ReviveAllyV4.Fallen __state) =>
        __state = !pDestroy && pCountDeath ? ReviveAllyV4.Capture(__instance, pType) : null;

    /// <summary>只在原版确实已把人物标为死亡后留下记录。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.die))]
    private static void Confirm(Actor __instance, ReviveAllyV4.Fallen __state)
    {
        if (__state != null && !__instance.isAlive()) ReviveAllyV4.Remember(__state);
    }

    /// <summary>原版清理会移除人物资料，先记住编号供清理结束后使用。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.Dispose))]
    private static void BeforeDispose(Actor __instance, out long __state) =>
        __state = __instance.data?.id ?? -1;

    /// <summary>清理成功后开放该人物的复活位置。</summary>
    [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(Actor), nameof(Actor.Dispose))]
    private static void AfterDispose(long __state)
    {
        if (__state > 0) ReviveAllyV4.Release(__state);
    }

    /// <summary>随原版人口更新清除超时的死亡资料。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.update))]
    private static void Prune() => ReviveAllyV4.Prune();

    /// <summary>清空地图时丢弃上一个世界的死亡位置。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    private static void Clear() => ReviveAllyV4.Clear();
}
