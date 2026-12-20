using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Systems.Logic;

/// <summary>推进当前世界中正在进行的涅槃过程。</summary>
public sealed class NirvanaSystem : QuerySystem<ActorBinder, Nirvana>
{
    private const int ActorsPerBatch = 4;

    private readonly List<Actor> batch = new();
    /// <summary>跟随世界时间的批次间隔。</summary>
    private Core.Performance.SimulationPeriod period;
    /// <summary>上次扫描到的位置，轮转到队尾后再从头开始。</summary>
    private int cursor;

    /// <summary>只统计未回收的活动实体。</summary>
    public NirvanaSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagUncompleted, TagRecycle>());
    }

    /// <summary>每秒推进有限数量的涅槃过程。</summary>
    protected override void OnUpdate()
    {
        if (period.ChangedWorld) cursor = 0;
        int batches = period.Take(Tick.deltaTime, 1f);
        for (int i = 0; i < batches; i++) ProcessBatch();
    }

    /// <summary>在一次有界查询后提交到期的结果。</summary>
    private void ProcessBatch()
    {
        batch.Clear();
        int visited = 0;
        Query.ForEachEntity((ref ActorBinder binder, ref Nirvana _, Entity entity) =>
        {
            Actor actor = binder.Actor;
            if (actor == null || actor.isRekt() || ModClass.I.SubWorldManager.IsAway(actor)) return;
            if (visited++ < cursor || batch.Count >= ActorsPerBatch) return;
            batch.Add(actor);
        });

        cursor = cursor + ActorsPerBatch < visited ? cursor + ActorsPerBatch : 0;
        foreach (Actor actor in batch)
        {
            ActorExtend extend = actor.GetExtend();
            ref Nirvana nirvana = ref extend.E.GetComponent<Nirvana>();
            YaoNirvanaService.Update(extend, ref nirvana);
        }
    }
}
