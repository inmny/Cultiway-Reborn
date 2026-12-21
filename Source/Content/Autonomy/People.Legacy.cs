using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using static Cultiway.Core.Chronicles.WorldChronicle;

namespace Cultiway.Content.Autonomy;

public static partial class People
{
    /// <summary>用同一视角查当前已保留的历史关系。时间为空时包括已出师、已故的传承。</summary>
    public static IEnumerable<(long Other, string Role, string Name)> FormerRelations(long id, int until = int.MaxValue)
    {
        var seen = new HashSet<(long, string)>();
        foreach (var link in ReadLinks(id, until))
            if (link.Other > 0 && link.Other != id && seen.Add((link.Other, link.Role == "Successor" ? "Student" : link.Role))) yield return link;
    }

    /// <summary>共同出生区间直接按偏移换算。见证人只有姓名、没有身份时不按同名拼接。</summary>
    private static IEnumerable<(long Other, string Role, string Name)> ReadLinks(long id, int until)
    {
        if (until == int.MaxValue && Ancestry.TryParents(id, out var parents))
        {
            yield return (parents.p1, "Parent", null);
            yield return (parents.p2, "Parent", null);
        }
        var ended = new HashSet<(long, string)>();
        var history = WorldChronicle.Book.Memories(id, until);
        // 截至某年只取当时仍在的契约与配偶。历代视角保留曾经的关系。
        foreach (var f in history.OrderByDescending(item => item.At.Time).ThenByDescending(item => item.Id))
        {
            long first = Chronicle.PersonId(f.Lead);
            if (f.Kind == "Contacts")
            {
                int offset = (int)(id - first);
                int delta = f.Values != null ? f.Values[offset] : BitConverter.ToInt32(Convert.FromBase64String(f.Subject),offset * sizeof(int));
                if (long.TryParse(f.Reason, out long basis)) yield return (basis + delta, "Associate", null);
                else if (delta != 0) yield return (id + delta, "Associate", null);
                continue;
            }
            if (f.Kind == "Descent")
            {
                foreach (var p in f.Parties.Skip(1))
                {
                    long parent = Chronicle.PersonId(p);
                    if (id >= first && id - first < f.Value)
                        yield return (parent + (f.Process == "paired" ? id - first : 0), "Parent", p.Name);
                    else if (f.Process == "paired" && id >= parent && id - parent < f.Value)
                        yield return (first + (id - parent), "Child", null);
                    else if (f.Process == "house" && parent == id)
                        for (int n = 0; n < f.Value; n++) yield return (first + n, "Child", null);
                }
            }
            if (f.Kind is not ("Kin" or "Bond" or "Unbond") || f.Parties.Count < 2) continue;
            var other = f.Parties[1];
            bool forward = first == id;
            var who = forward ? other : f.Lead;
            string role = forward ? other.Role : other.Role switch
            {
                "Teacher" => "Student",
                "Student" or "Successor" => "Teacher",
                "Parent" => "Child",
                "Child" => "Parent",
                "SpiritKeeper" => "SpiritCompanion",
                "SpiritCompanion" => "SpiritKeeper",
                _ => other.Role
            };
            long target = Chronicle.PersonId(who);
            if (until != int.MaxValue && role is "Partner" or "SpiritKeeper" or "SpiritCompanion")
            {
                if (!ended.Add((target, role)) || f.Kind == "Unbond") continue;
            }
            yield return (target, role, who.Name);
        }
        // 已结束的师承仍是传承，旧档中的原始拜师与出生记录也可作证。
        string key = Person(id);
        foreach (var f in WorldChronicle.Book.Read(key, 1024, until: until))
        {
            bool lead = f.Lead.Key == key;
            if (f.Kind is "JoinMaster" or "Graduate")
            {
                var teacher = f.Role("teacher");
                if (!lead && teacher.Key != key) continue;
                var other = lead ? teacher : f.Lead;
                yield return (Chronicle.PersonId(other), lead ? "Teacher" : "Student", other.Name);
            }
            if (f.Kind == "Born")
                foreach (var p in f.Parties)
                {
                    if (p.Role != "parent" || !lead && p.Key != key) continue;
                    var other = lead ? p : f.Lead;
                    yield return (Chronicle.PersonId(other), lead ? "Parent" : "Child", other.Name);
                }
        }
    }

    /// <summary>关系开始和结束各留一次证据，读取历史无需让原版重新结对。</summary>
    internal static void Relationship(Actor actor, long other, string role, bool ended)
    {
        if (!CanWrite(actor) || other <= 0 || other == actor.id) return;
        var person = new Witness(Person(other), World.world.units.get(other)?.data?.name, role);
        WorldChronicle.Book.Remember(new Fact(Stamp(actor), ended ? "Unbond" : "Bond", new[] { ActorRef(actor), person }), Chronicle.Retention.Lineage);
    }

    /// <summary>只查本人有证据的传承和器物。身后发生的事归到后人或物件的真实主人。</summary>
    public static Fact[] Legacy(long id)
    {
        var departed = Departure(id);
        if (departed == null) return Array.Empty<Fact>();
        var book = WorldChronicle.Book;
        var targets = new HashSet<string>();
        foreach (var link in FormerRelations(id))
        {
            if (link.Role is "Child" or "Student" or "Successor") targets.Add(Person(link.Other));
            if (targets.Count >= 128) break;
        }
        var items = new HashSet<string>();
        foreach (var fact in book.Read(Person(id), 1024))
            if (fact.Lead.Key == Person(id) && fact.At.Time <= departed.At.Time && fact.Kind is "Forge" or "Compose" or "Create" or "Improve")
                foreach (var party in fact.Parties)
                    if (party.Role is "item" or "work") items.Add(party.Key);
        var result = new SortedDictionary<long, Fact>();
        foreach (string key in targets.Concat(items))
            foreach (var fact in book.Read(key, 128, since: departed.At.Year))
            {
                if (fact.At.Time <= departed.At.Time) continue;
                if (items.Contains(key) || fact.Lead.Key == key && fact.Kind is "Found" or "Succeed" or "Advance" or "Family" or "Compose" or "Create")
                    result[fact.Id] = fact;
            }
        return result.Values.Reverse().Take(256).ToArray();
    }
}
