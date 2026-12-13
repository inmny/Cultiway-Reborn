using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>让统计页能显示没有对应召唤神力的物种。</summary>
internal static class PatchUnitSpeciesTooltip
{
    /// <summary>在物种提示数据里附上原始物种，供没有召唤神力时使用。</summary>
    /// <param name="__instance">统计页查询的物种。</param>
    /// <param name="__result">原版生成的提示数据。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(ActorAsset), nameof(ActorAsset.getTooltip))]
    private static void AttachSpecies(ActorAsset __instance, TooltipData __result)
        => __result.actor_asset ??= __instance;

    /// <summary>已解锁的物种没有说明时显示空说明，保留原版的解锁条件提示。</summary>
    /// <param name="__instance">正在查询说明的物种。</param>
    /// <param name="__result">要显示的说明文字。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(ActorAsset), nameof(ActorAsset.getLocalizedDescription))]
    private static bool SkipMissingSpeciesDescription(ActorAsset __instance, ref string __result)
    {
        if (!__instance.isAvailable() || !string.IsNullOrEmpty(__instance.getDescriptionID())) return true;

        __result = string.Empty;
        return false;
    }

    /// <summary>没有召唤神力时，直接用物种本身填充同一个原版提示框。</summary>
    /// <param name="__instance">提供物种提示框填充方法的原版库。</param>
    /// <param name="pTooltip">正在显示的提示框。</param>
    /// <param name="pData">统计页传入的提示数据。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(TooltipLibrary), nameof(TooltipLibrary.showUnitSpecies))]
    private static bool ShowSpeciesWithoutPower(TooltipLibrary __instance, Tooltip pTooltip, TooltipData pData)
    {
        if (pData.power != null) return true;
        if (pData.actor_asset is { } species)
        {
            __instance.showUnitGeneric(pTooltip, pData, species.id, pShowStatsOverview: true, pShowStats: false);
            __instance.checkDebugSpeciesRows(pTooltip, pData, species.id);
        }
        return false;
    }
}
