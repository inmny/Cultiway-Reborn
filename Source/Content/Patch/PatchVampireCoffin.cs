using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>只在封棺时替换角色贴图并暂停饥饿消耗。</summary>
internal static class PatchVampireCoffin
{
    /// <summary>棺材直接替换主体，避免角色和棺材叠在一起。</summary>
    /// <param name="__instance">当前绘制的角色。</param>
    /// <param name="__result">本帧主体贴图。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.calculateMainSprite))]
    private static bool DrawCoffin(Actor __instance, ref Sprite __result)
    {
        if (!VampireSunlight.IsSealed(__instance) || ReferenceEquals(VampireSunlight.CoffinSprite, null)) return true;
        __result = VampireSunlight.CoffinSprite;
        return false;
    }

    /// <summary>棺眠时停止消耗食物，避免在长纪元中被饥饿反复惊醒。</summary>
    /// <param name="__instance">需要结算饥饿的角色。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.updateNutritionDecay))]
    private static bool ConsumeFood(Actor __instance) => !VampireSunlight.IsSealed(__instance);
}
