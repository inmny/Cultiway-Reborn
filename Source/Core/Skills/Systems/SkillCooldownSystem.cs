using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Core.Skills.Systems;

/// <summary>按模拟时间推进所有角色的通用技能冷却。</summary>
public sealed class SkillCooldownSystem : QuerySystem<SkillCooldownRuntime>
{
    /// <summary>忽略预制体、失活和待回收实体。</summary>
    public SkillCooldownSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());
    }

    /// <summary>在原数组中递减非零冷却，不产生每帧分配或结构变更。</summary>
    protected override void OnUpdate()
    {
        float deltaTime = Tick.deltaTime;
        Query.ForEachEntity((ref SkillCooldownRuntime runtime, Entity entity) =>
        {
            // 挂起角色由所在地按独立时钟推进，主图不能再扣一次。
            if (entity.TryGetComponent(out ActorBinder binder) && ModClass.I.SubWorldManager?.IsAway(binder.Actor) == true) return;
            runtime.Advance(deltaTime);
        });
    }
}
