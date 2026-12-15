using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using NeoModLoader.api.attributes;
using UnityEngine;

namespace Cultiway.Content.Systems.Logic;

/// <summary>妖兽每月按世界环境自然恢复妖力。</summary>
public class RestoreYaoPowerSystem : QuerySystem<Yao, ActorBinder>
{

    /// <summary>只统计未回收的活动实体。</summary>
    public RestoreYaoPowerSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagUncompleted, TagRecycle>());
    }

    /// <summary>按月恢复到上限的一定比例，暂停世界时不恢复。</summary>
    [Hotfixable]
    protected override void OnUpdate()
    {
        if (Tick.deltaTime <= 0) return;
        for (int month = 0; month < Cultiway.Core.Performance.SimulationTime.Months; month++) SettleMonth();
    }

    /// <summary>每跨过一个日历月界，按本月实际资格结算一次。</summary>
    private void SettleMonth()
    {
        Query.ForEachComponents(([Hotfixable](ref Yao yao, ref ActorBinder binder) =>
        {
            Actor actor = binder.Actor;
            if (actor == null || actor.isRekt()) return;
            ActorExtend extend = actor.GetExtend();
            Semantics.OrganMaterial.Regrow(extend);
            float maximum = actor.stats[BaseStatses.MaxYaoPower.id] * YaoSetting.YaoPowerRestoreLimit;
            if (yao.yao_power >= maximum) return;

            float regen = actor.stats[BaseStatses.YaoPowerRegen.id];
            YaoResourceService.Gain(extend, ref yao, regen);
        }));
    }
}
