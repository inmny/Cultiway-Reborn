using System;
using Cultiway.Content.ExternalPotions;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>只在对应魔药或仪式生效时改变原版行为。</summary>
internal static class PatchPotionPowers
{
    /// <summary>不死之印只抵御自然死亡，受击和饥饿仍按原规则结算。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.checkNaturalDeath))]
    private static bool Age(Actor __instance, ref bool __result)
    {
        var p = PotionWorld.Get(__instance);
        if (p == null || !p.Divine && !(p.Active && p.Path == Pathway.Miracle)) return true;
        __result = false;
        return false;
    }

    /// <summary>灭国由原版管理器确认，单次死亡不提前完成仪式。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(KingdomManager), nameof(KingdomManager.removeObject))]
    private static void Removed(Kingdom pKingdom)
    {
        if (!ModClass.I.WorldSaves.Restoring && pKingdom?.data != null) PotionRites.Vanished(pKingdom.id);
    }

    /// <summary>属性重算时应用一次，存档只记录累积值。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.updateStats))]
    private static void Empower(Actor __instance)
    {
        var p = PotionWorld.Get(__instance);
        if (p == null) return;
        var stats = __instance.stats;
        if (p.Path == Pathway.Demon)
            for (int i = 0; i < PotionRites.Stats.Length; i++) stats[PotionRites.Stats[i]] += p.Spoils[i];
        int bonus = p.Pillar ? 30 : p.Divine ? 18 : Math.Max(0, 7 - p.Rank);
        if (bonus == 0) return;
        stats["health"] += 35 * bonus;
        stats["damage"] += 3 * bonus;
    }

    /// <summary>不修改户籍，伪装时仅临时借用名字。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.getName))]
    private static void Alias(Actor __instance, ref string __result)
    {
        var p = PotionWorld.Get(__instance);
        if (p == null || p.Mask <= 0 || p.FormUntil <= PotionWorld.Now) return;
        string name = World.world.units.get(p.Mask)?.data?.name;
        if (!string.IsNullOrEmpty(name)) __result = name;
    }

    /// <summary>影遁阻止直接锁定，兽语安抚动物。范围伤害仍可命中。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BaseSimObject), nameof(BaseSimObject.canAttackTarget))]
    private static void Conceal(BaseSimObject __instance, BaseSimObject pTarget, ref bool __result)
    {
        if (!__result || pTarget?.a == null) return;
        var p = PotionWorld.Get(pTarget.a);
        if (p == null) return;
        if (p.HiddenUntil > PotionWorld.Now || p.Path == Pathway.Miracle && p.First == 9 &&
            __instance.a != null && __instance.a.isAnimal() && pTarget.a.attack_target != __instance)
            __result = false;
    }
}
