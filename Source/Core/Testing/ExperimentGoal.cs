using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Cultiway.Core.Testing;

/// <summary>事件在发生时按顺序匹配，普查数值在采样时匹配。持续时间使用模拟秒。</summary>
internal sealed class ExperimentGoal
{
    private readonly string kind;
    private readonly string name;
    private readonly double threshold;
    private readonly double hold;
    private readonly long actor;
    private readonly ExperimentGoal[] children;
    private readonly string[] sequence;
    private readonly string identity;
    private readonly Dictionary<long, int> positions = new();
    private int hits;
    private double since = -1;
    private bool satisfied;

    /// <summary>解析单个目标。每个节点只能有一种比较方式，防止配置错误导致提前成功。</summary>
    internal ExperimentGoal(JObject goal)
    {
        kind = new[] { "all", "any", "sequence", "event", "min", "max", "absent" }.Single(k => goal[k] != null);
        actor = (long?)goal["actor"] ?? 0;
        hold = (double?)goal["seconds"] ?? 0;
        threshold = (double?)goal["value"] ?? 1;
        if (goal.Properties().Any(p => p.Name != kind && p.Name != "seconds" &&
                !(p.Name == "value" && kind is "event" or "sequence" or "min" or "max") &&
                !(p.Name == "actor" && kind is "event" or "absent" or "sequence") &&
                !(p.Name == "same" && kind == "sequence")))
            throw new ArgumentException($"实验条件 {kind} 含无效选项");
        if (actor < 0 || (kind is "event" or "sequence") && (threshold < 1 || threshold != Math.Floor(threshold)))
            throw new ArgumentException("主体或次数无效");
        if (!(hold >= 0 && hold < double.MaxValue) || !(Math.Abs(threshold) < double.MaxValue))
            throw new ArgumentException("条件数值无效");
        if (kind is "all" or "any")
        {
            children = ((JArray)goal[kind]).Select(node => new ExperimentGoal((JObject)node)).ToArray();
            if (children.Length == 0) throw new ArgumentException("组合目标为空");
        }
        else if (kind == "sequence")
        {
            sequence = goal[kind].ToObject<string[]>();
            identity = (string)goal["same"] ?? "actor";
            if (sequence.Length == 0 || sequence.Any(string.IsNullOrWhiteSpace) || identity is not ("actor" or "item" or "world"))
                throw new ArgumentException("事件序列或主体无效");
        }
        else
        {
            name = (string)goal[kind];
            if (string.IsNullOrWhiteSpace(name) || kind == "absent" && hold <= 0 || kind == "event" && threshold <= 0)
                throw new ArgumentException("缺少指标名、事件数或缺席时长");
        }
    }

    /// <summary>同一模拟步中发生多件事时不丢先后关系。每个主体独立推进。</summary>
    internal void Record(string key, long subject, long item)
    {
        if (actor != 0 && actor != subject) return;
        if (children != null)
        {
            foreach (var child in children) child.Record(key, subject, item);
        }
        else if (sequence != null)
        {
            long id = identity == "actor" ? subject : identity == "item" ? item : 1;
            if (id <= 0) return;
            positions.TryGetValue(id, out int next);
            if (sequence[next] != key) return;
            if (++next == sequence.Length)
            {
                hits++;
                positions.Remove(id);
            }
            else positions[id] = next;
        }
        else if (key == name) hits++;
    }

    /// <summary>缺失的普查值不能满足零值条件。持续成立以相邻有效采样为准。</summary>
    internal bool Check(double elapsed, IReadOnlyDictionary<string, double> state)
    {
        bool match;
        if (children != null)
        {
            match = kind == "all";
            foreach (var child in children)
            {
                bool result = child.Check(elapsed, state);
                match = kind == "all" ? match && result : match || result;
            }
        }
        else if (kind is "min" or "max")
            match = state.TryGetValue(name, out double value) && (kind == "min" ? value >= threshold : value <= threshold);
        else match = kind == "absent" ? hits == 0 : hits >= threshold;
        if (!match) since = -1;
        else if (since < 0) since = elapsed;
        satisfied = match && elapsed - since >= hold;
        return satisfied;
    }

    /// <summary>到期时一并报告每个条件的匹配次数与开始成立时刻。</summary>
    internal object Describe() => new { kind, name, hits, since, satisfied, children = children?.Select(c => c.Describe()).ToArray() };
}
