using Cultiway.Core.Visuals.WorldEffects;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>灵根雨仍由原版雨滴完成运动和落地；共用画层接管它的画面。</summary>
internal static class PatchElementRootRainDrawing
{
    /// <summary>在原版装好本次雨滴后隐藏它的旧画面。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Drop), "launchStraight")]
    private static void HideOldDrawing(DropAsset pAsset, SpriteRenderer ____sprite_renderer)
    {
        if (pAsset == WorldboxGame.Drops.ElementRootRain && PixelWorldBatch.SupportedShader() != null)
            ____sprite_renderer.forceRenderingOff = true;
    }

    /// <summary>归还给原版时恢复渲染，让同一物件可以继续担当其他雨滴。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Drop), nameof(Drop.makeInactive))]
    private static void RestoreOtherDrops(DropAsset ____asset, SpriteRenderer ____sprite_renderer)
    {
        if (____asset == WorldboxGame.Drops.ElementRootRain)
            ____sprite_renderer.forceRenderingOff = false;
    }
}
