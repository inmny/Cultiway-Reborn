using Cultiway.Const;
using Cultiway.Content;
using Cultiway.Core.Components;
using Friflo.Engine.ECS.Systems;
using NeoModLoader.api.attributes;

namespace Cultiway.Core.Systems.Logic;

public class RestoreHealthSystem : QuerySystem<ActorBinder>
{
    [Hotfixable]
    protected override void OnUpdate()
    {
        if (!GeneralSettings.EnableNaturalHealthRestore) return;
        if (Tick.deltaTime <= 0) return;
        for (int month = 0; month < Cultiway.Core.Performance.SimulationTime.Months; month++) SettleMonth();
    }

    /// <summary>每跨过一个日历月界，按本月实际资格结算一次。</summary>
    private void SettleMonth()
    {
        Query.ForEach([Hotfixable](binders, entities) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                var a = binders[i].Actor;
                if (a.isRekt()) continue;
                a.restoreHealth((int)a.stats[WorldboxGame.BaseStats.HealthRegen.id]);
            }
        }).RunParallel();
    }
}
