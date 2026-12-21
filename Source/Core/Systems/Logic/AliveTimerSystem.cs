using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Core.Systems.Logic;

public class AliveTimerSystem : QuerySystem<AliveTimer>
{
    public AliveTimerSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagResidentTime>());
    }
    protected override void OnUpdate()
    {
        var dt = Tick.deltaTime;
        // 按原型中的连续列执行，保留每个实体原来的加法和暂停筛选。
        Query.ForEach((timers, entities) =>
        {
            for (int i = 0; i < timers.Length; i++) timers[i].value += dt;
        }).Run();
    }
}