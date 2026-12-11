using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Persistence;

/// <summary>把原有形成状态的数值转为盾量、回响次数和轮转进度。</summary>
internal sealed class WorldObjectsV4ToV5 : ISaveMigration
{
    /// <summary>转换前的世界物件版本。</summary>
    public int FromVersion => 4;

    /// <summary>转换已有状态。旧编辑器造出的空凝元状态不能变成一次真实蓄势。</summary>
    public JObject Apply(JObject data)
    {
        if (data.GetValue("Objects", StringComparison.OrdinalIgnoreCase) is not JArray objects) return data;
        var emptyCharges = new HashSet<string>(StringComparer.Ordinal);
        foreach (JObject record in objects.OfType<JObject>().ToArray())
        {
            if (!TryReadParts(record, out JProperty parts, out JObject document, out JObject sections) ||
                (string)sections["status"]?["data"]?["Value"]?["id"] is not string id) continue;
            JToken progress = sections["status.formation"]?["data"]?["Value"];
            switch (id)
            {
                case "CoreFormationState_earth":
                    sections["status.formation-ward"] = Part(new JObject { ["Remaining"] = SavedNumber(progress?["value"]) });
                    sections.Remove("life.duration");
                    break;
                case "CoreFormationState_condensed":
                    if (progress?["charges"] is not JValue { Value: long charges } || charges <= 0)
                    {
                        emptyCharges.Add((string)record["Id"]);
                        record.Remove();
                        continue;
                    }
                    sections.Remove("life.duration");
                    break;
                case "CoreFormationState_spirit_platform":
                    sections["status.formation-echoes"] = Part(new JObject { ["Remaining"] = SavedNumber(progress?["charges"]) });
                    break;
                case "CoreFormationState_five_phase":
                    sections["status.formation-phase"] = Part(new JObject
                    {
                        ["Element"] = SavedNumber(progress?["phase"]),
                        ["UntilNextElement"] = SavedNumber(progress?["auxiliary_timer"]),
                        ["HitCooldown"] = SavedNumber(progress?["secondary_value"])
                    });
                    break;
                case "CoreFormationState_sword_embryo":
                case "CoreFormationState_primal_body":
                    break;
                default:
                    continue;
            }
            sections.Remove("status.formation");
            parts.Value = document.ToString(Formatting.None);
        }
        if (emptyCharges.Count == 0) return data;
        foreach (JObject record in objects.OfType<JObject>())
        {
            if (!TryReadParts(record, out JProperty parts, out JObject document, out JObject sections) ||
                sections["link.status"]?["data"]?["Values"] is not JArray statuses) continue;
            foreach (JObject relation in statuses.OfType<JObject>().Where(link => emptyCharges.Contains((string)link["status"])).ToArray())
                relation.Remove();
            parts.Value = document.ToString(Formatting.None);
        }
        return data;
    }

    /// <summary>读取物件内部独立编号的资料段。</summary>
    private static bool TryReadParts(JObject record, out JProperty parts, out JObject document, out JObject sections)
    {
        parts = record.Property("Parts", StringComparison.OrdinalIgnoreCase);
        document = null;
        sections = null;
        if ((string)parts?.Value is not string json || string.IsNullOrEmpty(json)) return false;
        try { document = JObject.Parse(json); }
        catch (JsonReaderException) { return false; }
        sections = document["sections"] as JObject;
        return sections != null;
    }

    /// <summary>保留旧数值，缺少时使用零。具体类型由对应组件读入时检查。</summary>
    private static JToken SavedNumber(JToken value) => value?.DeepClone() ?? new JValue(0);

    /// <summary>沿用普通组件资料段的版本和字段外壳。</summary>
    private static JObject Part(JObject value) => new()
    {
        ["version"] = 1,
        ["data"] = new JObject { ["Value"] = value }
    };
}
