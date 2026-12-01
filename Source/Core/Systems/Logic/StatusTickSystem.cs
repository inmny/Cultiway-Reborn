using System.Collections.Generic;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Core.Systems.Logic;

public class StatusTickSystem : QuerySystem<StatusComponent, StatusTickState>
{
    private readonly List<PendingTick> _pendingTicks = new();

    public StatusTickSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());
    }

    protected override void OnUpdate()
    {
        _pendingTicks.Clear();
        var deltaTime = Tick.deltaTime;
        Query.ForEachEntity(((ref StatusComponent status, ref StatusTickState tickState, Entity entity) =>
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
                for (int i = 0; i < dueTicks; i++)
                {
                    _pendingTicks.Add(new PendingTick(entity, settings.Action, interval));
                }
            }
        }));

        for (int i = 0; i < _pendingTicks.Count; i++)
        {
            PendingTick tick = _pendingTicks[i];
            if (StatusService.IsPresent(tick.Entity) &&
                tick.Entity.GetIncomingLinks<StatusRelation>().Count != 0)
            {
                tick.Action(tick.Entity, tick.Interval);
            }
        }
    }

    private readonly struct PendingTick(Entity entity, StatusTickAction action, float interval)
    {
        public Entity Entity { get; } = entity;
        public StatusTickAction Action { get; } = action;
        public float Interval { get; } = interval;
    }
}
