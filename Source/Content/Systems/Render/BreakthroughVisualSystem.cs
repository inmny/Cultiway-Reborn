using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals;
using Cultiway.Core.Components;
using Cultiway.Core.Progression;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

/// <summary>各体系成功后共用计时、画层、退场和换世界清理。</summary>
public class BreakthroughVisualSystem : QuerySystem<ActorBinder, CultivationBreakthroughState>, IWorldStateClearable
{
    /// <summary>突破异象共用一层地图画稿。</summary>
    private readonly MapSpriteEffects drawing = new(-2);

    /// <summary>过滤已经回收的角色与样板。</summary>
    public BreakthroughVisualSystem() => Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());

    /// <summary>换世界时归还画层。</summary>
    void IWorldStateClearable.ClearWorldState() => drawing.Clear();

    /// <summary>先清掉失效演出，再画仍属于角色当前境界的异象。</summary>
    protected override void OnUpdate()
    {
        var manager = BreakthroughVisualManager.Instance;
        bool draw = manager.Enabled && MapBox.isRenderGameplay();
        var worlds = ModClass.I.SubWorldManager;
        drawing.Begin();
        Query.ForEachEntity((ref ActorBinder binder, ref CultivationBreakthroughState state, Entity entity) =>
        {
            Actor actor = binder.Actor;
            List<CultivationBreakthroughCue> cues = state.Cues;
            if (actor == null || !actor.isAlive() || cues == null)
            {
                CommandBuffer.RemoveComponent<CultivationBreakthroughState>(entity.Id);
                return;
            }

            // 只扣本人所在场地经过的时间，读档和跨界的第一拍重新对时。
            worlds.Locate(actor, out var room, out _);
            double now = room?.Clock.LocalTime ?? World.world.getCurWorldTime();
            long space = room?.InstanceId ?? 0;
            float delta = state.Space == space && state.SampledAt is double previous
                ? Mathf.Max(0, (float)(now - previous)) : 0;
            state.Space = space;
            state.SampledAt = now;
            for (int i = cues.Count - 1; i >= 0; i--)
            {
                var cue = cues[i];
                cue.Remaining -= delta;
                var system = ProgressionService.GetRegistered(cue.SystemId);
                if (cue.Remaining <= 0f || system == null || system.GetCurrentLevel(binder.AE) != cue.Level)
                    cues.RemoveAt(i);
                else cues[i] = cue;
            }
            if (cues.Count == 0)
            {
                CommandBuffer.RemoveComponent<CultivationBreakthroughState>(entity.Id);
                return;
            }
            if (!draw || !actor.is_visible || actor.isInsideSomething() || room != null) return;

            float spacing = Mathf.Max(1.15f, actor.actor_scale * 7f);
            for (int i = 0; i < cues.Count; i++)
            {
                var cue = cues[i];
                var system = ProgressionService.GetRegistered(cue.SystemId);
                float offset = (i - (cues.Count - 1) * .5f) * spacing;
                float progress = Mathf.Clamp01(1f - cue.Remaining / manager.GetDuration(system, cue.Level));
                var xian = manager.GetXianDefinition(system, cue.Level);
                bool attached = RealmDisplayRenderSystem.Carries(actor.id, cue.SystemId) ||
                    OpportunityWorld.Current.HasFigure(actor.id, cue.SystemId);
                if (xian != null) BreakthroughDrawing.Draw(drawing, actor, xian, progress, cue.Seed, offset, attached);
                else CultivationBreakthroughDrawing.Draw(drawing, actor, entity, system, cue, progress, offset, attached);
            }
        });
        CommandBuffer.Playback();
        drawing.Publish();
    }
}
