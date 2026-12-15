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

    void IWorldStateClearable.ClearWorldState() => drawing.Clear();

    [Hotfixable]
    protected override void OnUpdate()
    {
        drawing.Begin();
        if (MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap())
        {
            float time = (float)(World.world.getCurWorldTime() % 4096d);
            Query.ForEachEntity([Hotfixable](ref ActorBinder actor_binder, ref Xian xian, Entity e) =>
            {
                Actor a = actor_binder.Actor;
                if (a == null || !a.isAlive()) return;
                if (!a.is_visible || a.isInsideSomething()) return;
                bool battle = Combat.CombatFlight.Active(a);
                if (!battle && !a.data.hasFlag(ContentActorDataKeys.IsFlying_flag)) return;
                float scale = GetFlyVisualScale(a);
                Vector2 position = a.cur_transform_position;
                float sideDirection = a.flip ? 1f : -1f;
                float phase = time * 2.4f + (a.data.id & 31) * .51f;
                bool ridingCloud = !a.hasWeapon() || !battle && xian.CurrLevel >= XianSetting.CloudFlyLevel;
                DrawWake(position, scale, phase, sideDirection, ridingCloud);
                if (ridingCloud)
                {
                    drawing.Stamp(CultivationInk.Cloud, position - Vector2.up * (scale * 1.45f), 14f * scale,
                        new Color(.85f, .95f, 1f, .98f));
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
                drawing.Add(weapon, position, battle ? scale * 1.7f : scale, Color.white, flip, horizontal ? 0f : 90f * side);
            });
        }

        drawing.Publish();
    }

    /// <summary>脚下的云尾逐股散开，御剑则只沿剑身留下细光。</summary>
    private void DrawWake(Vector2 position, float scale, float phase, float side, bool cloud)
    {
        for (int i = 2; i >= 0; i--)
        {
            float drift = Mathf.Repeat(phase * .45f + i / 3f, 1f);
            Vector2 offset = new(side * scale * (4f + 12f * drift), -scale * (1.6f + drift * 2f));
            float width = scale * (cloud ? 4.8f + drift * 2.4f : 4.4f - drift * 1.8f);
            Color tint = new(.64f, .89f, 1f, (1f - drift) * (cloud ? .63f : .85f));
            drawing.Stamp(cloud ? CultivationInk.Cloud : CultivationInk.Stream, position + offset, width, tint,
                cloud ? 0f : side * 9f);
        }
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
