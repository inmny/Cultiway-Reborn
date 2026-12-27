using Cultiway.Const;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Systems.Logic;

/// <summary>净灵开关只控制净灵，浊气随同一批地块独立流动。</summary>
public sealed class WakanSpreadSystem : BaseSystem
{
    protected override void OnUpdateGroup()
    {
        if (Tick.deltaTime <= 0 || MapGenerator._tilesMap != null || !WorldWakanService.IsInitialized) return;
        double end = Core.Performance.SimulationTime.Now;
        double days = Core.WorldCalendar.Interval(end - Tick.deltaTime, Tick.deltaTime).Days;
        WorldWakanService.DiffuseDays(days, GeneralSettings.EnableWakanSpread);
    }
}
