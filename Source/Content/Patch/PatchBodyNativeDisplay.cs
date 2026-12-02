using Cultiway.Content.Skills;
using Cultiway.Content.Visuals;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>在原版图片池完成后，提交整身像素动作或同轮被控制的人物姿态。</summary>
internal static class PatchBodyNativeDisplay
{
    /// <summary>身体和持物图片共用一轮姿态寿命，避免持物在身体发布结束时被提前回收。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(QuantumSpriteManager), nameof(QuantumSpriteManager.update))]
    private static void Begin()
    {
        FormNativeSpriteDeformation.BeginFrame();
        if (ActorActions.HasActive && World.world != null) ActorActions.Prune(World.world.getCurWorldTime());
    }

    /// <summary>全部原版图片发布完成后才归还已经结束的网格。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(QuantumSpriteManager), nameof(QuantumSpriteManager.update))]
    private static void End()
    {
        FormNativeSpriteDeformation.EndFrame();
    }

    /// <summary>只遍历本次真正可见的原版人物，图片池换人后不会遗留上一人的姿态。</summary>
    /// <param name="__0">原版人物自己的图片池。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(QuantumSpriteLibrary), "drawUnits")]
    private static void Publish(QuantumSpriteAsset __0)
    {
        ActorManager manager = World.world.units;
        ActorRenderData data = manager.render_data;
        if (!ConstructedAbilityService.HasNativeBodySurfaces) return;
        int count = 0;
        for (int i = 0; i < manager.visible_units.count; i++)
            if (data.has_normal_render[i]) count++;
        if (count == 0) return;
        QuantumSprite[] pictures = __0.group_system.getFastActiveList(count);
        int index = 0;
        for (int i = 0; i < manager.visible_units.count; i++)
        {
            if (!data.has_normal_render[i]) continue;
            SpriteRenderer renderer = pictures[index++].sprite_renderer;
            Actor actor = manager.visible_units.array[i];
            if (renderer.sprite == null || !ConstructedAbilityService.TryGetNativeBodySurface(actor.id, out BodySurfacePose surface))
                continue;
            Color tint = renderer.color;
            tint.a = actor.color.a;
            renderer.color = tint;
            FormNativeSpriteDeformation.SetSurface(renderer, surface,
                ConstructedAbilityService.NativeBodyGround(surface.Foot), false,
                Mathf.Abs(actor.current_scale.y), actor.flip);
        }
    }

    /// <summary>被带动的实际持物沿同一完整表面绘制，不留一件仍直立的旧图片。</summary>
    /// <param name="__0">原版持物图片池。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(QuantumSpriteLibrary), "drawUnitItems")]
    private static void Items(QuantumSpriteAsset __0)
    {
        if (!ConstructedAbilityService.HasNativeBodySurfaces && !ActorActionDisplay.HasItemAngles) return;
        ActorManager manager = World.world.units;
        ActorRenderData data = manager.render_data;
        int count = 0;
        for (int i = 0; i < manager.visible_units.count; i++) if (data.has_item[i]) count++;
        if (count == 0) return;
        QuantumSprite[] pictures = __0.group_system.getFastActiveList(count);
        QuantumSpriteCacheData cache = __0.group_system.getCacheData(count);
        int index = 0;
        for (int i = 0; i < manager.visible_units.count; i++)
        {
            if (!data.has_item[i]) continue;
            int slot = index++;
            SpriteRenderer renderer = pictures[slot].sprite_renderer;
            if (renderer.sprite == null) continue;
            if (ConstructedAbilityService.TryGetNativeBodySurface(manager.visible_units.array[i].id, out BodySurfacePose surface))
            {
                FormNativeSpriteDeformation.SetSurface(renderer, surface,
                    ConstructedAbilityService.NativeBodyGround(surface.Foot), true,
                    Mathf.Abs(data.item_scale[i].y), false);
                continue;
            }
            float itemAngle = ActorActionDisplay.ItemAngle(i);
            if (itemAngle == 0f) continue;
            Vector3 angles = data.rotations[i];
            angles.z += itemAngle;
            cache.rotations[slot] = angles;
            pictures[slot].m_transform.eulerAngles = angles;
        }
    }
}
