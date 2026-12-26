using System;
using Newtonsoft.Json.Linq;

namespace Cultiway.Core.ActorAI;

/// <summary>只在一段工作内速率、上限与输入固定时使用。现场推进和离场投影共用同一计算。</summary>
internal sealed class ActivityProgress
{
    /// <summary>已登记保存段、组件与数值字段，按保存时的版本解释。</summary>
    public string Section, Component, Field;
    /// <summary>原版任务和保留剩余工时的自定义字段。</summary>
    public string Task, RemainingKey;
    /// <summary>交接时的连续日历、剩余日数、每天增量和本次上限。</summary>
    public double Since, Days;
    public float Daily, Maximum;
    /// <summary>新工作保存日数，已登记的旧秒数任务仍能按原字段交还。</summary>
    [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
    public bool CalendarDays;

    /// <summary>归档后与原演员的复用时钟脱钩。所有字段均为值或不可变文本。</summary>
    internal ActivityProgress Snapshot() => (ActivityProgress)MemberwiseClone();

    /// <summary>实际可得量以剩余容量为限。达到上限后等待正式进阶。</summary>
    internal static float Gain(float value, float maximum, float daily, double days) =>
        Math.Max(0, Math.Min(maximum - value, (float)(daily * Math.Max(0, days))));

    /// <summary>速率固定的工序最多等待到完工、达到容量或下一次复核。中断和战斗仍可提前唤醒。</summary>
    internal static float WakeAfter(float remaining, float daySeconds, float ceiling, float deficit, float perDay)
    {
        float work = perDay > 0 ? Math.Min(remaining, Math.Max(0, deficit) / perDay) : remaining;
        return Math.Min(ceiling, Math.Max(0, work) * daySeconds);
    }

    /// <summary>存档投影和交回实体使用相同的日历区间。</summary>
    internal double Completed(double today) => new CalendarInterval(Since, today).Worked(Days);

    internal JObject Project(JObject source, double today)
    {
        if (source?[Section]?["data"]?[Component] is not JObject data) return source;
        float current = (float?)data[Field] ?? 0;
        float amount = Gain(current, Maximum, Daily, Completed(today));
        if (amount <= 0) return source;
        var copy = (JObject)source.DeepClone();
        copy[Section]["data"][Component][Field] = current + amount;
        return copy;
    }

    /// <summary>恢复原版步骤时带回剩余工作量，支持中途变更日长。</summary>
    internal void Restore(ActorData data, double today, float secondsPerDay)
    {
        double rest = Math.Max(0, Days - Completed(today));
        data.set(RemainingKey, (float)(CalendarDays ? rest : rest * secondsPerDay));
    }
}
