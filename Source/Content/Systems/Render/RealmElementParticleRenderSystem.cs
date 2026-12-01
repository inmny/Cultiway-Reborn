using System;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Core.Components;
using Cultiway.Content.Visuals;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using NeoModLoader.api.attributes;
using strings;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

public class RealmElementParticleRenderSystem :
    QuerySystem<ActorBinder, RealmVisual, ElementRoot>,
    IWorldStateClearable
{
    private const float ParticleSize = 0.15f;
    private const float ParticleLifetime = 2.0f;
    private const float ParticleSpeed = 0.3f;
    /// <summary>粒子共用世界着色器和原有遮挡顺序。</summary>
    private readonly MapEffectParticles emitter = new(-3, 1024);

    public RealmElementParticleRenderSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());
    }

    void IWorldStateClearable.ClearWorldState() => emitter.Clear();

    [Hotfixable]
    protected override void OnUpdate()
    {
        emitter.Advance();
        bool visible = MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap();
        var manager = RealmVisualManager.Instance;
        if (manager == null || !manager.ParticleEnabled || !visible)
        {
            emitter.Publish(visible);
            return;
        }

        Query.ForEachEntity((ref ActorBinder binder, ref RealmVisual visual, ref ElementRoot elementRoot, Entity entity) =>
        {
            if (!visual.HasDefinition || !visual.has_element_root) return;
            var def = manager.GetDefinition(visual.definition_index);
            if (def == null) return;

            var actor = binder.Actor;
            if (actor == null || !actor.isAlive() || !actor.is_visible) return;

            var baseCount = Mathf.Clamp(def.BaseParticleCount, 0, manager.MaxParticlesPerActor);
            if (baseCount <= 0) return;

            var total = elementRoot.ElementSum();
            if (total <= 0f) total = 1f;

            var scale = Mathf.Max(actor.stats[S.scale], 0.2f);
            var radiusBase = 0.35f * scale * def.ScaleMultiplier;
            var time = Time.time;
            var position = actor.cur_transform_position;
            var emitted = 0;

            float EmitCountFor(float value)
            {
                var count = Mathf.RoundToInt(baseCount * (value / total));
                return Mathf.Clamp(count, 0, baseCount - emitted);
            }

            emitted += EmitElement(ElementIndex.Iron, elementRoot.Iron, EmitCountFor, position, radiusBase, time, scale, manager);
            emitted += EmitElement(ElementIndex.Wood, elementRoot.Wood, EmitCountFor, position, radiusBase, time, scale, manager);
            emitted += EmitElement(ElementIndex.Water, elementRoot.Water, EmitCountFor, position, radiusBase, time, scale, manager);
            emitted += EmitElement(ElementIndex.Fire, elementRoot.Fire, EmitCountFor, position, radiusBase, time, scale, manager);
            emitted += EmitElement(ElementIndex.Earth, elementRoot.Earth, EmitCountFor, position, radiusBase, time, scale, manager);

            if (emitted < baseCount)
            {
                // 若由于四舍五入导致不足，补足到目标数量。
                emitted += EmitElement(ElementIndex.Iron, 1f, _ => baseCount - emitted, position, radiusBase, time, scale, manager);
            }
        });
        emitter.Publish(true);
    }

    private int EmitElement(int elementIndex, float value, Func<float, float> resolver, Vector3 actorPosition, float radiusBase, float time, float scale, RealmVisualManager manager)
    {
        if (value <= 0f) return 0;
        var targetCount = Mathf.RoundToInt(resolver(value));
        if (targetCount <= 0) return 0;

        var color = manager.GetElementColor(elementIndex);

        for (var i = 0; i < targetCount; i++)
        {
            var phase = time * (0.6f + 0.15f * elementIndex) + i;
            var radius = radiusBase * (0.7f + 0.2f * (i % 3));
            var angle = phase;
            var offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
            var particlePosition = actorPosition + offset;

            // 计算粒子速度方向（垂直于半径方向，形成旋转效果）
            var velocity = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0) * ParticleSpeed;

            emitter.Emit(particlePosition, color, ParticleSize * (0.8f + 0.2f * (i % 4)), ParticleLifetime, velocity);
        }

        return targetCount;
    }

}

internal static class ElementRootExtensions
{
    public static float ElementSum(this ElementRoot root)
    {
        return Mathf.Max(root.Iron, 0f)
               + Mathf.Max(root.Wood, 0f)
               + Mathf.Max(root.Water, 0f)
               + Mathf.Max(root.Fire, 0f)
               + Mathf.Max(root.Earth, 0f);
    }
}

