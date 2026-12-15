using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Systems.Logic;

/// <summary>低频推进妖兽消化队列与失败记忆衰减。</summary>
public sealed class YaoDigestionSystem : QuerySystem<ActorBinder, YaoDigestion>
{
    private const int ActorsPerBatch = 8;
    private const float Interval = 1f;

    private readonly List<(Actor actor, Entity entity)> batch = new();
    /// <summary>跟随世界时间的批次间隔。</summary>
    private Core.Performance.SimulationPeriod period;
    /// <summary>上次扫描到的位置，轮转到队尾后再从头开始。</summary>
    private int cursor;

    /// <summary>只统计未回收的活动实体。</summary>
    public YaoDigestionSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagUncompleted, TagRecycle>());
    }

    /// <summary>攒够间隔后每批推进有限数量的消化队列。</summary>
    protected override void OnUpdate()
    {
        if (period.ChangedWorld) cursor = 0;
        int batches = period.Take(Tick.deltaTime, Interval);
        for (int i = 0; i < batches; i++) ProcessBatch();
    }

    /// <summary>在一次有界查询后提交到期的结果。</summary>
    private void ProcessBatch()
    {
        batch.Clear();
        int visited = 0;
        Query.ForEachEntity((ref ActorBinder binder, ref YaoDigestion _, Entity entity) =>
        {
            Actor actor = binder.Actor;
            if (actor == null || actor.isRekt()) return;
            if (visited++ < cursor || batch.Count >= ActorsPerBatch) return;
            batch.Add((actor, entity));
        });

        cursor = cursor + ActorsPerBatch < visited ? cursor + ActorsPerBatch : 0;
        foreach ((Actor actor, Entity entity) in batch)
        {
            ActorExtend extend = actor.GetExtend();
            ref YaoDigestion digestion = ref entity.GetComponent<YaoDigestion>();
            ref Yao yao = ref extend.GetCultisys<Yao>();
            YaoDigestionService.Update(extend, ref digestion, ref yao);
        }
    }
}
