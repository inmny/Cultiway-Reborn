using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Persistence;
using Newtonsoft.Json;

namespace Cultiway.Content.Autonomy;

/// <summary>活动人物和居民共用的交往与事件入口。每批参与者的结果独立保存。</summary>
public static partial class People
{
    /// <summary>为一组已确认的联系人登记一对一的互相关系。数组按人物顺序给出对方的原版编号。</summary>
    public static bool Pair(City city, long first, string relation, int[] partners) =>
        PopulationRegister.Pair(city, first, relation, partners);

    /// <summary>大编号使用首号和批内偏移，仍走相同的双向核验与存档。</summary>
    public static bool Pair(City city, long first, string relation, long[] partners)
    {
        if (partners == null || first <= 0 || first > long.MaxValue - partners.Length) return false;
        var offsets = new int[partners.Length];
        for (int i = 0; i < partners.Length; i++)
        {
            if (partners[i] < first || partners[i] >= first + partners.Length) return false;
            offsets[i] = (int)(partners[i] - first);
        }
        return PopulationRegister.Pair(city, first, relation, offsets, first);
    }

    /// <summary>共享事件有唯一名称。后续批次可以继续写同一场事件，禁止覆盖已经结算的个人结果。</summary>
    public static bool Record(City city, long first, string key, int[] outcomes) =>
        PopulationRegister.RecordOutcomes(city, first, key, outcomes);

    /// <summary>按发生时间读取该人的参与记录。</summary>
    public static IEnumerable<(string Event, double Time, int Value)> History(long id) => PopulationRegister.History(id);
}

internal static partial class PopulationRegister
{
    internal static IEnumerable<string> AdditionalFields() => World.world?.map_stats == null ? Array.Empty<string>() :
        Pages.Keys.Where(key => !key.StartsWith("person.", StringComparison.Ordinal) && key != "actor.money");

    private const string EventsKey = "Cultiway.People.Events.1";
    private static Dictionary<string, double> occasions;
    private static Dictionary<string, double> Occasions
    {
        get
        {
            if (occasions != null) return occasions;
            string json = null;
            World.world.map_stats.custom_data?.get(EventsKey, out json);
            return occasions = string.IsNullOrEmpty(json) ? new() : JsonConvert.DeserializeObject<Dictionary<string, double>>(json);
        }
    }

    /// <summary>先核验双方和编号范围，再一次提交双向列。不存在单方成功的中间状态。</summary>
    internal static bool Pair(City city, long first, string relation, int[] partners, long basis = 0)
    {
        if (string.IsNullOrWhiteSpace(relation) || partners == null || !Registered(city, first, partners.Length)) return false;
        string field = "relation." + relation;
        foreach (var part in Pages.Range(field, first, first + partners.Length))
            for (long id = Math.Max(first, part.First); id < Math.Min(part.End, first + partners.Length); id++)
                if (!part.Excluded(id)) return false;
        for (int i = 0; i < partners.Length; i++)
        {
            long partner = basis + partners[i] - first;
            if (partner < 0 || partner >= partners.Length || partner == i || basis + partners[partner] != first + i) return false;
        }
        Pages.Write(field, first, partners.Length, numbers: partners, basis: basis);
        return true;
    }

    internal static bool RecordOutcomes(City city, long first, string key, int[] outcomes)
    {
        if (string.IsNullOrWhiteSpace(key) || key.StartsWith("injury/", StringComparison.Ordinal) || outcomes == null || !Registered(city, first, outcomes.Length)) return false;
        string field = "history." + key;
        if (Pages.Range(field, first, first + outcomes.Length).Any()) return false;
        Pages.Write(field, first, outcomes.Length, numbers: outcomes);
        if (!Occasions.ContainsKey(key)) Occasions.Add(key, World.world.getCurWorldTime());
        return true;
    }

    /// <summary>记录一次实伤中的个人伤势。相同结果只写一次整段，受击范围来自实际分配的编号。</summary>
    private static void RecordInjury(Cohort row, int harm, double time)
    {
        if (row.People == 0 || harm <= 0) return;
        string key = "injury/" + time.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        if (!Occasions.ContainsKey(key)) Occasions.Add(key, time);
        var result = new Newtonsoft.Json.Linq.JObject { ["amount"] = harm };
        foreach (var run in row.Units)
            Pages.Write("history." + key, run.First, run.Length, result);
    }

    /// <summary>迁入完成后只对真正到达的区间登记去向。离开原城后仍可查到原地。</summary>
    private static void RememberArrival(City from, City to, Census group, int count)
    {
        if (count <= 0 || !Core.Chronicles.WorldChronicle.Active) return;
        var at = Core.Chronicles.WorldChronicle.Stamp(null);
        var site = to.getTile();
        var fact = Core.Chronicles.WorldChronicle.Book.Append(new Core.Chronicles.Fact(
            new Core.Chronicles.HistoryStamp(at.Time, at.Year, x: site?.x ?? -1, y: site?.y ?? -1), "Migrate",
            new[] { new Core.Chronicles.Witness("city:" + from.id,from.name),
                new Core.Chronicles.Witness("city:" + to.id,to.name,"destination") }, value: count));
        string key = "arrival/" + fact.Id + "/" + to.name;
        Occasions[key] = at.Time;
        var result = new Newtonsoft.Json.Linq.JObject { ["amount"] = 1 };
        foreach (var row in group.Residents)
            foreach (var range in row.Units) Pages.Write("history." + key, range.First, range.Length, result);
    }

    /// <summary>经过明确提交的事件可以在演员接管后继续读取。</summary>
    internal static IEnumerable<(string Event, double Time, int Value)> History(long id)
    {
        var rows = new List<(string Event, double Time, int Value)>();
        foreach (string field in Pages.HistoryFields(id))
        {
            if (Pages.At(field, id) is not { } piece) continue;
            string key = field.Substring("history.".Length);
            if (Occasions.TryGetValue(key, out double time))
                rows.Add((key, time, piece.Numeric ? piece.Number(id) : (int)piece.Value["amount"]));
        }
        foreach (var entry in WorldChronicle.Book.Memories(id))
        {
            if (entry.Kind != "Experience") continue;
            int at = (int)(id - Chronicle.PersonId(entry.Lead));
            rows.Add((entry.Process, entry.At.Time, entry.Values[at]));
        }
        return rows.OrderBy(row => row.Time).ThenBy(row => row.Event, StringComparer.Ordinal);
    }

    /// <summary>只搬走实际退场者的经历。幸存者保留原页，旧卷接管事件时间和已确认的结果。</summary>
    private static void ArchiveExperiences(List<Members> runs)
    {
        foreach (var run in runs)
        {
            for (long from = run.First; from < run.End;)
            {
                long end = from + Math.Min(run.End - from, PersonPages.Width - from % PersonPages.Width);
                foreach (string field in Pages.HistoryFields(from).ToArray())
                {
                    string key = field.Substring("history.".Length);
                    if (!Occasions.TryGetValue(key, out double time)) continue;
                    var stamp = new HistoryStamp(time, WorldCalendar.Year(time));
                    bool changed = false;
                    foreach (var part in Pages.Range(field, from, end))
                    {
                        long first = Math.Max(part.First, from);
                        int count = (int)(Math.Min(part.End, end) - first);
                        var values = new int[count];
                        if (part.Numeric)
                        {
                            if (part.Numbers != null) Array.Copy(part.Numbers, (int)(first - part.First), values, 0, count);
                            else
                            {
                                var bytes = part.Small ?? part.Disk.Read(part);
                                int start = (int)(first - part.First);
                                for (int i = 0; i < count; i++) values[i] = bytes[start + i];
                            }
                        }
                        else
                        {
                            int amount = (int)part.Value["amount"];
                            for (int i = 0; i < count; i++) values[i] = amount;
                        }
                        var who = new Witness(WorldChronicle.Person(first), null);
                        WorldChronicle.Book.Remember(new Fact(stamp, "Experience", new[] { who }, value: count, process: key)
                        { Values = values }, Chronicle.Retention.Population);
                        changed = true;
                    }
                    if (!changed) continue;
                    Pages.Write(field, from, (int)(end - from), erase: true);
                    if (!Pages.ContainsField(field)) Occasions.Remove(key);
                }
                from = end;
            }
        }
    }

    /// <summary>人物死亡后解除双方的有效边，保留已发生的履历。</summary>
    internal static void EndLinks(long person, bool confirmed) => EndLinks(new List<Members> { new(person, 1) }, confirmed);

    private static void EndLinks(List<Members> runs, bool confirmed = true)
    {
        if (confirmed && runs.Count>0 && OpportunityWorld.Current.Chosen.Count>0)
            foreach (long key in OpportunityWorld.Current.Chosen.Keys.ToArray())
                if (runs.Any(run=>key>=run.First && key<run.End) && World.world.units.get(key)==null)
                    OpportunityWorld.Current.RetireSupport(key);
        if (confirmed && WorldChronicle.Active) ArchiveExperiences(runs);
        foreach (string field in Pages.MutableFields)
        {
            if (field.StartsWith("relation.", StringComparison.Ordinal))
            {
                EndPairs(field, runs, confirmed);
                continue;
            }
            foreach (var run in runs)
                foreach (var part in Pages.Range(field, run.First, run.End).ToArray())
                {
                    long from = Math.Max(run.First, part.First), to = Math.Min(run.End, part.End);
                    Pages.Write(field, from, (int)(to - from), erase: true);
                }
        }
    }

    /// <summary>一次交割有效关系，后台封卷时再压缩。零偏移代表本次未触及。</summary>
    private static void EndPairs(string field, List<Members> runs, bool confirmed)
    {
        var lost = new PersonPages.Selection();
        foreach (var run in runs) lost.Add(run.First, run.End);
        bool record = confirmed && WorldChronicle.Active;
        var at = record ? WorldChronicle.Stamp(null) : default;
        string relation = field.Substring("relation.".Length);
        Pages.RetirePairs(field, lost, record ? Archive : null);

        void Archive(long first, int[] values, long basis)
        {
            var who = new Witness(WorldChronicle.Person(first), null);
            WorldChronicle.Book.Remember(new Fact(at, "Contacts", new[] { who }, value: values.Length, process: relation, reason: basis == 0 ? null : basis.ToString())
            { Values = values }, Chronicle.Retention.Lineage);
        }
    }
}
