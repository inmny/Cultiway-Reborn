using Cultiway.Abstract;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

/// <summary>读取已提交的大境界突破，用同一个进度播放并回收异象。</summary>
public class BreakthroughVisualSystem : QuerySystem<ActorBinder, XianBreakthroughState>, IWorldStateClearable
{
    /// <summary>突破异象共用一层地图画稿。</summary>
    private readonly MapSpriteEffects drawing = new(-2);

    /// <summary>过滤已经回收的角色与样板。</summary>
    public BreakthroughVisualSystem() => Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());

    /// <summary>换世界时归还画层。</summary>
    void IWorldStateClearable.ClearWorldState() => drawing.Clear();

    /// <summary>即使镜头离开或玩家关闭特效，突破也沿原有时钟走完。</summary>
    protected override void OnUpdate()
    {
        var manager = BreakthroughVisualManager.Instance;
        bool draw = manager.Enabled && MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap();
        float delta = Tick.deltaTime > 0f ? Tick.deltaTime : Time.deltaTime;
        drawing.Begin();
        Query.ForEachEntity((ref ActorBinder binder, ref XianBreakthroughState state, Entity entity) =>
        {
            Actor actor = binder.Actor;
            state.visual_timer -= delta;
            if (state.visual_timer <= 0f || actor == null || !actor.isAlive())
            {
                CommandBuffer.RemoveComponent<XianBreakthroughState>(entity.Id);
                return;
            }
            if (!draw || !actor.is_visible || actor.isInsideSomething()) return;

            var def = manager.GetDefinition(state.visual_level);
            if (def != null) BreakthroughDrawing.Draw(drawing, actor, def, state);
        });
        CommandBuffer.Playback();
        drawing.Publish();
    }
}
