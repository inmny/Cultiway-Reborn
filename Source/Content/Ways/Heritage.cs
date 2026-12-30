using Cultiway.Content.Components;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal static partial class Ways
{
    /// <summary>旁听时只记师门和原卷，实际交替与实战仍由受者亲自完成。</summary>
    internal static void Receive(ActorExtend owner, WayText text, string key)
    {
        var ledger = Write(owner);
        var bond = ledger.Tie(text.First, text.Second);
        if (bond == null)
        {
            Credit(ledger, text.First, 0);
            Credit(ledger, text.Second, 0);
            bond = new WayBond { First = text.First, Second = text.Second };
            ledger.Links.Add(bond);
        }

        if (bond.Written == null && (bond.Guide == null || bond.Generation < text.Generation))
        {
            bond.Guide = key;
            bond.Generation = text.Generation;
            bond.Teacher = text.Author;
            bond.Founder = text.Founder;
            bond.AtReading = bond.Worked;
        }

        if (owner.sect != null)
            foreach (var page in StudyNotes.Read(owner))
                if (page.Key == key)
                {
                    Tradition.Record(owner.sect, page, owner.Base.id, true);
                    break;
                }

        ActorChronicle.Add(owner.Base, "WayRead", text.Left + " · " + text.Right, rank: text.Generation);
    }

    /// <summary>每份原典有一次独立定稿机会，选择当前最有把握的那一门。</summary>
    internal static bool WriteBook(ActorExtend owner, bool commit)
    {
        if (owner == null || Read(owner) is not { Links.Count: > 0 } ledger || ledger.Scars > 0 ||
            ledger.Stress >= 62) return false;
        foreach (var bond in ledger.Links)
        {
            if (bond.Depth < 3 || bond.Written != null) continue;
            var first = WaySource.Resolve(owner, bond.First);
            var second = WaySource.Resolve(owner, bond.Second);
            if (first.Path == null || second.Path == null) continue;
            if (!Scholarship.ComposeWays(owner, new WayMatch(bond, first, second), commit)) continue;
            if (commit)
            {
                ledger.CanWrite =
                    ledger.Links.Exists(p => p.Written == null && p.Depth >= 3 && p.Worked - p.AtReading >= 3);
                if (owner.sect != null) Scholarship.Lodge(owner, bond);
            }

            return true;
        }

        return false;
    }

    /// <summary>真正开山或继位后才可投卷入阁。普通换工不反复抄写。</summary>
    internal static void Found(Sect sect, Actor actor, Sect.Transition phase)
    {
        if (phase == Sect.Transition.Ended || actor?.data == null || !actor.TryGetExtend(out var owner) ||
            Read(owner) is not { } ledger) return;
        WriteBook(owner, true);
        foreach (var bond in ledger.Links)
            if (bond.Written != null)
                Scholarship.Lodge(owner, bond);
    }
}