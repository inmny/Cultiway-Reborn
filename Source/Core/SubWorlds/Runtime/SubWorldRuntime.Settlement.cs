using System;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds.Objects;
using Friflo.Engine.ECS;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>本地施工、当值和灵泉工作共用同一个任务执行器。</summary>
internal sealed partial class SubWorldRuntime
{
    /// <summary>泉边工作位置独立于建筑编号。</summary>
    internal const int SpringWork = -2;
    /// <summary>灵泉的最大储量。</summary>
    private const float SpringCapacity = 120;
    /// <summary>通过通用修炼入口吸收灵气。</summary>
    internal Func<Actor, float, float> CultivateAtSpring { get; set; }
    /// <summary>最近一次过门的本地秒数，供裂隙波纹使用。</summary>
    internal double GateRippleAt { get; set; } = double.NegativeInfinity;

    /// <summary>成员入门后自动成为可轮值的人。</summary>
    internal void EnrollDuty(long local)
    {
        if (DutyRoster.TryAdd(local, Clock.LocalTime)) nextDutyCheck = 0;
    }

    /// <summary>门台是宗门的固定岗位。</summary>
    internal void OpenGateDuty()
    {
        if (DutyPosts.Add(Settlement.Gate)) nextDutyCheck = 0;
    }

    /// <summary>登记工地并切换到该建筑的施工画面。</summary>
    internal bool MarkWorksite(int building)
    {
        if (Settlement.Worksite != 0 || !Buildings.TryGet(new LocalObjectId(building), out Entity entity))
            return false;
        Settlement.Worksite = building;
        Settlement.WorkDone = 0;
        entity.GetComponent<SubWorldVisual>().State = SubWorldVisualState.Construction;
        return true;
    }

    /// <summary>完工后原地换回建成画面，保留原占地和建筑编号。</summary>
    internal void CompleteWorksite()
    {
        if (Buildings.TryGet(new LocalObjectId(Settlement.Worksite), out Entity entity))
            entity.GetComponent<SubWorldVisual>().State = SubWorldVisualState.Default;
        Settlement.Worksite = 0;
        Settlement.WorkDone = 0;
    }

    /// <summary>同一份等待和占位结束后，按目标提交本次成果。</summary>
    private bool FinishUse(long actor, long target)
    {
        if (Settlement == null) return GatherResource(actor, target);
        if (!TryGetActor(actor, out Entity entity) ||
            World.world.units.get(entity.GetComponent<SubWorldActor>().SourceActorId) is not Actor source ||
            !source.isAlive() || !AllowsMember(source)) return false;
        if (target == Settlement.Worksite && Tasks.IsRunning(actor, ActorTaskPlan.Build))
        {
            Settlement.WorkDone++;
            return true;
        }
        if (target != SpringWork || !Tasks.IsRunning(actor, ActorTaskPlan.Cultivate)) return false;
        float amount = CultivateAtSpring?.Invoke(source, Math.Min(15f, Settlement.SpringWakan)) ?? 0;
        Settlement.SpringWakan = Math.Max(0, Settlement.SpringWakan - amount);
        return amount > 0;
    }

    /// <summary>只在洞天自身的时间前进时补给灵泉。</summary>
    private void RechargeSpring()
    {
        Settlement.SpringWakan = Math.Min(SpringCapacity, Settlement.SpringWakan + Clock.Profile.fixed_step * 0.7f);
    }
}
