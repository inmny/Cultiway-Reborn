using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core.Components;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Cultiway.Content.Visuals;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Systems.Logic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using NeoModLoader.api.attributes;
using UnityEngine;
using strings;

namespace Cultiway.Content.Systems.Render;

public class CloudRenderSystem : QuerySystem<ActorBinder, Xian>, IWorldStateClearable
{
    private const float BaseBottomOpaqueSpan = 6f;

    private readonly Dictionary<Sprite, float> _fly_visual_scale_cache = new();
    /// <summary>飞行云朵与御剑素材共用世界覆盖层。</summary>
    private readonly MapSpriteEffects drawing = new(0);

    /// <summary>一次位移只画一道风迹，载具使用实际器身中心，其他飞行使用人物脚点。</summary>
    internal readonly struct Wake(long actor, Vector3 anchor, Vector2 direction, float size, float fade, bool cloud)
    {
        internal readonly long ActorId = actor;
        internal readonly Vector3 Anchor = anchor;
        internal readonly Vector2 Direction = direction;
        internal readonly Vector2 Tail = (Vector2)anchor - direction * size;
        internal readonly float Span = size, Fade = fade;
        internal readonly bool Cloud = cloud;
    }

    /// <summary>只保存本帧提交的画笔参数，不保留人物引用。</summary>
    internal static readonly List<Wake> Wakes = new();

    void IWorldStateClearable.ClearWorldState()
    {
        Wakes.Clear();
        drawing.Clear();
    }

    /// <summary>用相同的身体挂点绘制远行和战斗载体。移动尾流由真实位移驱动。</summary>
    [Hotfixable]
    protected override void OnUpdate()
    {
        drawing.Begin();
        Wakes.Clear();
        if (MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap())
        {
            double now = World.world.getCurWorldTime();
            foreach (var trip in TravelFlightSystem.Travellers)
            {
                Actor actor = trip.Person;
                if (actor?.data?.id != trip.Id || !actor.isAlive() || !actor.TryReadExtend(out var owner) ||
                    !EffectAnchor.Person(trip.Id).Project(0, default, out var foot)) continue;
                float fade = 1 - Mathf.SmoothStep(0, 1, (float)(now - trip.MovedAt) / .22f);
                var vehicles = owner.E.GetRelations<ArtifactVehicleRelation>();
                if (vehicles.Length > 0)
                {
                    var item = vehicles[0].artifact;
                    if (fade > 0 && !item.IsNull && ArtifactAppearanceRenderer.TryGetSpatialPose(item, out var pose))
                    {
                        float size = item.GetComponent<ArtifactManifestation>().world_size;
                        Wakes.Add(new Wake(trip.Id, pose.Position, trip.Forward, Mathf.Clamp(size, 1, 4), fade, true));
                    }
                    continue;
                }
                if (!owner.TryGetComponent(out Xian xian)) continue;
                float scale = GetFlyVisualScale(actor);
                bool cloud = !actor.hasWeapon() || xian.CurrLevel >= XianSetting.CloudFlyLevel;
                DrawSupport(actor, foot, scale, cloud, false);
                if (fade > 0)
                    Wakes.Add(new Wake(trip.Id, new Vector3(foot.x, foot.y - actor.position_height,
                        actor.position_height), trip.Forward, scale * 16, fade, cloud));
            }
            Query.ForEachEntity([Hotfixable](ref ActorBinder binder, ref Xian _, Entity e) =>
            {
                var actor = binder.Actor;
                if (actor?.data == null || !Combat.CombatFlight.Direction(actor, out var facing) ||
                    !EffectAnchor.Person(actor.id).Project(0, default, out var foot)) return;
                float scale = GetFlyVisualScale(actor);
                bool cloud = !actor.hasWeapon();
                DrawSupport(actor, foot, scale, cloud, true);
                if (facing != Vector2.zero) Wakes.Add(new Wake(actor.id, foot, facing, scale * 16, 1, cloud));
            });
            foreach (var wake in Wakes) DrawWake(wake, (float)(now % 4096d));
        }
        drawing.Publish();
    }

    /// <summary>战斗与远行共用脚下的云或真实兵器。</summary>
    private void DrawSupport(Actor actor, Vector2 foot, float scale, bool cloud, bool battle)
    {
        if (cloud)
        {
            drawing.Stamp(CultivationInk.Cloud, foot - Vector2.up * (scale * 1.45f), 14f * scale,
                new Color(.85f, .95f, 1f, .98f));
            return;
        }
        Sprite weapon = ItemRendering.getItemMainSpriteFrame(actor.getWeaponAsset());
        if (weapon == null) return;
        bool horizontal = weapon.rect.width >= weapon.rect.height;
        bool flip = horizontal ? actor.flip : !actor.flip;
        int side = flip ? -1 : 1;
        float offset = horizontal ? .5f * weapon.rect.width - weapon.pivot.x :
            .5f * weapon.rect.height - weapon.pivot.y;
        foot.x += offset * scale * side;
        drawing.Add(weapon, foot, battle ? scale * 1.7f : scale, Color.white, flip, horizontal ? 0f : 90f * side);
    }

    /// <summary>方向跟随水平行程，高度只参与屏幕投影。</summary>
    private void DrawWake(in Wake wake, float time)
    {
        float phase = time * 2.4f + (wake.ActorId & 31) * .51f;
        float angle = Mathf.Atan2(wake.Direction.y, wake.Direction.x) * Mathf.Rad2Deg;
        for (int i = 2; i >= 0; i--)
        {
            float drift = Mathf.Repeat(phase * .45f + i / 3f, 1f);
            Vector2 at = Vector2.Lerp(wake.Anchor, wake.Tail, .25f + .75f * drift);
            at.y += wake.Anchor.z - wake.Span * (.1f + drift * .125f);
            float width = wake.Span * (wake.Cloud ? .3f + drift * .15f : .275f - drift * .1125f);
            Color tint = new(.64f, .89f, 1f, wake.Fade * (1f - drift) * (wake.Cloud ? .63f : .85f));
            drawing.Stamp(wake.Cloud ? CultivationInk.Cloud : CultivationInk.Stream, at, width, tint,
                wake.Cloud ? 0f : angle - 9f);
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
