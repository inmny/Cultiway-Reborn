using System;
using System.Collections.Generic;

namespace Cultiway.Content.Components;

/// <summary>本人对一版功法的理解、有效实践、见闻及缺篇。旧的掌握度仍用于属性和转修。</summary>
public sealed class ManualStudy
{
    /// <summary>亲授与论道按功法版本分开，旧本仍保留当年的问题。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public SchoolRecord School;
    public float Reading, Months, Insight;
    public int Pages;
    /// <summary>本版实修查明的取夺条款。只随个人学识保存，不随书传播。</summary>
    public bool Exposed;
    /// <summary>付清逆练代价，改订时才有能力移除本版暗约。</summary>
    public bool Reversed;
    /// <summary>本人查明的取夺，送达本门前只由本人持有。</summary>
    public PracticeEvidence Evidence;
    public float[] Experience;
    [Newtonsoft.Json.JsonIgnore] public float Proficiency => Math.Min(100, Months * 2);

    /// <summary>无缺页记录的原典沿用全本。缺失层必须有实物或通过个人推演补齐。</summary>
    internal int Depth(ManualPattern plan, float mastery)
    {
        int depth = 0;
        foreach (var line in plan.Lines)
        {
            if (Pages != 0 && (Pages & (1 << depth)) == 0) break;
            if (depth > 0 && (mastery < line.Threshold ||
                Reading + Insight * 2 < line.Threshold * .45f ||
                Proficiency + Insight < line.Threshold * .55f)) break;
            depth++;
        }
        return depth;
    }

    internal PracticeEvent Direction()
    {
        if (Experience == null) return PracticeEvent.Rest;
        int best = 0;
        for (int i = 1; i < Experience.Length; i++)
            if (Experience[i] > Experience[best] * (best == 0 ? .1f : 1f)) best = i;
        return (PracticeEvent)best;
    }
}

/// <summary>各版修行分开保留。改练后旧的临时储备不能转送。</summary>
public sealed class ManualNotes
{
    public string Active;
    public ManualStudy Current;
    public Dictionary<string, ManualStudy> Past;
    public string[] Aids;
    public float Energy, Strain;
    public bool Chosen;
    public int Bursts;
    /// <summary>长期功底归本人，和各本掌握度、可花费蓄气分开。</summary>
    public PracticeRoots Roots;
    /// <summary>当前一段修行的起点、结算日和实际入账。使用连续日历，按两年平滑。</summary>
    public double Since, LastReceipt;
    /// <summary>平滑入账和累计权重。</summary>
    public float Received, Days;
    /// <summary>同一观察期内的实际坐定、替代运功和非静坐收入，均随日历淡出。</summary>
    public float Sitting, Substitute, External;
    /// <summary>最近靠哪一种途径取得收益。</summary>
    public string Intake;
    /// <summary>上次转修尝试的日历日加一，避免在低谷反复散功。</summary>
    public double Changed;


    /// <summary>主修与旧本都按本人所见的篇章约束传授和兼修。</summary>
    internal ManualStudy Find(string id)
    {
        if (id == Active) return Current;
        return Past != null && Past.TryGetValue(id, out var study) ? study : null;
    }

    /// <summary>传授进度按版本累计。已看过的完整本不会因浅讲变残。</summary>
    internal void Receive(string id, float reading, bool main, int count, int pages)
    {
        ManualStudy entry;
        if (main) entry = Open(id, 0);
        else if (!(Past ??= new Dictionary<string, ManualStudy>()).TryGetValue(id, out entry))
            Past[id] = entry = new ManualStudy { Experience = new float[6] };
        if ((entry.Reading <= 0 && entry.Months == 0) || entry.Pages != 0)
            entry.Pages |= pages & ((1 << count) - 1);
        entry.Reading = Math.Max(reading, entry.Reading);
    }

    internal void Switch(string id)
    {
        if (id == Active) return;
        if (Current != null && Active != null)
            (Past ??= new Dictionary<string,ManualStudy>())[Active] = Current;
        Active = id;
        Current = null;
        if (Past != null && id != null && Past.TryGetValue(id, out Current)) Past.Remove(id);
        Since = LastReceipt = 0;
        Received = Days = Sitting = Substitute = External = 0;
        Intake = null;
        Energy = 0;
        Aids = null;
        Chosen = false;
    }

    /// <summary>由现有掌握程度初始化旧本，只有实际实践才累计个人经历。</summary>
    internal ManualStudy Open(string id, float mastery)
    {
        Switch(id);
        return Current ??= new ManualStudy { Reading = mastery, Experience = new float[6] };
    }
}
