using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Persistence;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>只给藏影施术者的原版整身、影子和持物提供当前一帧的显示变化。</summary>
internal static class PatchVeilSelfNativeDisplay
{
    /// <summary>在原版组装人物图片前调整临时绘制数据，之后各帧仍由原版重建。</summary>
    /// <param name="__instance">当前世界的人物表和本帧绘制资料。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.calculateVisibleActors))]
    private static void Tint(ActorManager __instance)
    {
        if (!VeilSelfPresentation.Any) return;
        ActorRenderData data = __instance.render_data;
        var visible = __instance.visible_units;
        for (int index = 0; index < visible.count; index++)
        {
            var view = VeilSelfPresentation.Find(visible.array[index]);
            if (view == null || view.Opacity >= 1f) continue;
            float opacity = view.Opacity;
            if (opacity <= 0f) data.has_normal_render[index] = false;
            else
            {
                Color original = data.colors[index];
                Color tint = Color.Lerp(new Color(.37f, .27f, .41f), original, opacity);
                tint.a = original.a * opacity;
                data.colors[index] = tint;
                data.scales[index].y *= Mathf.Lerp(.76f, 1f, opacity);
            }
            data.item_scale[index] *= opacity;
            data.shadow_scales[index] *= opacity;
            if (opacity <= .05f)
            {
                data.has_item[index] = false;
                data.shadows[index] = false;
            }
        }
    }

    /// <summary>整身已经隐没时，略过该人物原版持续灯光的绘制。</summary>
    /// <param name="pActor">当前被原版检查灯光的人物。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(QuantumSpriteLibrary), "checkUnitLight")]
    private static bool ShowLight(Actor pActor) =>
        VeilSelfPresentation.Find(pActor) is not { Opacity: < .15f };

    /// <summary>人物状态接回后，只续上藏影自己的画面。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldSaveCoordinator), nameof(WorldSaveCoordinator.FinishLoad))]
    private static void Restore() => VeilSelfPresentation.Restore();

    /// <summary>世界清理前关闭专属画层及原版人物的画面处理。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(WorldSaveCoordinator), nameof(WorldSaveCoordinator.ClearWorldState))]
    private static void Clear() => VeilSelfPresentation.Clear();
}
