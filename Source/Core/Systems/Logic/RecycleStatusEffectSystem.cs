using System.Collections.Generic;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Core.Systems.Logic;

/// <summary>实体删除前回报仍在持有的状态。提前解除已断开关系，不会重复回报。</summary>
public class RecycleStatusEffectSystem : QuerySystem<StatusComponent>
{
    /// <summary>离开实体查询后再通知，允许接收者处理后续作用。</summary>
    private readonly List<(Entity Owner, Entity Status)> pending = new();

    /// <summary>只处理真正进入回收的状态实例。</summary>
    public RecycleStatusEffectSystem()
    {
        Filter.WithoutAllTags(Tags.Get<TagPrefab>());
        Filter.AllTags(Tags.Get<TagRecycle>());
    }

    /// <summary>收集尚未解除的持有关系，逐份核对人物并通知结束。</summary>
    protected override void OnUpdate()
    {
        pending.Clear();
        Query.ForEachEntity((ref StatusComponent status, Entity entity) =>
        {
            foreach (var owner in entity.GetIncomingLinks<StatusRelation>().Entities)
                pending.Add((owner, entity));
        });

        foreach (var (owner, status) in pending)
            StatusService.Remove(owner, status);
    }
}
