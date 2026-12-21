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
    private static Dictionary<string,double> occasions;
    private static Dictionary<string,double> Occasions
    {
        get
        {
            if (occasions != null) return occasions;
            string json = null;
            World.world.map_stats.custom_data?.get(EventsKey, out json);
            return occasions = string.IsNullOrEmpty(json) ? new() : JsonConvert.DeserializeObject<Dictionary<string,double>>(json);
        }
    }

    /// <summary>先核验双方和编号范围，再一次提交双向列。不存在单方成功的中间状态。</summary>
    internal static bool Pair(City city, long first, string relation, int[] partners, long basis = 0)
    {
        if (string.IsNullOrWhiteSpace(relation) || partners == null || !Registered(city, first, partners.Length)) return false;
        string field = "relation." + relation;
        if (Pages.Range(field, first, first + partners.Length).Any()) return false;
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
            new Core.Chronicles.HistoryStamp(at.Time, at.Year, x:site?.x ?? -1, y:site?.y ?? -1),"Migrate",
            new[] { new Core.Chronicles.Witness("city:" + from.id,from.name),
                new Core.Chronicles.Witness("city:" + to.id,to.name,"destination") }, value:count));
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
        return rows.OrderBy(row => row.Time).ThenBy(row => row.Event, StringComparer.Ordinal);
    }

    /// <summary>人物死亡后解除双方的有效边，保留已发生的履历。</summary>
    internal static void EndLinks(long person, bool confirmed) => EndLinks(new List<Members> { new(person, 1) }, confirmed);

    private static void EndLinks(List<Members> runs, bool confirmed = true)
    {
        foreach (string field in Pages.Keys)
        {
            if (field.StartsWith("history.", StringComparison.Ordinal)) continue;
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

    /// <summary>先标记同一批中的两端，按受影响的页一次切分。两人同时离世时各自只留一个偏移。</summary>
    private static void EndPairs(string field, List<Members> runs, bool confirmed)
    {
        const int width = PersonPages.Width;
        var marks = new Dictionary<long, int[]>();
        foreach (var run in runs)
        foreach (var part in Pages.Range(field, run.First, run.End))
        {
            long end = Math.Min(run.End, part.End);
            for (long id = Math.Max(run.First, part.First); id < end; id++)
            {
                long other = part.Basis + part.Number(id);
                Mark(id, other);
                Mark(other, id);
            }
        }
        if (marks.Count == 0) return;
        if (confirmed && WorldChronicle.Active)
        {
            var at = WorldChronicle.Stamp(null);
            string relation = field.Substring("relation.".Length);
            foreach (var entry in marks)
            {
                var values = entry.Value;
                int first = Array.FindIndex(values, delta => delta != 0);
                int length = Array.FindLastIndex(values, delta => delta != 0) - first + 1;
                var data = new byte[length * sizeof(int)];
                Buffer.BlockCopy(values, first * sizeof(int), data, 0, data.Length);
                var owner = new Witness(WorldChronicle.Person(entry.Key * width + first), null);
                WorldChronicle.Book.Remember(new Fact(at, "Contacts", new[] { owner },
                    Convert.ToBase64String(data), length, relation), Chronicle.Retention.Lineage);
            }
        }
        Pages.EraseMarked(field, marks);

        void Mark(long id, long other)
        {
            long page = id / width;
            if (!marks.TryGetValue(page, out var values)) marks[page] = values = new int[width];
            values[id % width] = checked((int)(other - id));
        }
    }
}
