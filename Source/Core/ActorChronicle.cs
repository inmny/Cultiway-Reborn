using System.Collections.Generic;
using Cultiway.Core.Progression;
using Newtonsoft.Json;

namespace Cultiway.Core;

/// <summary>人物随原版单位存档的近期大事。只有实际结算才写入，打开人物志只读。</summary>
internal static class ActorChronicle
{
    private const string Key = "cw.biography.v1";
    private const int Limit = 48;

    /// <summary>记录稳定编号和当时的称呼。人物离世、术式失传后仍能读到旧事。</summary>
    internal sealed class Moment
    {
        public double Time;
        public string Kind;
        public string Subject;
        public string Name;
        public int Rank;
        public long Person;
    }

    internal static List<Moment> Read(Actor actor)
    {
        actor.data.get(Key, out string json);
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

    /// <summary>重复传授同一功法、连续尝试同一瓶颈只保留最近一次。</summary>
    internal static void Add(Actor actor, string kind, string subject = null, string name = null, int rank = 0, Actor person = null)
    {
        if (actor?.data == null || World.world == null) return;
        var entries = Read(actor);
        if (kind is "Study" or "Failed")
            entries.RemoveAll(x => x.Kind == kind && x.Subject == subject && x.Rank == rank && x.Person == (person?.id ?? 0));
        entries.Add(new Moment { Time = World.world.getCurWorldTime(), Kind = kind, Subject = subject,
            Name = name ?? person?.getName(), Rank = rank, Person = person?.id ?? 0 });
        if (entries.Count > Limit) entries.RemoveRange(0, entries.Count - Limit);
        actor.data.set(Key, JsonConvert.SerializeObject(entries, Formatting.None));
    }

    /// <summary>恢复数据时没有新突破，正式进阶提交会注明自然突破或直接授予。</summary>
    internal static void OnProgression(ProgressionCommittedEvent change)
    {
        if (change.Kind != ProgressionKind.Major || change.ToLevel <= change.FromLevel) return;
        Add(change.Actor.Base, change.Mode == ProgressionMode.Grant ? "Granted" : "Advance",
            change.Cultisys.id, rank: change.ToLevel);
    }
}
