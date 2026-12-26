using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Core;
using Cultiway.Core.Persistence;

namespace Cultiway.Content.Autonomy;

/// <summary>只登记现场仍有效的繁殖周期。已离场的休整由城册保管，不重复登记。</summary>
internal static class FamilyCalendar
{
    /// <summary>仅接管以原版繁殖月数计时的状态，其他状态仍按模拟秒运行。</summary>
    internal static bool Timed(string key) => key is "afterglow" or "pregnant" or "pregnant_parthenogenesis" or "egg" or "uprooting";

    /// <summary>换图后随其他依赖原版人物的世界记录恢复。</summary>
    internal static void Register(SaveSectionRegistry<MapBox> sections) =>
        sections.Register(new SaveSection<MapBox, Dictionary<long, Dictionary<string, float>>>(
            "familyCycles", "繁殖与休整", 1, Capture, Restore, Validate));

    /// <summary>只访问运行中的状态。到期但尚未执行的回调保留到下一拍，存档时不触发出生。</summary>
    private static Dictionary<long, Dictionary<string, float>> Capture(MapBox map)
    {
        Dictionary<long, Dictionary<string, float>> records = null;
        foreach (var status in map.statuses)
        {
            if (status.is_finished || !Timed(status.asset?.id) || status.sim_object?.a is not { } actor ||
                !actor.isAlive()) continue;
            records ??= new();
            if (!records.TryGetValue(actor.id, out var row)) records.Add(actor.id, row = new());
            row[status.asset.id] = (float)Math.Max(0, status.getRemainingTime() / WorldCalendar.DaySeconds);
        }
        return records;
    }

    /// <summary>读入前限制允许的状态种类和时长，避免异常记录创建其他效果。</summary>
    private static void Validate(Dictionary<long, Dictionary<string, float>> records)
    {
        foreach (var entry in records)
        {
            if (entry.Value == null) throw new InvalidDataException("缺少生育记录");
            foreach (var pair in entry.Value)
                if (!Timed(pair.Key) || !(pair.Value >= 0) || float.IsInfinity(pair.Value * WorldCalendar.DaySeconds))
                    throw new InvalidDataException("无效的生育周期");
        }
    }

    /// <summary>让原版状态管理器继续执行剩余时间及唯一的结束回调。</summary>
    private static void Restore(MapBox map, Dictionary<long, Dictionary<string, float>> records)
    {
        foreach (var entry in records)
        {
            var actor = map.units.get(entry.Key);
            if (actor == null || !actor.isAlive()) continue;
            foreach (var pair in entry.Value)
            {
                float remaining = Math.Max(.0001f, pair.Value * WorldCalendar.DaySeconds);
                if (actor.getStatusesDict().TryGetValue(pair.Key, out var existing))
                    existing.setDuration(remaining);
                else actor.addStatusEffect(pair.Key, remaining, false);
            }
        }
    }
}
