using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Content.Extensions;
using Cultiway.Utils.Extension;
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
        var departed = Departure(id);
        if (departed != null) live = null;
        var data = departed == null ? live?.data ?? Read(id) : null;
        if (departed != null) knownName ??= PastName(id,departed);
        string name = knownName ?? data?.name ?? facts.SelectMany(e => e.Parties).FirstOrDefault(p => p.Key == key).Name;
        var person = new Witness(key, name);
        var legacy = data != null ? ActorChronicle.Legacy(data) : null;
        if (departed != null)
        {
            var portrait = Portrait(id,departed);
            legacy = portrait.Legacy;
            facts.RemoveAll(f => f.At.Time > departed.At.Time);
            if (portrait.Appeared >= 0 && !facts.Any(f => f.Kind == "Born" && f.Lead.Key == key))
                facts.Add(new Fact(new HistoryStamp(portrait.Appeared,WorldCalendar.Year(portrait.Appeared)),"Appear",new[]{person}));
            if (!facts.Any(f => f.Kind == "Death" && f.Lead.Key == key || f.Kind == "Kill" && f.Role("victim").Key == key))
            {
                if (!Enum.TryParse(departed.Reason, out AttackType cause)) cause = AttackType.Other;
                facts.Add(new Fact(departed.At,"Death",new[]{person},value:(int)cause));
            }
        }
        if (legacy != null)
        {
            foreach (var old in legacy)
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
                facts.Add(new Fact(new HistoryStamp(old.Time, WorldCalendar.Year(old.Time)), old.Kind, parties.ToArray(), old.Subject, old.Rank));
            }
        }
        if (data != null)
        {
            if (!facts.Any(f => f.Kind == "Born" && f.Lead.Key == key))
            {
                data.get("Cultiway.Residents.Year", out int year, int.MinValue);
                // 名册的出生年按迁居时钟调整过，原版成年投放也只有入世时刻。
                if (year == int.MinValue && data.created_time >= 0)
                    facts.Add(new Fact(new HistoryStamp(data.created_time, WorldCalendar.Year(data.created_time)), "Appear", new[] { person }));
            }
        }
        // 旧存档中可能只有拜师和入门时间。补到本次只读快照，避免重写史册或重复登记。
        if (live != null && !live.isRekt())
        {
            var owner = live.GetExtend();
            if (owner.HasMaster())
            {
                var relation = owner.GetMasterRelation();
                long master = Persistence.WorldObjectSaveService.PersonId(relation.Master);
                double joined = relation.ApprenticeTime;
                string masterKey = WorldChronicle.Person(master);
                // 新世界暂停在首帧时，零点就是本次拜师的真实时间。旧档缺少日期时仍只列关系。
                bool dated = joined > 0 || joined == 0 && World.world.getCurWorldTime() == 0;
                if (master > 0 && dated && !facts.Any(f => f.Kind == "JoinMaster" && f.Lead.Key == key &&
                    f.Role("teacher").Key == masterKey && Math.Abs(f.At.Time - joined) < 1))
                {
                    var teacher = new Witness(masterKey, owner.GetMaster()?.getName() ?? Read(master)?.name, "teacher");
                    facts.Add(new Fact(new HistoryStamp(joined, WorldCalendar.Year(joined)), "JoinMaster", new[] { person, teacher }));
                }
            }
            if (owner.sect != null && live.GetSectJoinTime() >= 0)
            {
                double joined = live.GetSectJoinTime();
                var sect = new Witness("sect:" + owner.sect.id, owner.sect.name, "sect");
                if (!facts.Any(f => f.Kind == "JoinSect" && f.Lead.Key == key && f.Role("sect").Key == sect.Key && Math.Abs(f.At.Time - joined) < 1))
                    facts.Add(new Fact(new HistoryStamp(joined, WorldCalendar.Year(joined)), "JoinSect", new[] { person, sect }));
            }
        }
        foreach (var retired in WorldChronicle.Book.Memories(id))
        {
            if (departed != null && retired.At.Time > departed.At.Time) continue;
            if (retired.Kind != "TurningPoint" || !long.TryParse(retired.Reason, out long sourceId)) continue;
            if (facts.Any(f => f.Id == sourceId)) continue;
            var source = new Fact(retired.At, retired.Process, retired.Parties.ToArray(), retired.Subject, retired.Value);
            facts.Add(new Fact(sourceId, source, false));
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
