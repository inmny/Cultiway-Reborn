using System;
using System.Collections.Generic;
using Cultiway.Core.Testing;
using Cultiway.Utils.Extension;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Testing;

/// <summary>实验期间按当前归属和地点取倍率。每条规则匹配一个范围，后声明的同级规则优先。</summary>
internal sealed class ExperimentRules
{
    /// <summary>支持倍率的真实业务入口。</summary>
    private static readonly HashSet<string> Supported = new()
    {
        "gain", "supply", "practice", "opportunity", "wait", "work", "study", "period", "growth"
    };

    private readonly Dictionary<string, List<Rule>> byKind = new();
    private readonly ExperimentSession session;
    private sealed class Rule(float value, string species, long city, long sect, long actor, int[] area)
    {
        internal readonly float Value = value;
        internal readonly string Species = species;
        internal readonly long City = city;
        internal readonly long Sect = sect;
        internal readonly long Actor = actor;
        internal readonly int[] Area = area;
        internal int Priority => Actor > 0 ? 5 : Sect > 0 ? 4 : City > 0 ? 3 : Area != null ? 2 : Species != null ? 1 : 0;

        internal bool Matches(Actor who)
        {
            if (Actor > 0 && who.id != Actor || Species != null && who.asset.id != Species || City > 0 && who.city?.id != City)
                return false;
            if (Sect > 0 && (!who.TryGetExtend(out var owner) || owner.sect?.id != Sect)) return false;
            var tile = who.current_tile;
            return Area == null || tile != null && tile.x >= Area[0] && tile.y >= Area[1] && tile.x <= Area[2] && tile.y <= Area[3];
        }
    }

    /// <summary>先校验全部干预项，再允许开始游戏。按入口预分组，运行期间只检查匹配的规则。</summary>
    internal ExperimentRules(ExperimentSession session, JArray rules)
    {
        this.session = session;
        if (rules == null) return;
        foreach (JObject row in rules)
        {
            foreach (var field in row.Properties())
                if (field.Name is not ("kind" or "value" or "actor" or "sect" or "city" or "area" or "species"))
                    throw new ArgumentException("未知干预范围 " + field.Name);
            string kind = (string)row["kind"];
            float value = (float?)row["value"] ?? 0;
            if (!Supported.Contains(kind) || !(value >= 1 && value <= 1000))
                throw new ArgumentException($"未知实验入口或倍率超出 1 到 1000 的范围 {kind}");
            var rule = new Rule(value, (string)row["species"], (long?)row["city"] ?? 0, (long?)row["sect"] ?? 0,
                (long?)row["actor"] ?? 0, row["area"]?.ToObject<int[]>());
            if (rule.Actor < 0 || rule.City < 0 || rule.Sect < 0 || rule.Area != null &&
                (rule.Area.Length != 4 || rule.Area[0] > rule.Area[2] || rule.Area[1] > rule.Area[3]))
                throw new ArgumentException("实验范围无效");
            if (!byKind.TryGetValue(kind, out var list)) byKind[kind] = list = new();
            list.Add(rule);
        }
    }

    /// <summary>从可用的规则里选一个，保留实际使用计数。</summary>
    internal float Resolve(string kind, Actor actor)
    {
        if (actor == null || !byKind.TryGetValue(kind, out var list)) return 1;
        Rule selected = null;
        foreach (var rule in list)
            if ((selected == null || rule.Priority >= selected.Priority) && rule.Matches(actor)) selected = rule;
        if (selected == null) return 1;
        session.Add("rate." + kind);
        return selected.Value;
    }
}
