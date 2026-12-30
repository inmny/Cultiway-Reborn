using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>随人保存的同修经历。未分心走第二条路的人不分配。</summary>
internal struct ParallelPractice : IComponent
{
    /// <summary>实修记录。外部调用只持有账册，不长期持有组件引用。</summary>
    internal WayLedger Ledger;
}

/// <summary>一个体系或一卷功法占去的工夫，不重复保存境界或资源。</summary>
public sealed class WayStudy
{
    /// <summary>体系编号或实际修法编号。</summary>
    public string Id;

    /// <summary>按有效修炼月份累计。</summary>
    public float Months;
}

/// <summary>只有人物自己练过的路才有投入记录。编号随存档，运行时资产留在各自登记处。</summary>
public sealed partial class WayLedger
{
    /// <summary>由本人确定的主路。未定时随实际进境和投入取舍。</summary>
    public string Main;

    /// <summary>本人确实投入过的工夫。</summary>
    public List<WayStudy> Studies = new();

    /// <summary>找不到时从零起算。</summary>
    internal WayStudy Find(string id)
    {
        foreach (var line in Studies)
            if (line.Id == id)
                return line;
        return null;
    }

    /// <summary>只接受有界的实数、唯一的路名和现存的登记。</summary>
    internal bool Valid()
    {
        if (Studies == null || Studies.Count > Ways.StudyLimit || Main != null && Core.Progression.ProgressionService.GetRegistered(Main) == null) return false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in Studies)
            if (line == null || string.IsNullOrEmpty(line.Id) || line.Id.Length > 128 ||
                !(line.Months >= 0 && line.Months <= Ways.TimeLimit) || !seen.Add(line.Id))
                return false;
        return true;
    }
}