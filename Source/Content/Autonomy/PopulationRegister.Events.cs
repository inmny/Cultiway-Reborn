using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Newtonsoft.Json;

namespace Cultiway.Content.Autonomy;

/// <summary>活动人物和居民共用的交往与事件入口。每批参与者的结果独立保存。</summary>
public static partial class People
{
    /// <summary>为一组已确认的联系人登记一对一的互相关系。数组按人物顺序给出对方的原版编号。</summary>
    public static bool Pair(City city, long first, string relation, int[] partners) =>
        PopulationRegister.Pair(city, first, relation, partners);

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
    internal static bool Pair(City city, long first, string relation, int[] partners)
    {
        if (string.IsNullOrWhiteSpace(relation) || partners == null || !Registered(city, first, partners.Length)) return false;
        string field = "relation." + relation;
        if (Pages.Range(field, first, first + partners.Length).Any()) return false;
        for (int i = 0; i < partners.Length; i++)
        {
            long partner = partners[i] - first;
            if (partner < 0 || partner >= partners.Length || partner == i || partners[partner] != first + i) return false;
        }
        Pages.Write(field, first, partners.Length, numbers: partners);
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

    /// <summary>经过明确提交的事件可以在演员接管后继续读取。</summary>
    internal static IEnumerable<(string Event, double Time, int Value)> History(long id)
    {
        foreach (var pair in Occasions.OrderBy(p => p.Value))
            if (Pages.At("history." + pair.Key, id) is { } piece)
                yield return (pair.Key, pair.Value, piece.Numeric ? piece.Number(id) : (int)piece.Value["amount"]);
    }

    /// <summary>人物死亡后解除双方的有效边，保留已发生的履历。</summary>
    internal static void EndLinks(long first, long end)
    {
        foreach (string field in Pages.Keys)
        {
            if (field.StartsWith("history.", StringComparison.Ordinal)) continue;
            bool paired = field.StartsWith("relation.", StringComparison.Ordinal);
            foreach (var part in Pages.Range(field, first, end).ToArray())
            {
                long from = Math.Max(first, part.First), to = Math.Min(end, part.End);
                if (paired)
                    for (long id = from; id < to; id++)
                    {
                        int other = part.Number(id);
                        if (other < first || other >= end) Pages.Write(field, other, 1, erase: true);
                    }
                Pages.Write(field, from, (int)(to - from), erase: true);
            }
        }
    }
}
