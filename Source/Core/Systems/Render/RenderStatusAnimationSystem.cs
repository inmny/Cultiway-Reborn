using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using PixelFx;
using PixelFx.Cultiway;
using UnityEngine;

namespace Cultiway.Core.Systems.Render;

/// <summary>把实际状态交给像素画法，状态移除后当帧停止绘制。</summary>
public sealed class RenderStatusAnimationSystem : QuerySystem<StatusComponent>, IWorldStateClearable
{
    /// <summary>两个视角共用的状态画面。</summary>
    internal static readonly List<SpatialVisualMeshInstance> Meshes = new();
    /// <summary>复用一位持有者的像素画面。</summary>
    private readonly List<PixelDraw> drawing = new();

    /// <summary>跳过尚未启用与已经结束的状态。</summary>
    public RenderStatusAnimationSystem() => Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());

    /// <summary>读取实际持有关系、时长与身体尺度。</summary>
    protected override void OnUpdate()
    {
        Meshes.Clear();
        double now = World.world.getCurWorldTime();
        Query.ForEachEntity((ref StatusComponent status, Entity entity) =>
        {
            StatusSpatialSettings settings = status.Type.SpatialSettings;
            if (settings == null) return;
            float multiplier = entity.TryGetComponent(out StatusAnimationState state) && state.ScaleMultiplier > 0f
                ? state.ScaleMultiplier : 1f;
            Color color = settings.Color;
            if (settings.Form == StatusSpatialForm.Poison)
            {
                float remaining = entity.GetComponent<AliveTimeLimit>().value - entity.GetComponent<AliveTimer>().value;
                color.a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(remaining / .85f));
            }
            if (color.a <= 0f) return;
            string painter = settings.Form switch
            {
                StatusSpatialForm.Reserve => OfficialEffects.StatusReserve,
                StatusSpatialForm.Poison => OfficialEffects.StatusPoison,
                StatusSpatialForm.Freeze => OfficialEffects.StatusFreeze,
                StatusSpatialForm.Bind => OfficialEffects.StatusBind,
                _ => OfficialEffects.StatusGuard
            };
            Color32 tint = color;
            foreach (Entity owner in entity.GetIncomingLinks<StatusRelation>().Entities)
            {
                if (!owner.TryGetComponent(out ActorBinder binder)) continue;
                Actor actor = binder.Actor;
                if (actor == null || !actor.isAlive()) continue;
                Vector3 foot = new(actor.current_position.x, actor.current_position.y, actor.position_height);
                float height = Mathf.Max(5f, actor.getAnimationFrameData()?.size_unit.y ?? 8f) * actor.actor_scale;
                float diameter = height * settings.RadiusRatio * multiplier * 2f;
                if (!SpatialVisualEffects.IsRelevant(foot, Mathf.Max(2f, diameter, height))) continue;

                drawing.Clear();
                var pose = new EffectPose(PixelFxMeshView.Shared(foot), default,
                    new System.Numerics.Vector3(diameter, diameter, height), new Rgba32(tint.r, tint.g, tint.b, tint.a),
                    1f, now, true);
                if (PixelFxPresentation.TryPaint(painter, pose, drawing))
                    PixelFxMeshView.Append(drawing, null, Meshes, actor.current_position, actor);
            }
        });
    }

    /// <summary>世界切换后释放画面和持有者引用。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        drawing.Clear();
        Meshes.Clear();
    }
}
