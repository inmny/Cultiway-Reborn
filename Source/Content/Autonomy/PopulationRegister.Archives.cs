using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    private static readonly Dictionary<Type, string> progression = typeof(Persistence.CultivationSaveData).GetFields()
        .Where(f => Nullable.GetUnderlyingType(f.FieldType) != null)
        .ToDictionary(f => Nullable.GetUnderlyingType(f.FieldType), f => f.Name);

    private static bool? OwnsSystem(Cohort row, Type type)
    {
        if (type == null) return null;
        var saved = row.Contents();
        if (type == typeof(Components.Yao)) return saved?["yao"] != null;
        return progression.TryGetValue(type, out string key) ? saved?["cultivation"]?["data"]?[key] != null : null;
    }

    private sealed partial class Cohort
    {
        // 同一段只有一份扩展记录。改写时先拆出受影响的区间，绝不原地修改共享内容。
        public string Sections;
        public double? ArchivedAt;
        // 只允许合并从同一行拆出的差异。跨月或迁居后再比对完整的共享生活资料。
        public long SplitOrigin;
        internal void Rejoin(Census book)
        {
            if (SplitOrigin <= 0 || Person != 0 || Identity != null || PoisonTicks != 0) return;
            foreach (var peer in book.Residents)
            {
                if (peer == this || peer.Person != 0 || peer.Identity != null || peer.SplitOrigin != SplitOrigin ||
                    peer.Sections != Sections || peer.Year != Year || peer.Edition != Edition || peer.Subspecies != Subspecies ||
                    peer.Shortfall != Shortfall || peer.Hunger != Hunger || peer.SlowedUntil != SlowedUntil || peer.Wounds != Wounds ||
                    peer.PoisonTicks != 0 || peer.Wakan != Wakan || peer.Study != Study || peer.Rations / peer.People != Rations / People) continue;
                var merged = new List<Members>();
                foreach (var range in peer.Units.Concat(Units).OrderBy(run => run.First))
                {
                    if (merged.Count == 0 || merged.Last().End != range.First) merged.Add(range);
                    else
                    {
                        var last = merged.Last();
                        merged[merged.Count - 1] = new Members(last.First, last.Length + range.Length);
                    }
                }
                peer.Units = merged;
                peer.People += People;
                peer.Rations += Rations;
                peer.FamineRemainder += FamineRemainder;
                Units.Clear();
                People = 0;
                break;
            }
        }
        internal JObject CurrentSections() => ArchivedAt.HasValue ?
            PersonRecords.Advance(Contents(), World.world.getCurWorldTime() - ArchivedAt.Value) : Contents();
        [JsonIgnore] internal bool Invalid;
        [JsonIgnore] internal string ParsedSource;
        [JsonIgnore] internal JObject Parsed;

        internal JObject Contents()
        {
            string source = Identity ?? Sections;
            if (source == null) return null;
            if (ParsedSource == source) return Parsed;
            string text = Sections;
            if (Identity != null) Original().get(WorldSaveCoordinator.ActorDataKey, out text, "");
            Invalid = false;
            try
            {
                Parsed = string.IsNullOrEmpty(text) ? null : JObject.Parse(text)["sections"] as JObject;
                if (Parsed?["person"]?["data"] is JObject records)
                {
                    foreach (var field in records.Properties().ToArray())
                        if (field.Value is JObject value) field.Value = PersonRecords.Upgrade(field.Name, value);
                }
            }
            catch (Exception error) when (error is JsonException or System.IO.InvalidDataException or SaveVersionTooNewException or FormatException or OverflowException)
            {
                Invalid = true;
                Parsed = null;
                ModClass.I.WorldSaves.LastReport.Skip("名册 " + Units[0].First, "人物组件", error.Message);
            }
            ParsedSource = source;
            return Parsed;
        }

        [JsonIgnore] private string originalSource;
        [JsonIgnore] private ActorData original;
        internal ActorData Original()
        {
            if (Identity == null) return null;
            if (originalSource != Identity)
            {
                original = JsonConvert.DeserializeObject<ActorData>(Identity, JsonHelper.read_settings);
                originalSource = Identity;
            }
            return original;
        }
    }

    /// <summary>按原始编号写入个人差异。相邻成员的种子、粮食和其他组件保持独立。</summary>
    internal static bool ChangePerson(City city, long first, int count, string key, IComponent value)
    {
        if (city?.isAlive() != true || World.world.cities.get(city.id) != city || count <= 0 || !PersonRecords.Known(key) ||
            value != null && PersonRecords.Key(value.GetType()) != key) return false;
        var book = Local(city);
        var row = book.Find(first);
        if (row == null || !row.Units.Any(range => first >= range.First && first <= range.End - count)) return false;
        var payload = (JObject)row.Contents()?.DeepClone() ?? new JObject();
        if (row.Invalid) return false;
        var items = payload["person"]?["data"] as JObject ?? new JObject();
        if (value == null) items.Remove(key);
        else items[key] = PersonRecords.Write(value);
        if (items.Count == 0) payload.Remove("person");
        else payload["person"] = new JObject { ["version"] = 1, ["data"] = items };
        string encoded = payload.Count == 0 ? null : SaveSectionRegistry<ActorExtend>.Pack(payload, ModClass.I.GetDeclaration().Version);
        if (row.Identity != null)
        {
            var data = JsonConvert.DeserializeObject<ActorData>(row.Identity, JsonHelper.read_settings);
            data.set(WorldSaveCoordinator.ActorDataKey, encoded ?? "");
            row.Identity = JsonConvert.SerializeObject(data, Compact);
        }
        else
        {
            if (row.People != count)
            {
                if (row.SplitOrigin == 0) row.SplitOrigin = row.IdAt(0);
                row = row.Extract(new List<Members> { new(first, count) });
                book.Residents.Add(row);
            }
            row.Sections = encoded;
            row.Rejoin(book);
        }
        Store(city, book);
        return true;
    }
}
