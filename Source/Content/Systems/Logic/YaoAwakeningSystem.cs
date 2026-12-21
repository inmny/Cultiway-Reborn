using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Systems.Logic;

/// <summary>按稳定批处理推进凡兽启灵积累，并提交满足条件的启灵。</summary>
public sealed class YaoAwakeningSystem : QuerySystem<YaoAwakeningPotential, ActorBinder>
{
    private const int CandidatesPerBatch = 8;

    private readonly List<Entity> expired = new();
    private readonly List<(Actor Actor, Entity Entity)> awakeningCandidates = new();
    /// <summary>跟随世界时间的批次间隔。</summary>
    private Core.Performance.SimulationPeriod period;
    /// <summary>下批从上批之后继续，避免永远只处理查询开头的八只动物。</summary>
    private int scanOffset;

    /// <summary>只统计未回收的活动实体。</summary>
    public YaoAwakeningSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagUncompleted, TagRecycle>());
    }

    /// <summary>先收集要移除的积累与满足条件的候选，查询结束后再提交结构变化。</summary>
    protected override void OnUpdate()
    {
        if (period.ChangedWorld) scanOffset = 0;
        int batches = period.Take(Tick.deltaTime, YaoSetting.AwakeningEvaluationInterval);
        for (int i = 0; i < batches; i++) ProcessBatch();
    }

    /// <summary>在一次有界查询后提交到期的结果。</summary>
    private void ProcessBatch()
    {
        expired.Clear();
        awakeningCandidates.Clear();
        int processed = 0;
        int visited = 0;

        Query.ForEachEntity((ref YaoAwakeningPotential potential, ref ActorBinder binder, Entity entity) =>
        {
            if (visited++ < scanOffset || processed >= CandidatesPerBatch) return;
            processed++;

            Actor actor = binder.Actor;
            if (actor == null || actor.isRekt() || actor.id != binder.ID)
            {
                expired.Add(entity);
                return;
            }

            // 同一编号重新显化时，上一批的绑定可能已经退场，禁止在查询中补建扩展。
            if (!actor.TryGetExtend(out var owner) || owner.E != entity) return;
            if (ModClass.I.SubWorldManager?.IsAway(actor) == true) return;
            YaoAwakeningService.AccrueExposure(owner, ref potential);

            if (YaoAwakeningService.MeetsAwakeningThresholds(owner, ref potential))
                awakeningCandidates.Add((actor, entity));
        });

        scanOffset = scanOffset + processed >= visited ? 0 : scanOffset + processed;

        foreach (Entity entity in expired)
        {
            entity.RemoveComponent<YaoAwakeningPotential>();
        }

        int awakened = 0;
        foreach (var (actor, entity) in awakeningCandidates)
        {
            if (awakened >= 2) break;
            if (actor.isAlive() && actor.TryGetExtend(out var owner) && owner.E == entity &&
                YaoAwakeningService.TryAwaken(owner)) awakened++;
        }
    }
}
