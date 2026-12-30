using System.Collections.Generic;
using Cultiway.Core.Libraries;
using Cultiway.Abstract;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Progression;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

/// <summary>各体系成功后共用计时、画层、退场和换世界清理。</summary>
public class BreakthroughVisualSystem : QuerySystem<ActorBinder, CultivationBreakthroughState>, IWorldStateClearable
{
    /// <summary>落印贴地，冠印与星火不再把脚下印记带到人物前方。</summary>
    private readonly MapSpriteEffects ground = new(1, ground: true);
    private readonly WorldEffectBatch drawing = new();

    /// <summary>当前镜头分成八列六行，每小区最多一个短印，不为后台人物保留画稿。</summary>
    private const int Columns = 8, Rows = 6;
    private readonly Mark[] marks = new Mark[Columns * Rows];
    private readonly long[] previous = new long[Columns * Rows];
    private long focus;

    /// <summary>只保留画短印的值，不持有人物与场地。</summary>
    private struct Mark
    {
        internal long Owner;
        internal int Priority;
        internal Vector2 Foot;
        internal float Scale, Phase, Rise;
        internal CultivationBreakthroughCue Cue;
        internal BaseCultisysAsset System;
    }

    /// <summary>过滤已经回收的角色与样板。</summary>
    public BreakthroughVisualSystem() => Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());

    /// <summary>换世界时归还画层。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        ground.Clear();
        drawing.Clear();
        System.Array.Clear(marks, 0, marks.Length);
        System.Array.Clear(previous, 0, previous.Length);
    }

    /// <summary>先清掉失效演出，再画仍属于角色当前境界的异象。</summary>
    protected override void OnUpdate()
    {
        var manager = BreakthroughVisualManager.Instance;
        var worlds = ModClass.I.SubWorldManager;
        var camera = World.world.camera;
        long current = worlds.FocusedInstanceId ?? 0;
        if (focus != current) System.Array.Clear(previous, 0, previous.Length);
        focus = current;
        bool draw = manager.Enabled && camera != null && camera.orthographicSize > 0 &&
            MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap();
        Vector2 center = draw ? camera.transform.position : default;
        float height = draw ? camera.orthographicSize * 2 : 1;
        float width = draw ? height * camera.aspect : 1;
        Vector2 offset = draw && focus != 0 ? worlds.EffectOrigin(focus).position : default;
        System.Array.Clear(marks, 0, marks.Length);
        ground.Begin();
        drawing.Begin(PixelWorldCast.WorldEffectRoot(World.world), focus);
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
            worlds.Locate(actor, out var room, out var local);
            double now = room?.Clock.LocalTime ?? World.world.getCurWorldTime();
            long space = room?.InstanceId ?? 0;
            float delta = state.Space == space && state.SampledAt is double last
                ? Mathf.Max(0, (float)(now - last)) : 0;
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
            if (!draw || space != focus || room == null && (!actor.is_visible || actor.isInsideSomething())) return;

            Vector2 foot = room == null ? (Vector2)actor.cur_transform_position :
                offset + new Vector2(local.x, local.y + local.z);
            Vector2 deltaPos = foot - center;
            int x = Mathf.FloorToInt((deltaPos.x / width + .5f) * Columns);
            int y = Mathf.FloorToInt((deltaPos.y / height + .5f) * Rows);
            if ((uint)x >= Columns || (uint)y >= Rows) return;
            int index = x + Columns * y;
            ref var mark = ref marks[index];
            foreach (var cue in cues)
            {
                var system = ProgressionService.GetRegistered(cue.SystemId);
                float progress = Mathf.Clamp01(1 - cue.Remaining / manager.GetDuration(system, cue.Level));
                // 新提交优先，其次保住正在收束的动作。平局按永久编号，避免随遍历顺序闪动。
                int priority = (progress < .16f ? 2 : 0) + (previous[index] == actor.id ? 1 : 0);
                if (mark.System != null && (priority < mark.Priority ||
                    priority == mark.Priority && actor.id >= mark.Owner)) continue;
                mark = new Mark
                {
                    Owner = actor.id, Priority = priority, System = system, Phase = progress,
                    Cue = cue, Foot = foot, Rise = room == null ? actor.cur_transform_position.z : local.z,
                    Scale = Mathf.Max(.08f, actor.actor_scale)
                };
            }
        });
        CommandBuffer.Playback();
        for (int i = 0; i < marks.Length; i++)
        {
            ref var mark = ref marks[i];
            previous[i] = mark.Owner;
            if (mark.System != null)
                BreakthroughDrawing.Draw(ground, drawing, mark.Foot, mark.Scale, mark.System, mark.Cue, mark.Phase, mark.Owner, mark.Rise);
        }
        ground.Publish();
        drawing.Publish();
    }
}
