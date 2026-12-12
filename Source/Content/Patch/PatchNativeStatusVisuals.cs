using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Utils.Extension;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>将已登记画法的原版状态接到共用状态通知。</summary>
internal static class PatchNativeStatusVisuals
{
    /// <summary>原版完成挂载及互斥处理后，读取仍然有效的真实状态。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BaseSimObject), "addNewStatusEffect")]
    private static void Applied(BaseSimObject __instance, StatusAsset pStatusAsset)
    {
        if (__instance is not Actor target ||
            pStatusAsset.GetExtend<StatusAssetExtend>().SpatialSettings is not { } settings ||
            !target.getStatusesDict().TryGetValue(pStatusAsset.id, out Status status) || status.is_finished) return;
        var receipt = new StatusReceipt(target, default, pStatusAsset.id, (float)status.getRemainingTime());
        StatusService.PublishVisual(new StatusVisualChange(receipt, settings, StatusVisualPhase.Applied, Native: status));
    }

    /// <summary>只为首次结束保留解除前的实际剩余时间。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Status), nameof(Status.finish))]
    private static void BeforeFinish(Status __instance, out bool? __state) =>
        __state = !__instance.is_finished && __instance.asset?.GetExtend<StatusAssetExtend>().SpatialSettings != null
            ? __instance.getRemainingTime() > .02 : null;

    /// <summary>原版已结束后统一交给跟身绘制退场。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Status), nameof(Status.finish))]
    private static void Removed(Status __instance, bool? __state)
    {
        // 清世界时原版会先释放人物数据再结束状态，此时已没有可跟随的退场位置。
        if (!__state.HasValue || !__instance.is_finished || __instance.sim_object is not Actor target || target.data == null ||
            __instance.asset?.GetExtend<StatusAssetExtend>().SpatialSettings is not { } settings) return;
        var receipt = new StatusReceipt(target, default, __instance.asset.id, 0f, 1);
        StatusService.PublishVisual(new StatusVisualChange(receipt, settings, StatusVisualPhase.Removed,
            Native: __instance, Early: __state.Value));
    }
}
