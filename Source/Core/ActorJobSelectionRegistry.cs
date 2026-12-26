using System.Collections.Generic;

namespace Cultiway.Core;

/// <summary>
///     Mod 内容可注册的主动工作选择入口。高优先级选择器先于低优先级选择器执行。
/// </summary>
public static class ActorJobSelectionRegistry
{
    /// <summary>
    ///     主动工作选择器。返回 true 表示已经决定工作，并应通过 jobId 返回有效 ActorJob 标识。
    /// </summary>
    public delegate bool ActorJobSelector(Actor actor, ref string jobId);

    /// <summary>按优先级降序保存选择器；相同委托只允许注册一次。</summary>
    private static readonly List<Entry> _entries = new();

    /// <summary>可选工作把查询与认领分开。低优先级邀请只能在获选后写入实际归属。</summary>
    private static readonly List<(string Id, int Value, System.Func<Actor, bool> Ready, ActorJobSelector Accept)> offers = new();

    /// <summary>为可比较的组织工作登记无副作用查询及一次性认领。</summary>
    internal static void RegisterOffer(string id, int value, System.Func<Actor, bool> ready, ActorJobSelector accept)
    {
        offers.RemoveAll(entry => entry.Id == id);
        offers.Add((id, value, ready, accept));
    }

    /// <summary>世界提供的限时行动。直接认领移动权，不把目标物件编码为岗位编号。</summary>
    internal static System.Func<Actor, ActorAI.WorkChoice, bool> TryJourney;

    /// <summary>暂存原本可行的工作，认领遇到竞争时可回到原选择。</summary>
    internal static bool TryAcceptOffer(Actor actor, ActorAI.WorkChoice choice, ref string jobId)
    {
        if (choice.Tier > ActorAI.WorkTier.Routine) return false;
        foreach (var entry in offers)
            if (entry.Ready(actor)) choice.Offer(entry.Id, entry.Value);
        if (TryJourney?.Invoke(actor, choice) == true) return true;
        foreach (var entry in offers)
            if (entry.Id == choice.Selected) return entry.Accept(actor, ref jobId);
        return false;
    }

    /// <summary>
    ///     注册一个主动工作选择器。priority 越大越先执行；重复注册同一委托不会改变原有优先级。
    /// </summary>
    public static void Register(ActorJobSelector selector, int priority = 0)
    {
        if (selector == null) return;
        for (var i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Selector == selector) return;
        }

        _entries.Add(new Entry(selector, priority));
        _entries.Sort((left, right) => right.Priority.CompareTo(left.Priority));
    }

    /// <summary>
    ///     按优先级询问已注册选择器，首个成功结果会写入 jobId 并终止后续选择。
    /// </summary>
    public static bool TrySelect(Actor actor, ref string jobId)
    {
        for (var i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Selector(actor, ref jobId)) return true;
        }
        return false;
    }

    /// <summary>选择器及其固定优先级的内部记录。</summary>
    private readonly struct Entry
    {
        /// <summary>创建一条带固定优先级的选择器记录。</summary>
        public Entry(ActorJobSelector selector, int priority)
        {
            Selector = selector;
            Priority = priority;
        }

        /// <summary>实际参与工作决策的回调。</summary>
        public ActorJobSelector Selector { get; }

        /// <summary>选择器执行优先级；数值越大越早执行。</summary>
        public int Priority { get; }
    }
}
