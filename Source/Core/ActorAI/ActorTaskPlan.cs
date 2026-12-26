using System;
using System.Collections.Generic;

namespace Cultiway.Core.ActorAI;

/// <summary>任务可以复用的动作。新增动作时由执行器统一处理世界交付。</summary>
internal enum ActorTaskAction : byte { Complete, Claim, Approach, Use, Return, Travel, Interact }

/// <summary>共享动作、是否需要目标和成功后的步骤。</summary>
internal readonly struct ActorTaskRule(ActorTaskAction action, bool needsTarget, int next)
{
    internal readonly ActorTaskAction Action = action;
    internal readonly bool NeedsTarget = needsTarget;
    internal readonly int Next = next;
}

/// <summary>正在解决的需要。中断来源与行动目标相同时，让当前行动完成。</summary>
[Flags]
internal enum TaskNeed : byte { None = 0, Food = 1, Safety = 2 }

/// <summary>固定的任务步骤定义。所有角色共享定义，各自保存当前步骤和等待时间。</summary>
internal sealed class ActorTaskPlan
{
    /// <summary>按稳定标识登记定义，读档和新任务使用同一份步骤。</summary>
    private static readonly Dictionary<string, ActorTaskPlan> definitions = new(StringComparer.Ordinal);

    /// <summary>加载时先验证引用，再发布定义。禁止同名任务覆盖现有进度。</summary>
    internal ActorTaskPlan(string id, double useSeconds, params ActorTaskRule[] steps)
    {
        if (string.IsNullOrWhiteSpace(id) || !(useSeconds >= 0) || double.IsInfinity(useSeconds) || steps.Length == 0)
            throw new ArgumentException(nameof(id));
        foreach (var step in steps)
            if ((uint)step.Next >= steps.Length) throw new ArgumentOutOfRangeException(nameof(steps));
        Id = id;
        UseSeconds = useSeconds;
        rules = steps;
        definitions.Add(id, this);
    }
    /// <summary>动作顺序，可由时长和结束规则不同的任务共用。</summary>
    private readonly ActorTaskRule[] rules;
    /// <summary>任务解决的需要，普通委托默认不阻止求生接管。</summary>
    internal TaskNeed Meets { get; private set; }
    /// <summary>决定紧急需求能否打断当前计划。</summary>
    internal bool Serves(TaskNeed need) => (Meets & need) != 0;
    internal string Id { get; }
    internal double UseSeconds { get; }

    /// <summary>设施值守试点。相同定义在主世界和小世界运行。</summary>
    internal static ActorTaskPlan FacilityVisit { get; } = new("facility_visit", 2,
        new(ActorTaskAction.Claim, true, 1),
        new(ActorTaskAction.Approach, true, 2),
        new(ActorTaskAction.Use, true, 3),
        new(ActorTaskAction.Return, false, 4),
        new(ActorTaskAction.Complete, false, 4));

    /// <summary>共用值守步骤，驻点的一班为十个本地逻辑秒。</summary>
    internal static ActorTaskPlan FacilityDuty { get; } = new("facility_duty", 10, FacilityVisit.rules);

    /// <summary>在目标位置等待后结算一次资源。</summary>
    internal static ActorTaskPlan Gather { get; } = new("gather", 3,
        new(ActorTaskAction.Claim, true, 1),
        new(ActorTaskAction.Approach, true, 2),
        new(ActorTaskAction.Use, true, 3),
        new(ActorTaskAction.Interact, true, 3));

    /// <summary>移动到世界出口，到达后通知世界归还人物。</summary>
    internal static ActorTaskPlan Withdraw { get; } = new("withdraw", 0,
        new(ActorTaskAction.Travel, false, 1),
        new(ActorTaskAction.Complete, false, 1));

    /// <summary>动物去指定格子，停留由下一轮活动的时间决定。</summary>
    internal static ActorTaskPlan Roam { get; } = new("roam", 0, Withdraw.rules);

    /// <summary>前往实际补给点，沿用普通移动的到达和取消回执。</summary>
    internal static ActorTaskPlan Supply { get; } = new("supply", 0, Withdraw.rules) { Meets = TaskNeed.Food };
    /// <summary>紧急撤离不因饥饿原地滞留，抵达后重新评估进食。</summary>
    internal static ActorTaskPlan Evacuate { get; } = new("evacuate", 0, Withdraw.rules) { Meets = TaskNeed.Safety };
    /// <summary>修士到场后停下来运功。</summary>
    internal static ActorTaskPlan PrepareAtSite { get; } = new("prepare_at_site", 4,
        new(ActorTaskAction.Travel, false, 1),
        new(ActorTaskAction.Use, false, 2),
        new(ActorTaskAction.Complete, false, 2));

    /// <summary>弟子到工地后施工，结束时提交进度。</summary>
    internal static ActorTaskPlan Build { get; } = new("build", 8, Gather.rules);

    /// <summary>修士前往灵泉并静修一段时间。</summary>
    internal static ActorTaskPlan Cultivate { get; } = new("cultivate", 12, Gather.rules);

    /// <summary>迁居的弟子走到分给自己的住处。</summary>
    internal static ActorTaskPlan MoveIn { get; } = new("move_in", 0,
        new(ActorTaskAction.Approach, true, 1),
        new(ActorTaskAction.Complete, false, 1));

    /// <summary>读取任务步骤；工作线程使用同一份只读定义。</summary>
    internal ActorTaskRule this[int index] => rules[index];

    /// <summary>按存档中登记的编号寻找已有定义。</summary>
    internal static ActorTaskPlan Find(string id) => id != null && definitions.TryGetValue(id, out var plan) ? plan : null;

    /// <summary>核对存档保存的步骤还存在。</summary>
    internal bool Contains(int index) => (uint)index < (uint)rules.Length;
}
