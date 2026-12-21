using System.Collections.Generic;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Core.Systems.Logic;

/// <summary>已由在场人物的独立时钟推进，退出该空间时交回主图。仅标记运行中的状态。</summary>
internal struct TagResidentTime : ITag;

public class StatusTickSystem : QuerySystem<StatusComponent, StatusTickState>
{
    private readonly List<PendingTick> _pendingTicks = new();

    public StatusTickSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle, TagResidentTime>());
    }

    protected override void OnUpdate()
    {
        _pendingTicks.Clear();
        var deltaTime = Tick.deltaTime;
        Query.ForEachEntity(((ref StatusComponent status, ref StatusTickState tickState, Entity entity) =>
        {
            Schedule(entity, ref status, ref tickState, deltaTime, _pendingTicks);
        }));

        Confirm(_pendingTicks);
    }

    private static void Schedule(Entity entity, ref StatusComponent status, ref StatusTickState tickState,
        float deltaTime, List<PendingTick> pending)
    {
        var settings = status.Type.TickSettings;
        if (!settings.enabled || settings.Action == null) return;

        var interval = Mathf.Max(settings.interval, 0.05f);
        float activeTime = deltaTime;
        if (entity.TryGetComponent(out AliveTimeLimit timeLimit))
        {
            float age = entity.GetComponent<AliveTimer>().value;
            if (age >= timeLimit.value)
            {
                // 只补结算到期之前已经跨过的完整周期。恰好到期的一跳沿用旧规则跳过。
                activeTime = Mathf.Max(0f, deltaTime + timeLimit.value - age - .00001f);
                if (activeTime <= 0f) return;
            }
        }
        tickState.Timer += activeTime;
        if (tickState.Timer >= interval)
        {
            int dueTicks = Mathf.FloorToInt(tickState.Timer / interval);
            tickState.Timer -= dueTicks * interval;
            pending.Add(new PendingTick(entity, settings.Action, interval, dueTicks));
        }
    }

    private static void Confirm(List<PendingTick> pending)
    {
        for (int i = 0; i < pending.Count; i++)
        {
            PendingTick tick = pending[i];
            // 只存一次排期。前一跳可能已经解除或转移状态，每一跳仍复验实际归属。
            for (int due = 0; due < tick.Count; due++)
            {
                if (!StatusService.IsPresent(tick.Entity) ||
                    tick.Entity.GetIncomingLinks<StatusRelation>().Count == 0) break;
                tick.Action(tick.Entity, tick.Interval);
            }
        }
    }

    /// <summary>收集后再触发，防止伤害、死亡及净化修改正在枚举的关系列表。</summary>
    internal sealed class ResidentTicks
    {
        private readonly List<PendingTick> pending = new();
        private readonly List<(Entity Owner, Entity Status)> expired = new();

        internal void Advance(Entity owner, float seconds)
        {
            foreach (var link in owner.GetRelations<StatusRelation>())
            {
                var status = link.status;
                if (!StatusService.IsPresent(status) || status.GetIncomingLinks<StatusRelation>().Count != 1) continue;
                if (!status.Tags.Has<TagResidentTime>()) status.AddTag<TagResidentTime>();
                ref var age = ref status.GetComponent<AliveTimer>();
                age.value += seconds;
                if (status.HasComponent<StatusTickState>())
                    Schedule(status, ref status.GetComponent<StatusComponent>(), ref status.GetComponent<StatusTickState>(), seconds, pending);
                if (!status.Tags.Has<TagSuspendAliveTimeLimit>() && status.TryGetComponent(out AliveTimeLimit limit) && age.value >= limit.value)
                    expired.Add((owner, status));
            }
        }

        internal void Flush()
        {
            try
            {
                Confirm(pending);
                foreach (var (owner, status) in expired)
                    if (!StatusService.IsActive(status)) StatusService.Remove(owner, status, StatusChangeKind.Expired);
            }
            finally
            {
                pending.Clear();
                expired.Clear();
            }
        }
    }

    /// <summary>进出世界只改变时钟归属。计时余量、触发数与施加来源保留在原实体。</summary>
    internal static void SetResident(Entity owner, bool away)
    {
        foreach (var link in owner.GetRelations<StatusRelation>())
        {
            var status = link.status;
            if (status.IsNull) continue;
            if (away && status.GetIncomingLinks<StatusRelation>().Count == 1) status.AddTag<TagResidentTime>();
            else status.RemoveTag<TagResidentTime>();
        }
    }

    private readonly struct PendingTick(Entity entity, StatusTickAction action, float interval, int count)
    {
        public Entity Entity { get; } = entity;
        public StatusTickAction Action { get; } = action;
        public int Count { get; } = count;
        public float Interval { get; } = interval;
    }
}
