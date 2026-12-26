using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Systems.Logic;

/// <summary>
/// 每月为合格士兵掷骰觉醒为骑士。
/// 资格：职业∈{士兵,领袖,国王}、种族白名单含 Knight、未觉醒、非修仙。
/// 注意：NewCultisys 会 AddComponent，属结构性变更，不能在 query 循环内执行——
/// 先在循环内收集候选，循环外统一授予。
/// </summary>
public sealed class KnightAcquisitionSystem : QuerySystem<ActorBinder>
{
    private static readonly List<Actor> _candidates = new();

    public KnightAcquisitionSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagRecycle>());
    }

    protected override void OnUpdate()
    {
        if (Tick.deltaTime <= 0) return;
        for (int month = 0; month < Cultiway.Core.Performance.SimulationTime.Months; month++) SettleMonth();
    }

    /// <summary>每跨过一个日历月界，按本月实际资格结算一次。</summary>
    private void SettleMonth()
    {
        _candidates.Clear();
        Query.ForEachComponents(([Hotfixable](ref ActorBinder binder) =>
        {
            var actor = binder.Actor;
            if (actor.isRekt()) return;
            if (!(actor.is_profession_warrior || actor.is_profession_leader || actor.is_profession_king)) return;

            var ae = actor.GetExtend();
            // 与修仙互斥；已是骑士则跳过
            if (ae.HasCultisys<Xian>() || ae.HasCultisys<Knight>()) return;
            // 种族白名单（仅人/兽人/矮人/精灵）
            if (!Cultisyses.GetAvailableCultisysIds(ae).Contains(nameof(Cultisyses.Knight))) return;
            float chance = KnightSetting.AcquisitionChancePerMonth;
            if (Society.Order.Supports(actor) && KingdomPolicies.KingdomPolicyService.Has(actor.city,
                KingdomPolicies.KingdomPolicyCard.ArmyOrganization)) chance *= 1.5f;
            if (!Fortune.Chance(ae, FortuneUse.Study, chance)) return;

            _candidates.Add(actor);
        }));

        // 结构性变更必须在 query 循环外执行
        for (int i = 0; i < _candidates.Count; i++)
        {
            var ae = _candidates[i].GetExtend();
            ae.NewCultisys(Cultisyses.Knight);
            ModClass.I.WorldRecord.CheckAndLogFirstLevelup(Cultisyses.Knight.id, ae, ref ae.GetCultisys<Knight>());
        }
        _candidates.Clear();
    }
}

