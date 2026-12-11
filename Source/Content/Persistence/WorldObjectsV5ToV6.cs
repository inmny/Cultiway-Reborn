using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Persistence;

/// <summary>把旧形成状态中的被动进度移到实际持有人名下，再删除对应的状态记录和关系。</summary>
internal sealed class WorldObjectsV5ToV6 : ISaveMigration
{
    /// <summary>转换前的世界物件版本。</summary>
    public int FromVersion => 5;

    /// <summary>按物件编号找到旧状态，再按同一位施加者和持有人之间的关系搬运进度。</summary>
    public JObject Apply(JObject data)
    {
        if (data.GetValue("Objects", StringComparison.OrdinalIgnoreCase) is not JArray objects) return data;
        var retired = new Dictionary<string, PassivePart>(StringComparer.Ordinal);
        foreach (JObject record in objects.OfType<JObject>().ToArray())
        {
            string objectId = (string)record["Id"];
            var parts = record.Property("Parts", StringComparison.OrdinalIgnoreCase);
            if (objectId == null || parts?.Value.Type != JTokenType.String ||
                !((string)parts.Value).Contains("CoreFormationState_") ||
                ReadParts(parts)?["sections"] is not JObject sections ||
                sections["status"]?["data"]?["Value"] is not JObject status) continue;
            string effect = (string)status["id"];
            string destination = effect switch
            {
                "CoreFormationState_balanced" => "formation.adaptation",
                "CoreFormationState_reservoir" => "formation.reserve",
                "CoreFormationState_vital" => "formation.recovery",
                "CoreFormationState_dragon" or "CoreFormationState_dragon_aspect" => "formation.dragon",
                _ => null
            };
            if (destination == null) continue;
            long source = ReadId(status["SourceActorId"]);
            if (source == 0 && status["Source"] is JObject oldSource && (string)oldSource["Kind"] == "actor")
                source = ReadId(oldSource["Id"]);
            var limit = sections["life.duration"]?["data"]?["Value"]?["value"];
            bool active = limit == null || ReadNumber(sections["life.elapsed"]?["data"]?["Value"]?["value"]) < ReadNumber(limit);
            JObject value = active && sections["status.formation"]?["data"]?["Value"] is JObject progress
                ? ConvertProgress(effect, progress) : null;
            retired.Add(objectId, new PassivePart(source, destination, value));
            record.Remove();
        }
        if (retired.Count == 0) return data;
        foreach (JObject record in objects.OfType<JObject>())
        {
            var parts = record.Property("Parts", StringComparison.OrdinalIgnoreCase);
            if (parts?.Value.Type != JTokenType.String || !((string)parts.Value).Contains("link.status")) continue;
            JObject document = ReadParts(parts);
            if (document?["sections"] is not JObject sections ||
                sections["link.status"]?["data"]?["Values"] is not JArray relations) continue;
            string id = (string)record["Id"];
            long owner = id != null && id.StartsWith("actor:", StringComparison.Ordinal) && long.TryParse(id.Substring(6), out long number)
                ? number : 0L;
            bool changed = false;
            foreach (JObject relation in relations.OfType<JObject>().ToArray())
            {
                if ((string)relation["status"] is not string key || !retired.TryGetValue(key, out PassivePart progress)) continue;
                if (owner > 0 && owner == progress.Source && progress.Value != null && sections[progress.Section] == null)
                    sections[progress.Section] = new JObject
                    {
                        ["version"] = 1, ["data"] = new JObject { ["Value"] = progress.Value.DeepClone() }
                    };
                relation.Remove();
                changed = true;
            }
            if (changed) parts.Value = document.ToString(Formatting.None);
        }
        return data;
    }

    /// <summary>旧表中只取各被动实际使用的字段，空余额与层数无需保存。</summary>
    private static JObject ConvertProgress(string effect, JObject old)
    {
        float value = ReadNumber(old["value"]);
        long counter = ReadId(old["counter"]);
        long phase = ReadId(old["phase"]);
        return effect switch
        {
            "CoreFormationState_balanced" when counter > 0 && phase > 0 => new JObject
            {
                ["Element"] = phase - 1, ["ConsecutiveHits"] = counter, ["Reduction"] = value
            },
            "CoreFormationState_reservoir" when value > 0f => new JObject { ["Wakan"] = value },
            "CoreFormationState_vital" when value > 0f => new JObject
            {
                ["RemainingHealth"] = value,
                ["WaitRemaining"] = ReadNumber(old["auxiliary_timer"]),
                ["RecoveryRemaining"] = ReadNumber(old["secondary_value"])
            },
            "CoreFormationState_dragon" or "CoreFormationState_dragon_aspect" when counter > 0 => new JObject
            {
                ["EffectId"] = effect == "CoreFormationState_dragon" ? "dragon" : "dragon_aspect", ["Stacks"] = counter
            },
            _ => null
        };
    }

    /// <summary>读取旧物件的资料段，损坏的独立物件继续由常规恢复报告处理。</summary>
    private static JObject ReadParts(JProperty parts)
    {
        try { return JObject.Parse((string)parts.Value); }
        catch (JsonReaderException) { return null; }
    }

    /// <summary>旧档以整数保存人物编号、层数和连续次数。</summary>
    private static long ReadId(JToken token) => token is JValue { Value: long value } ? value : 0L;

    /// <summary>旧数值可能由世界存档写成整数或小数。</summary>
    private static float ReadNumber(JToken token) => (token as JValue)?.Value switch
    {
        long integer => integer,
        double number => (float)number,
        _ => 0f
    };

    /// <summary>迁移时使用的原来源、独立资料段编号和实际进度。</summary>
    private readonly struct PassivePart(long source, string section, JObject value)
    {
        internal readonly long Source = source;
        internal readonly string Section = section;
        internal readonly JObject Value = value;
    }
}
