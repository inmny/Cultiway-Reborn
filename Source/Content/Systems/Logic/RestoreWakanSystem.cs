using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using NeoModLoader.api.attributes;
using UnityEngine;

namespace Cultiway.Content.Systems.Logic;

public class RestoreWakanSystem : QuerySystem<Xian, ActorBinder>
{
    public RestoreWakanSystem()
    {
        Filter.AllComponents(ComponentTypes.Get<Xian>());
        Filter.WithoutAnyTags(Tags.Get<TagRecycle>());
    }
    protected override void OnUpdate()
    {
        if (!GeneralSettings.EnableNaturalWakanRestore) return;
        if (Tick.deltaTime <= 0) return;
        for (int month = 0; month < Cultiway.Core.Performance.SimulationTime.Months; month++) SettleMonth();
    }

    /// <summary>每跨过一个日历月界，按本月实际资格结算一次。</summary>
    private void SettleMonth()
    {
        Query.ForEachComponents(([Hotfixable](ref Xian xian, ref ActorBinder binder) =>
        {
            var a = binder.Actor;
            if (a.isRekt()) return;
            var max_wakan = a.stats[BaseStatses.MaxWakan.id] * XianSetting.WakanRestoreLimit;
            if (xian.wakan >= max_wakan) return;
            CultivationSettlementService.AbsorbAmbientWakan(
                a.GetExtend(),
                a.stats[BaseStatses.WakanRegen.id],
                max_wakan);
        }));
    }
}
