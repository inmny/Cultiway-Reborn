using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.CreatureCompositions.Visuals;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals;
using Cultiway.Core.Visuals.ActorActions;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>在原版完成主体动画和着色后合入器官，覆盖普通批量绘制及受击等单独绘制。</summary>
public static class PatchCreatureAppearance
{
    /// <summary>只读取已经存在的完整身体，不在绘制过程中创建或改写游戏状态。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), "checkSpriteToRender")]
    private static void Compose(Actor __instance, ref Sprite __result)
    {
        __result = ComposeActor(__instance, __result, null);
    }

    /// <summary>普通单位使用准备好的图片数组，合成必须在原版并行准备结束后回到主线程执行。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.calculateVisibleActors))]
    private static void ComposeVisible(ActorManager __instance)
    {
        ActorRenderData data = __instance.render_data;
        int count = __instance.visible_units.count;
        bool moving = ActorActions.HasMain, reacting = ActorActions.HasReactions;
        double now = moving || reacting ? World.world.getCurWorldTime() : 0d;
        bool sampling = ActorProjection.Sampling;
        ActorActionDisplay.Begin(count);
        for (int i = 0; i < count; i++)
        {
            Actor actor = __instance.visible_units.array[i];
            if (ActionSimulation.PresentPinnedNative(actor.id, data, i)) continue;
            if (!data.has_normal_render[i]) continue;
            ActorAction action = null;
            ActorReactionPose reaction = default;
            if (moving) ActorActions.TryRead(actor, now, out action);
            bool hasReaction = reacting && ActorActions.TrySampleReaction(actor, now, out reaction);
            if (action != null || hasReaction || actor.has_attack_target)
                ActorActionDisplay.Apply(actor, data, i, action, now, hasReaction ? reaction : null);
            data.main_sprite_colored[i] = ComposeActor(actor,
                data.main_sprite_colored[i], data.main_sprites[i]);
            // 灵植走单位批次，单独跟随树木的远景过渡。仅调整画面，保留单位自身大小。
            if (actor.asset == Actors.Plant)
            {
                float zoom = World.world.quality_changer.getTweenBuildingsValue();
                data.scales[i].x *= zoom;
                data.scales[i].y *= zoom;
            }
            if (sampling) ActorProjection.Observe(actor, data, i);
        }
        MountedArt.Main(__instance);
    }

    /// <summary>装备及器官共用最终合成入口，不在绘制中创建身体或改变穿戴。</summary>
    /// <param name="owner">实际人物。</param><param name="body">着色后的原版图片。</param>
    /// <param name="nativeFrame">对应的自然动画帧。</param>
    private static Sprite ComposeActor(Actor owner, Sprite body, Sprite nativeFrame)
    {
        Sprite pinned = ActionSimulation.PinnedNativeSprite(owner.id);
        if (pinned != null) return pinned;
        if (body == null) return body;
        if (ExternalPotions.PotionForms.Render(owner) is { } form) return form;
        if ((owner.asset == Actors.Plant || owner.asset == Actors.GhostFire) &&
            UI.CreationInspection.WorldFrame(owner, body) is { } frame) return frame;
        nativeFrame ??= owner.calculateMainSprite();
        // 原版整身画布直接取完整的外观，装备与器官按自然帧的层次合成。
        return CreatureAppearanceService.ComposeActorFrame(owner, body, nativeFrame)?.Sprite ?? body;
    }
}
