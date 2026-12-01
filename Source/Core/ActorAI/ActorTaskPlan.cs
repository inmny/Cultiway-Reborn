namespace Cultiway.Core.ActorAI;

/// <summary>任务可以复用的动作。新增动作时由执行器统一处理世界交付。</summary>
internal enum ActorTaskAction : byte { Complete, Claim, Approach, Use, Return }

/// <summary>共享动作、是否需要目标和成功后的步骤。</summary>
internal readonly struct ActorTaskRule(ActorTaskAction action, bool needsTarget, int next)
{
    internal readonly ActorTaskAction Action = action;
    internal readonly bool NeedsTarget = needsTarget;
    internal readonly int Next = next;
}

/// <summary>固定的任务步骤定义。所有角色共享定义，各自保存当前步骤和等待时间。</summary>
internal sealed class ActorTaskPlan(string id, double useSeconds, params ActorTaskRule[] steps)
{
    internal string Id { get; } = id;
    internal double UseSeconds { get; } = useSeconds;

    /// <summary>设施值守试点。相同定义在主世界和小世界运行。</summary>
    internal static ActorTaskPlan FacilityVisit { get; } = new("facility_visit", 2,
        new(ActorTaskAction.Claim, true, 1),
        new(ActorTaskAction.Approach, true, 2),
        new(ActorTaskAction.Use, true, 3),
        new(ActorTaskAction.Return, false, 4),
        new(ActorTaskAction.Complete, false, 4));

    /// <summary>读取任务步骤；工作线程使用同一份只读定义。</summary>
    internal ActorTaskRule this[int index] => steps[index];

    /// <summary>按存档中登记的编号寻找已有定义。</summary>
    internal static ActorTaskPlan Find(string id) => id == FacilityVisit.Id ? FacilityVisit : null;

    /// <summary>核对存档保存的步骤还存在。</summary>
    internal bool Contains(int index) => (uint)index < (uint)steps.Length;
}
