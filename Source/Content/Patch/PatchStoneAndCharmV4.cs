using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Visuals;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>把两种短时状态接到原版战斗、四代出手和原版人物绘制。</summary>
internal static class PatchStoneAndCharmV4
{
    /// <summary>当前世界已制作的石像帧，保留原版精灵的轮廓和支点。</summary>
    private static readonly Dictionary<Sprite, Sprite> stoneFrames = new();

    /// <summary>普攻与战术选敌共用的入口。保留原有的伤害资格，再检查本招限制。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BaseSimObject), nameof(BaseSimObject.canAttackTarget))]
    private static void LimitTarget(BaseSimObject __instance, BaseSimObject pTarget, ref bool __result)
    {
        if (__result && __instance is Actor actor)
            __result = !StoneAndCharmV4.IsPetrified(actor) && !StoneAndCharmV4.BlocksAttack(actor, pTarget);
    }

    /// <summary>在模组实际收取动作代价前，拦住已被限制的直接攻击。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(ActorExtend), nameof(ActorExtend.TryToAttack))]
    private static bool LimitAttack(ActorExtend __instance, BaseSimObject target, ref bool __result)
    {
        Actor actor = __instance.Base;
        if (!StoneAndCharmV4.IsPetrified(actor) && !StoneAndCharmV4.BlocksAttack(actor, target)) return true;
        __result = false;
        return false;
    }

    /// <summary>按石化状态的实际剩余时间限制技能栏及自主施法。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ActiveAbilityService), nameof(ActiveAbilityService.IsSilenced))]
    private static void LimitAbility(in SkillCasterContext context, ref bool __result)
    {
        __result |= StoneAndCharmV4.IsPetrified(context.Owner.Base) || StoneAndCharmV4.IsPetrified(context.Carrier.Base);
    }

    /// <summary>点人的敌对法术也沿用魅惑期间的目标限制。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(SkillTargetRelationResolver), nameof(SkillTargetRelationResolver.IsHostile))]
    private static void LimitHostileSpell(BaseSimObject source, BaseSimObject target, ref bool __result)
    {
        if (__result && source is Actor actor && StoneAndCharmV4.BlocksAttack(actor, target)) __result = false;
    }

    /// <summary>石化前已开始蓄势的四代法术，到了出手点仍须让施术者能行动。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldSpellCast), "Cultiway.Core.Skills.Spells.ISpellWorldParts.CanRelease")]
    private static void LimitRelease(WorldSpellCast __instance, ref bool __result)
    {
        if (__result && (StoneAndCharmV4.IsPetrified(__instance.Caster) ||
            StoneAndCharmV4.BlocksAttack(__instance.Caster, __instance.Order.Object))) __result = false;
    }

    /// <summary>主动清除回收者的本招状态，复活或原版对象池可正常接回人物。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.clearManagers))]
    private static void ForgetActor(Actor __instance) => StoneAndCharmV4.Forget(__instance);

    /// <summary>到期和净化都经原版回收状态。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BaseSimObject), nameof(BaseSimObject.removeFinishedStatusEffect))]
    private static void ReleaseCharm(BaseSimObject __instance, Status pStatusData)
    {
        if (__instance is Actor actor && pStatusData.asset.id == StoneAndCharmV4.CharmId)
            StoneAndCharmV4.FinishCharm(actor, pStatusData);
    }

    /// <summary>人物与原版绘图池卸载时同步移除法术关系和石像帧。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    private static void ForgetWorld()
    {
        StoneAndCharmV4.ClearWorld();
        foreach (Sprite frame in stoneFrames.Values)
        {
            Object.Destroy(frame.texture);
            Object.Destroy(frame);
        }
        stoneFrames.Clear();
    }

    /// <summary>在已有的人物画面提交结束后使用石像颜色。</summary>
    [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(QuantumSpriteLibrary), "drawUnits")]
    private static void PaintBodies(QuantumSpriteAsset __0) => PaintVisible(__0, heldItem: false);

    /// <summary>保留原持物的轮廓，并和人物一起显示为石质。</summary>
    [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(QuantumSpriteLibrary), "drawUnitItems")]
    private static void PaintItems(QuantumSpriteAsset __0) => PaintVisible(__0, heldItem: true);

    /// <summary>沿用原版的出图顺序，并同步图片缓存，下一轮原版可以自行换回。</summary>
    private static void PaintVisible(QuantumSpriteAsset asset, bool heldItem)
    {
        ActorManager manager = World.world.units;
        ActorRenderData data = manager.render_data;
        int visible = manager.visible_units.count;
        bool[] flags = heldItem ? data.has_item : data.has_normal_render;
        int count = 0;
        for (int index = 0; index < visible; index++)
            if (flags[index]) count++;
        if (count == 0) return;

        QuantumSprite[] pictures = asset.group_system.getFastActiveList(count);
        QuantumSpriteCacheData cache = asset.group_system.getCacheData(count);
        int slot = 0;
        for (int index = 0; index < visible; index++)
        {
            if (!flags[index]) continue;
            SpriteRenderer renderer = pictures[slot].sprite_renderer;
            if (renderer.sprite != null && StoneAndCharmV4.IsPetrified(manager.visible_units.array[index]))
            {
                Sprite stone = StoneFrame(heldItem ? data.item_sprites[index] : data.main_sprite_colored[index]);
                if (stone != null)
                {
                    renderer.sprite = stone;
                    cache.sprites[slot] = stone;
                }
                else if (!heldItem)
                {
                    Color tint = new(.57f, .56f, .53f, renderer.color.a);
                    renderer.color = tint;
                    cache.colors[slot] = tint;
                }
            }
            slot++;
        }
    }

    /// <summary>以原图的明暗制作石材亮暗面，透明部分与原图一致。</summary>
    private static Sprite StoneFrame(Sprite source)
    {
        if (source == null || source.packed && source.packingMode == SpritePackingMode.Tight) return null;
        if (stoneFrames.TryGetValue(source, out Sprite stone)) return stone;

        Rect rect = source.textureRect;
        int width = Mathf.RoundToInt(rect.width);
        int height = Mathf.RoundToInt(rect.height);
        Color32[] pixels = SpatialSpriteMesh.ReadPixels(source, width, height);
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 pixel = pixels[i];
            if (pixel.a == 0) continue;
            int light = (pixel.r * 54 + pixel.g * 183 + pixel.b * 19) / 256;
            light = light < 52 ? 34 + light / 3 : 72 + (light / 20) * 10;
            pixels[i] = new Color32((byte)(light + 6), (byte)(light + 4), (byte)light, pixel.a);
        }

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Vector2 pivot = source.pivot - source.textureRectOffset;
        stone = Sprite.Create(texture, new Rect(0, 0, width, height),
            new Vector2(pivot.x / width, pivot.y / height), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        stoneFrames.Add(source, stone);
        return stone;
    }
}
