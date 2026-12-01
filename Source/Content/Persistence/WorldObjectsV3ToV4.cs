using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cultiway.Core.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Persistence;

/// <summary>去掉旧粒子资料，并为旧藏影补上明确的画面标记。</summary>
internal sealed class WorldObjectsV3ToV4 : ISaveMigration
{
    public int FromVersion => 3;

    public JObject Apply(JObject data)
    {
        if (data.GetValue("Objects", StringComparison.OrdinalIgnoreCase) is not JArray objects) return data;
        var holders = new HashSet<(string Status, string Actor)>();
        foreach (JObject record in objects.OfType<JObject>())
        {
            string actor = record.Value<string>("Id");
            string parts = record.Value<string>("Parts");
            if (actor?.StartsWith("actor:", StringComparison.Ordinal) != true ||
                parts?.Contains("\"link.status\"") != true) continue;
            if (ParseParts(parts)?["sections"]?["link.status"]?["data"]?["Values"] is not JArray links) continue;
            foreach (JObject link in links.OfType<JObject>())
                if (link["status"] is JValue { Type: JTokenType.String } status)
                    holders.Add(((string)status, actor));
        }

        foreach (JObject record in objects.OfType<JObject>())
        {
            string parts = record.Value<string>("Parts");
            if (parts == null || !parts.Contains("\"status.particle\"") && !parts.Contains("\"Concealed\"")) continue;
            JObject root = ParseParts(parts);
            if (root?["sections"] is not JObject sections) continue;
            if (sections.Remove("status.particle"))
            {
                record["Parts"] = root.ToString(Formatting.None);
                continue;
            }

            if (sections["status.veil-appearance"] != null ||
                sections["status"]?["data"]?["Value"] is not JObject value ||
                value.Value<string>("id") != nameof(StatusEffects.Concealed)) continue;
            JToken source = value["SourceActorId"];
            if (source == null && value["Source"] is JObject savedSource && savedSource.Value<string>("Kind") == "actor")
                source = savedSource["Id"];
            if (source is not JValue { Type: JTokenType.Integer } number) continue;
            string actor = "actor:" + Convert.ToString(number.Value, CultureInfo.InvariantCulture);
            if (!holders.Contains((record.Value<string>("Id"), actor))) continue;

            sections["status.veil-appearance"] = new JObject
            {
                ["version"] = 1,
                ["data"] = new JObject { ["Value"] = new JObject() }
            };
            record["Parts"] = root.ToString(Formatting.None);
        }
        return data;
    }

    private static JObject ParseParts(string json)
    {
        try { return JObject.Parse(json); }
        // 交回原有物件恢复流程报告坏记录，其他物件仍可转换。
        catch (JsonReaderException) { return null; }
    }
}
