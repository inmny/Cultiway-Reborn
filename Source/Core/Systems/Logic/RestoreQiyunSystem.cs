using Cultiway.Const;
using Cultiway.Core.Components;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Core.Systems.Logic;

public class RestoreQiyunSystem : QuerySystem<Qiyun>
{
    protected override void OnUpdate()
    {
        if (Tick.deltaTime <= 0) return;
        for (int month = 0; month < Cultiway.Core.Performance.SimulationTime.Months; month++) SettleMonth();
    }

    /// <summary>每跨过一个日历月界，按本月实际资格结算一次。</summary>
    private void SettleMonth()
    {
        Query.ForEach((qiyuns, entities) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                ref var q = ref qiyuns[i];
                q.Value = Mathf.Min(q.Value + q.MaxValue / 12, q.MaxValue);
            }
        }).RunParallel();
    }
}