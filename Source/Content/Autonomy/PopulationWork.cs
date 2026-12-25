using System;
using Cultiway.Content.Crafting;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Autonomy;

/// <summary>决策精度。战斗、实际交接和期限中的工作始终按个人推进。</summary>
internal enum DecisionDetail { Individual, Scheduled, Group }

/// <summary>在原版职业清点时顺带统计可用劳力。各档互斥，同一个人只占一个名额。</summary>
internal struct LabourGroup
{
    /// <summary>正在处理需要即时响应的事务。</summary>
    internal int Individual;
    /// <summary>有个人计划，按事件唤醒。</summary>
    internal int Scheduled;
    /// <summary>普通劳力按村庄统一规划。</summary>
    internal int Group;
    /// <summary>仍由原版执行的人口总数。</summary>
    internal readonly int Total => Individual + Scheduled + Group;

    /// <summary>在工作分配、升档和汇总时用同一判定。</summary>
    internal static DecisionDetail Detail(Actor actor, bool personal)
    {
        if (Core.Coordination.CoordinatedActivityService.Main.Occupied(actor.id) || PopulationRegister.Visiting(actor) || SelectedUnit.isSelected(actor) || MoveCamera.isCameraFollowingUnit(actor) ||
            actor.is_visible || actor.under_forces || actor.current_tile?.isOnFire() == true || actor.has_attack_target || actor.isStarving() || actor.isKing() || actor.isCityLeader() ||
            actor.isWarrior() || MainWorldActorTasks.Instance.Owns(actor) || SupplyOrders.Assigned(actor.id) ||
            ControllableUnit.isControllingUnit(actor) || ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _))
            return DecisionDetail.Individual;
        if (actor.isCarryingResources()) return DecisionDetail.Scheduled;
        if (!personal) return DecisionDetail.Group;
        return CraftSessionService.HasActiveCraft(actor) ? DecisionDetail.Individual : DecisionDetail.Scheduled;
    }

    /// <summary>统计时只计入确属本地空间的劳动者。</summary>
    internal void Add(Actor actor)
    {
        var level = Detail(actor, false);
        if (level == DecisionDetail.Individual) Individual++;
        else if (level == DecisionDetail.Scheduled) Scheduled++;
        else Group++;
    }

    /// <summary>每批未完成的缺项只建议一个采集名额。给农事和原有职业保留多数劳力。</summary>
    internal readonly int Gatherers(int requests, int current)
    {
        int available = Group;
        int additional = Math.Min(requests, available / 8);
        return Math.Min(Total, Math.Max(current, additional));
    }
}
