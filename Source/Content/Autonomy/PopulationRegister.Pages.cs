using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.ActorFiltering;
using Cultiway.Core.Persistence;
using Friflo.Engine.ECS;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Autonomy;

/// <summary>稳定编号贯穿行程、在场、迁居和低频模拟。持久化归属只在主线程交接。</summary>
internal static partial class PopulationRegister
{
    private static PersonPages pages;
    private static PersonPages Pages => pages ??= PersonPages.Load(World.world.map_stats.custom_data);

    /// <summary>只允许给当前城连续在册的居民赋值。跨生活组时先核完所有编号。</summary>
    private static bool Registered(City city, long first, int count)
    {
        if (city?.isAlive() != true || World.world.cities.get(city.id) != city || first <= 0 || count <= 0 || first > long.MaxValue - count) return false;
        var book = Local(city);
        for (long id = first; id < first + count;)
        {
            var row = book.Find(id);
            if (row == null) return false;
            row.Contents();
            if (row.Invalid) return false;
            id = row.Units.First(r => r.First <= id && id < r.End).End;
        }
        return true;
    }

    /// <summary>在共享资料之上登记组件差异。明确删除可以遮盖原有共享值。</summary>
    internal static bool ChangePerson(City city, long first, int count, string key, IComponent value)
    {
        if (!PersonRecords.Known(key) || value != null && PersonRecords.Key(value.GetType()) != key || !Registered(city, first, count)) return false;
        var encoded = value == null ? null : PersonRecords.Write(value);
        Pages.ResetFields("person." + key, first, count);
        Pages.Write("person." + key, first, count, encoded);
        return true;
    }

    /// <summary>仅允许数字列和非系统自定义整数进入通用写回入口。</summary>
    private static bool NumericField(string field) => !string.IsNullOrEmpty(field) &&
        (field == "actor.money" || PersonRecords.IntegerColumn(field) ||
         field.StartsWith("custom.int.", StringComparison.Ordinal) && field.Length > 11 &&
         !field.StartsWith("custom.int.Cultiway.", StringComparison.Ordinal));

    /// <summary>原版财富和自定义数字使用相同的紧凑个人列，系统保留键不可从外部覆盖。</summary>
    internal static bool ChangeNumbers(City city, long first, string field, int[] values)
    {
        if (values == null || !NumericField(field) || !Registered(city, first, values.Length)) return false;
        Pages.Write(field, first, values.Length, numbers: values);
        return true;
    }

    /// <summary>在读取个人副本和交接原版演员时共用。原始共享资料保持只读。</summary>
    private static void Overlay(ActorData data)
    {
        JObject sections = null;
        foreach (var key in Pages.Keys.Where(k => k.StartsWith("person.", StringComparison.Ordinal) ||
                     k.StartsWith("custom.", StringComparison.Ordinal) || k == "actor.money").OrderBy(k => k.Length))
        {
            var part = Pages.At(key, data.id);
            if (part == null) continue;
            if (part.Numeric && !key.StartsWith("person.", StringComparison.Ordinal))
            {
                int value = part.Number(data.id);
                if (key == "actor.money") data.money = value;
                else if (key.StartsWith("custom.int.", StringComparison.Ordinal)) data.set(key.Substring(11), value);
                continue;
            }
            if (!key.StartsWith("person.", StringComparison.Ordinal)) continue;
            if (sections == null)
            {
                data.get(WorldSaveCoordinator.ActorDataKey, out string packed, "");
                sections = string.IsNullOrEmpty(packed) ? new JObject() : (JObject)JObject.Parse(packed)["sections"];
                sections["person"] ??= new JObject { ["version"] = 1, ["data"] = new JObject() };
            }
            var records = (JObject)sections["person"]["data"];
            var name = key.Substring(7);
            if (part.Numeric)
            {
                var path = name.Split('.');
                records[path[0]] ??= new JObject();
                records[path[0]][path[1]] = part.Number(data.id);
            }
            else if (part.Value == null) records.Remove(name);
            else records[name] = part.Value.DeepClone();
        }
        if (sections == null) return;
        if (!sections["person"]["data"].HasValues) sections.Remove("person");
        data.set(WorldSaveCoordinator.ActorDataKey, SaveSectionRegistry<Core.ActorExtend>.Pack(sections, ModClass.I.GetDeclaration().Version));
    }

    /// <summary>只把查询涉及的个人片段投影到原有分区，页边界与户籍区间可交叉。</summary>
    private static void PublishPages(List<PersonSnapshot.Partition> entries, Members run, string[] keys, object[] values,
        PersonalColumns individual, string[] fields)
    {
        void Append(long first, long end, object[] view)
        {
            if (end <= first) return;
            entries.Add(new PersonSnapshot.Partition { First = first, Length = (int)(end-first), Columns = view,
                Individual = individual?.Read, Sparse = individual?.Sparse, NameIndex = individual?.Names });
        }
        if (fields.Length == 0) { Append(run.First, run.End, values); return; }
        // 稠密列通常共享页界。沿各列有序片段合并边界，跳过空段和树节点分配。
        var streams = new IEnumerator<PersonPages.Piece>[fields.Length];
        var current = new PersonPages.Piece[fields.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            var stream = Pages.OrderedRange(fields[i], run.First, run.End).GetEnumerator();
            streams[i] = stream;
            if (stream.MoveNext()) current[i] = stream.Current;
        }
        for (long at = run.First; at < run.End;)
        {
            long end = run.End;
            var view = values;
            for (int i = 0; i < fields.Length; i++)
            {
                var piece = current[i];
                if (piece == null) continue;
                if (piece.End <= at)
                {
                    piece = current[i] = streams[i].MoveNext() ? streams[i].Current : null;
                    if (piece == null) continue;
                }
                if (piece.First > at) { end = Math.Min(end, piece.First); continue; }
                end = Math.Min(end, piece.End);
                string field = fields[i];
                if (view == values) view = (object[])values.Clone();
                if (piece.Numeric)
                {
                    int column = Array.IndexOf(keys, field);
                    if (column >= 0) view[column] = piece;
                    if (field.StartsWith("person.", StringComparison.Ordinal))
                    {
                        int component = Array.IndexOf(keys, field.Substring(0, field.LastIndexOf('.')));
                        if (component >= 0) view[component] = true;
                    }
                    continue;
                }
                if (field.StartsWith("history.", StringComparison.Ordinal))
                {
                    view[Array.IndexOf(keys, field)] = (int)piece.Value["amount"];
                    continue;
                }
                var data = piece.Value == null ? null : PersonRecords.Upgrade(field.Substring(7), piece.Value);
                for (int k = 0; k < keys.Length; k++)
                    if (keys[k] == field || keys[k].StartsWith(field + ".", StringComparison.Ordinal))
                        view[k] = Record.FieldValue(data, keys[k].Split('.'), 2, PersonRecords.Fields.ContainsKey(keys[k]));
            }
            Append(at, end, view);
            at = end;
        }
        foreach (var stream in streams) stream.Dispose();
    }
}
