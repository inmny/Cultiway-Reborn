using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core.Components;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Cultiway.Content.Visuals;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using NeoModLoader.api.attributes;
using strings;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

public class CloudRenderSystem : QuerySystem<ActorBinder, Xian>, IWorldStateClearable
{
    private const float BaseBottomOpaqueSpan = 6f;

    private readonly Dictionary<Sprite, float> _fly_visual_scale_cache = new();
    /// <summary>飞行云朵与御剑素材共用世界覆盖层。</summary>
    private readonly MapSpriteEffects drawing = new(0);
    private readonly Sprite cloudSprite = SpriteTextureLoader.getSprite("cultiway/special_effects/clouds/simple_cloud");

    void IWorldStateClearable.ClearWorldState() => drawing.Clear();

    [Hotfixable]
    protected override void OnUpdate()
    {
        drawing.Begin();
        if (!MapBox.isRenderMiniMap())
            Query.ForEachEntity([Hotfixable](ref ActorBinder actor_binder, ref Xian xian, Entity e) =>
            {
                Actor a = actor_binder.Actor;
                if (a == null || !a.isAlive()) return;
                if (!a.is_visible || !a.data.hasFlag(ContentActorDataKeys.IsFlying_flag)) return;
                float scale = GetFlyVisualScale(a);
                Vector3 position = a.cur_transform_position;
                if (a.GetExtend().GetCultisys<Xian>().CurrLevel >= XianSetting.CloudFlyLevel || !a.hasWeapon())
                {
                    drawing.Add(cloudSprite, position, scale, Color.white, a.flip);
                    return;
                }

                Sprite weapon = ItemRendering.getItemMainSpriteFrame(a.getWeaponAsset());
                if (weapon == null) return;
                bool horizontal = weapon.rect.width >= weapon.rect.height;
                bool flip = horizontal ? a.flip : !a.flip;
                int side = flip ? -1 : 1;
                float offset = horizontal ? .5f * weapon.rect.width - weapon.pivot.x :
                    .5f * weapon.rect.height - weapon.pivot.y;
                position.x += offset * scale * side;
                drawing.Add(weapon, position, scale, Color.white, flip, horizontal ? 0f : 90f * side);
            });

        drawing.Publish();
    }

    /// <summary>
    /// 根据单位第一帧底部两行非透明像素跨度调整飞行载具大小；跨度为 6 像素时保持原大小。
    /// </summary>
    private float GetFlyVisualScale(Actor actor)
    {
        Sprite sprite = GetFirstActorSprite(actor);
        float texture_scale = 1f;
        if (sprite != null)
        {
            if (!_fly_visual_scale_cache.TryGetValue(sprite, out texture_scale))
            {
                int bottom_span = SpritePixelUtils.MeasureBottomOpaqueSpan(sprite);
                texture_scale = bottom_span > BaseBottomOpaqueSpan ? bottom_span / BaseBottomOpaqueSpan : 1f;
                _fly_visual_scale_cache[sprite] = texture_scale;
            }
        }

        return actor.stats[S.scale] * texture_scale;
    }

    /// <summary>
    /// 取当前单位贴图的第一帧，优先使用飞行时固定显示的 idle 第一帧。
    /// </summary>
    private static Sprite GetFirstActorSprite(Actor actor)
    {
        if (actor == null) return null;

        if (actor.asset.has_override_sprite)
        {
            return actor.calculateMainSprite();
        }

        actor.checkAnimationContainer();
        var frames = actor.animation_container?.idle?.frames;
        if (frames is { Length: > 0 }) return frames[0];

        return actor.calculateMainSprite();
    }
}
