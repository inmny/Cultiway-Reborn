using System.Linq;
using System.Collections.Generic;
using Cultiway.Core.Progression;
using Newtonsoft.Json;
using Cultiway.Core.Chronicles;

namespace Cultiway.Core;

/// <summary>旧人物存档与统一档案的读取入口。只有实际结算才写入，打开人物志只读。</summary>
internal static class ActorChronicle
{
    private const string Key = "cw.biography.v1";

    /// <summary>记录稳定编号和当时的称呼。人物离世、术式失传后仍能读到旧事。</summary>
    internal sealed class Moment
    {
        public double Time { get; set; }
        public string Kind { get; set; }
        public string Subject { get; set; }
        public string Name { get; set; }
        public int Rank { get; set; }
        public long Person { get; set; }
    }

    internal static List<Moment> Legacy(ActorData data)
    {
        data.get(Key, out string json);
        if (string.IsNullOrEmpty(json)) return new();
        try
        {
            return JsonConvert.DeserializeObject<List<Moment>>(json) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    /// <summary>相同目标的不同尝试保留证据，在阅读时合叙。</summary>
    internal static void Add(Actor actor, string kind, string subject = null, string name = null, int rank = 0, Actor person = null, string reason = null)
    {
        if (!WorldChronicle.CanWrite(actor)) return;
        var parties = WorldChronicle.Context(actor);
        if (person?.data != null) parties.Add(WorldChronicle.ActorRef(person, "teacher"));
        if (kind is "Study" or "Create" && !string.IsNullOrEmpty(subject))
            parties.Add(new Witness((kind == "Study" ? "book:" : "spell:") + subject, name, "work"));
        if (kind is "Granted" or "Failed" or "Advance")
        {
            var system = ProgressionService.RegisteredCultisyses.FirstOrDefault(p => p.id == subject);
            if (system != null && rank >= 0 && rank < system.LevelNumber)
                parties.Add(new Witness("level:" + subject + "/" + rank, system.GetLevelName(rank), "level"));
        }
        string process = kind switch
        {
            "Advance" or "Failed" => $"advance/{actor.id}/{subject}",
            "JoinMaster" or "Graduate" or "Study" when person?.data != null => $"teaching/{person.id}/{actor.id}",
            _ => null
        };
        WorldChronicle.Book.Append(new Fact(WorldChronicle.Stamp(actor), kind, parties.ToArray(), subject, rank,
            process, major: kind is "Advance" or "Granted" or "Create" or "JoinMaster" or "Graduate" or "Mandate" or "Relic" or "Succession", reason: reason));
    }

    /// <summary>恢复数据时没有新突破，正式进阶提交会注明自然突破或直接授予。</summary>
    internal static void OnProgression(ProgressionCommittedEvent change)
    {
        if (change.Kind != ProgressionKind.Major || change.ToLevel <= change.FromLevel) return;
        Add(change.Actor.Base, change.Mode == ProgressionMode.Grant ? "Granted" : "Advance",
            change.Cultisys.id, rank: change.ToLevel);
        Content.Autonomy.People.Remember(change.Actor.Base, change.Cultisys.GetLevelName(change.ToLevel));
    }
}
