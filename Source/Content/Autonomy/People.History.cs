using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Chronicles;

namespace Cultiway.Content.Autonomy;

public static partial class People
{
    /// <summary>个人卷读取同一编号的历史、旧生平和共享经历。只在打开该卷时合并，不显化演员。</summary>
    public static Fact[] Biography(long id, string knownName = null)
    {
        string key = WorldChronicle.Person(id);
        var facts = WorldChronicle.Book.Read(key, 1024).ToList();
        var live = World.world.units.get(id);
        var data = live?.data ?? Read(id);
        string name = knownName ?? data?.name ?? facts.SelectMany(e => e.Parties).FirstOrDefault(p => p.Key == key).Name;
        var person = new Witness(key, name);
        if (data != null)
        {
            foreach (var old in ActorChronicle.Legacy(data))
            {
                var parties = new List<Witness> { person };
                if (old.Person > 0) parties.Add(new Witness(WorldChronicle.Person(old.Person),
                    old.Kind == "Study" ? "" : old.Name, "teacher"));
                if (old.Kind is "Study" or "Create") parties.Add(new Witness("work:" + old.Subject, old.Name, "work"));
                if (old.Kind is "Granted" or "Failed" or "Advance")
                {
                    var system = Core.Progression.ProgressionService.RegisteredCultisyses.FirstOrDefault(s => s.id == old.Subject);
                    if (system == null || old.Rank < 0 || old.Rank >= system.LevelNumber) continue;
                    parties.Add(new Witness("level:" + old.Subject + "/" + old.Rank, system.GetLevelName(old.Rank), "level"));
                }
                facts.Add(new Fact(new HistoryStamp(old.Time, WorldCalendar.Year(old.Time)), old.Kind, parties.ToArray(), value: old.Rank));
            }
            if (!facts.Any(f => f.Kind == "Born" && f.Lead.Key == key))
            {
                data.get("Cultiway.Residents.Year", out int year, int.MinValue);
                // 名册的出生年按迁居时钟调整过，原版成年投放也只有入世时刻。
                if (year == int.MinValue && data.created_time >= 0)
                    facts.Add(new Fact(new HistoryStamp(data.created_time, WorldCalendar.Year(data.created_time)), "Appear", new[] { person }));
            }
        }
        foreach (var entry in History(id))
        {
            string kind = "Participate", subject = entry.Event;
            long source = 0;
            if (entry.Event.StartsWith("injury/", StringComparison.Ordinal)) { kind = "Wound"; subject = ""; }
            if (entry.Event.StartsWith("arrival/", StringComparison.Ordinal))
            {
                var parts = entry.Event.Split(new[] { '/' }, 3);
                if (parts.Length == 3 && long.TryParse(parts[1], out source)) { kind = "Settle"; subject = parts[2]; }
            }
            var at = new HistoryStamp(entry.Time, WorldCalendar.Year(entry.Time));
            if (source > 0 && WorldChronicle.Book.Find(source) is { } arrival)
                facts.Add(new Fact(arrival.At, kind, new[] { person, arrival.Role("destination") }, subject, entry.Value, cause: source));
            else facts.Add(new Fact(at, kind, new[] { person }, subject, entry.Value));
        }
        return facts.OrderByDescending(f => f.At.Time).ThenByDescending(f => f.Id).ToArray();
    }
}
