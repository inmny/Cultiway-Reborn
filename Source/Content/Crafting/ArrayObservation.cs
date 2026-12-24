using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Performance;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>平时按阵务选择目标。进出只算一次，穿行用连续脚路检查两帧之间的窄边。</summary>
internal enum ArraySignal { Pulse, Enter, Exit, Cross, Counter }

/// <summary>只为启用感应的阵器保留相邻两拍的附近脚点。脱离场地、撤阵或换图时随阵域释放。</summary>
internal sealed class ArrayObservation
{
    private Dictionary<long, Vector2> before = new(), after = new();
    private readonly HashSet<long> events = new();
    private double last;

    /// <summary>瞬移和跨界清掉上一脚，不能借中间虚构的路径触发阵线。</summary>
    internal void Forget(long id)
    {
        before.Remove(id);
        after.Remove(id);
        events.Remove(id);
    }

    /// <summary>只看本阵各个节点附近的实物。同一对象在多个节点出现只记一笔。</summary>
    internal void Observe(in InscribedDevice d, double now)
    {
        if (now < last + .1) return;
        last = now;
        events.Clear();
        (before, after) = (after, before);
        after.Clear();
        float reach = Mathf.Max(13, d.Pattern.LinkSpan(d.Nodes.Length - 1, true) * .5f + 3);
        foreach (var p in d.Field.Points)
        {
            foreach (var actor in Finder.getUnitsFromChunk(GroundCoverageV4.At(p), Mathf.CeilToInt(reach / 13f), reach))
            {
                if (actor == null || actor.isRekt() || !actor.isAlive() || after.ContainsKey(actor.id) ||
                    ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out _, out _) == true) continue;
                Vector2 to = actor.current_position;
                after.Add(actor.id, to);
                if (!before.TryGetValue(actor.id, out var from) || (to - from).sqrMagnitude < .000001f) continue;
                bool start = d.Field.Contains(d, from), end = d.Field.Contains(d, to);
                if (d.Pattern.Signal == ArraySignal.Enter && !start && end ||
                    d.Pattern.Signal == ArraySignal.Exit && start && !end ||
                    d.Pattern.Signal == ArraySignal.Cross && d.Field.Crosses(d, from, to))
                    events.Add(actor.id);
            }
        }
    }

    /// <summary>信号限时消费，不能在冷却结束后补发旧触发。</summary>
    internal bool Triggered(long id, double now) => now - last <= .13 && events.Contains(id);
}

internal static partial class InscribedDevices
{
    /// <summary>只对感应阵取样。已开始的蓄势继续复查阵位和目标。</summary>
    internal static void Observe(ref InscribedDevice d, double now)
    {
        if (d.Pattern == null || d.Pattern.Signal is ArraySignal.Pulse or ArraySignal.Counter || d.Field == null ||
            ModClass.I.SubWorldManager?.TryGetVisitor(d.Owner, out _, out _) == true) return;
        (d.Field.Motion ??= new ArrayObservation()).Observe(d, now);
    }

    private static bool Accepts(in InscribedDevice d, Actor unit)
    {
        if (d.Pattern == null || d.Pattern.Signal == ArraySignal.Pulse) return InDomain(d, unit.current_position);
        if (d.Pattern.Signal == ArraySignal.Counter)
            return d.Remaining > 0 ? d.AimId == unit.id : d.CounterId == unit.id && SimulationTime.Now <= d.CounterUntil;
        if (d.Remaining > 0 && d.AimId == unit.id)
            return d.Pattern.Signal != ArraySignal.Enter || InDomain(d, unit.current_position);
        return d.Field.Motion?.Triggered(unit.id, SimulationTime.Now) == true;
    }
}
