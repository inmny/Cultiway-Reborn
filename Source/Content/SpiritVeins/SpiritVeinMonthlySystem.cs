using Cultiway.Core.Performance;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.SpiritVeins;

/// <summary>按经过的世界月份推进灵脉恢复、供灵、衰弱和污染。</summary>
internal sealed class SpiritVeinMonthlySystem : BaseSystem
{
    protected override void OnUpdateGroup()
    {
        SpiritVeinManager manager = WorldboxGame.I?.SpiritVeins;
        manager?.UpdateRerouteTask();
        if (manager?.IsReady != true || Tick.deltaTime <= 0f) return;
        if (SimulationTime.Months > 0) manager.Wonders.Refresh();
        for (int month = 0; month < SimulationTime.Months; month++)
        {
            manager.Wonders.UpdateMonth();
            manager.UpdateMonth();
        }
        if (SimulationTime.Months > 0 || FortuneWorld.Current.Heaven.Stock.Capacity == 0)
            FortuneWorld.Current.Advance(manager);
        OpportunityWorld.Current.AdvanceSigns();
        if (OpportunityWorld.Current.Skies.Count>0)
            OpportunityWorld.Current.AdvanceSky(OpportunityWorld.SkyTime);
    }
}
