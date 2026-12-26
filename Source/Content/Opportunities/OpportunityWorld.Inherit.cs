using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Chronicles;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Skills.Components;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>同一原主和地点贯穿显露、得器和传承，史册可以追溯到最初的门址。</summary>
    private static long RecordSite(Site site, Actor actor, string kind)
    {
        if (!WorldChronicle.Active) return 0;
        var parties = actor == null ? new List<Witness>() : WorldChronicle.Context(actor);
        if (site.Founder > 0) parties.Add(new Witness(WorldChronicle.Person(site.Founder), site.Name, "founder"));
        parties.Add(site.Lot > 0 ? new Witness("harvest:" + site.Lot, site.Name, "place") : new Witness("estate:" + site.Id, site.Name, "estate"));
        var tile = site.Ground;
        var stamp = actor == null ? new HistoryStamp(World.world.getCurWorldTime(),
            WorldCalendar.Year(World.world.getCurWorldTime()), x: tile.x, y: tile.y) : WorldChronicle.Stamp(actor);
        var links = actor != null && site.Revealed > 0 && site.Revealed <= WorldChronicle.Book.Total
            ? new[] { new HistoryLink(site.Revealed, HistoryRelation.Inheritance) } : null;
        Current.PublicEvent(site, actor, kind);
        return WorldChronicle.Book.Append(new Fact(stamp, kind, parties.ToArray(), site.Name,
            site.Rank, "estate/" + site.Id, major: true, links: links)).Id;
    }

    internal Site Active(long space)
    {
        foreach (var site in Sites.Values)
            if (site.Space == space && site.Published && (!site.Closed || !site.Finished && site.ChaseUntil > 0)) return site;
        return null;
    }

    /// <summary>资格在抽取前过滤。实物和原主心得独立结算，原本已经熟知的知识不算新得。</summary>
    internal void Resolve(Site site)
    {
        if (site.Closed || site.Space <= 0) return;
        var manager = ModClass.I.SubWorldManager;
        var people = site.Present.Where(p => p.Base.isAlive() && p.Base.hasHealth() &&
            site.Effort.TryGetValue(p.Base.id, out var work) && work >= 2 &&
            manager.TryGetVisitor(p.Base.id, out var space, out _) && space == site.Space).ToArray();
        if (people.Length == 0) return;
        site.Participants = people.Length;
        var book = string.IsNullOrEmpty(site.Book) ? null : Libraries.Manager.CultibookLibrary.get(site.Book);
        bool CanStudy(ActorExtend person) =>
            book != null && person.GetMaster(book) < Math.Min(50, site.Mastery * .5f) ||
            site.Spell != null && LearnedSpellV4Abilities.IsRecipe(site.Spell) &&
            !person.GetLearnedSkillsInOrder().Any(s => !s.IsNull && s.TryGetComponent(out SkillContainer skill) &&
                skill.SkillEntityAssetID == site.Spell);

        ActorExtend Select(int channel, Func<ActorExtend, bool> eligible, Func<ActorExtend, bool> award)
        {
            // 履约一方仅在约定的受领人确实在场且合格时让出该项。两项权益仍各只交付一次。
            var qualified = people.Where(eligible).OrderBy(p => p.Base.id).ToArray();
            var entrants = qualified.Where(p =>
            {
                var agreement = site.Ally(p.Base.id);
                if (agreement == null) return true;
                long intended = channel == 1 ? agreement.Bearer : agreement.Reader;
                return intended == p.Base.id || !qualified.Any(other => other.Base.id == intended);
            }).ToArray();
            if (entrants.Length == 0) return null;
            if (entrants.Length == 1) return award(entrants[0]) ? entrants[0] : null;
            var bids = new FortuneBid[entrants.Length];
            var chances = new Fortune[entrants.Length];
            for (int i = 0; i < entrants.Length; i++)
            {
                var person = entrants[i];
                long id = person.Base.id;
                double weight = 1 + .12 * LearnedSpellV4Abilities.StudyLevel(person) + Math.Min(.5, site.Contribution(id) * .05);
                if (Element(person) == site.Element) weight *= 1.5;
                chances[i] = new Fortune(person, FortuneUse.Inherit);
                bids[i] = new FortuneBid(id, weight, chances[i].Influence);
            }
            int selected = AwardIndex(bids, chances, site.Space, site.Id, channel, i => award(entrants[i]), out bool changed);
            if (selected < 0) return null;
            if (changed) site.Reversals++;
            return entrants[selected];
        }

        var receiver = site.HasItem ? Select(1, _ => true, p => Deliver(site, p)) : null;
        if (receiver != null) RecordSite(site, receiver.Base, "Relic");
        var heir = Select(2, CanStudy, p => Teach(site, p));
        if (heir != null)
        {
            site.Heir = heir.Base.id;
            if (Sponsor(site.Heir, site.Ground, site.Element, site.Name, site.Id))
                ActorChronicle.Add(heir.Base, "Mandate", site.Name);
            RecordSite(site, heir.Base, "Succession");
        }
        site.Closed = !site.HasItem;
        if (site.Closed)
        {
            site.EndMonth = FortuneWorld.Current.Month;
            BeginDispute(site, people);
        }
    }
    /// <summary>候选人与实际交付共用同一分位。交付失败不付费，偏转发生时只让受益者或失运者付一次。</summary>
    private static int AwardIndex(IReadOnlyList<FortuneBid> bids, IReadOnlyList<Fortune> chances,
        long space, long source, int channel, Func<int, bool> commit, out bool changed)
    {
        var result = FortuneBid.Rank(bids, World.world.map_stats.life_dna, space, source, channel);
        int selected = -1, neutral = -1;
        changed = false;
        for (int i = 0; i < bids.Count; i++)
        {
            if (bids[i].Person == result.Selected) selected = i;
            if (bids[i].Person == result.Neutral) neutral = i;
        }
        if (selected < 0) return -1;
        // 交付会产生学习、分采和供给回执。价款尚未结清时不准这些回执开启第二次抽签。
        using var deferred = Current.AfterAward();
        if (!commit(selected)) return -1;
        changed = selected != neutral;
        int payer = chances[selected].Influence > 0 ? selected : neutral;
        for (int i = 0; i < chances.Count; i++) chances[i].Settle(changed && i == payer);
        return selected;
    }

    private static bool Teach(Site site, ActorExtend person)
    {
        var book = string.IsNullOrEmpty(site.Book) ? null : Libraries.Manager.CultibookLibrary.get(site.Book);
        bool learned = site.Spell != null && LearnedSpellV4Abilities.TryLearn(person, site.Spell);
        if (book != null && site.Mastery > 0 && person.GetMaster(book) < Math.Min(50, site.Mastery * .5f))
        {
            float mastery = Math.Min(50, site.Mastery * .5f);
            if (person.GetMainCultibook() == null)
            {
                person.SetMainCultibook(book);
                person.AddMainCultibookMastery(mastery);
            }
            person.Master(book, mastery);
            learned = true;
        }
        return learned;
    }
}
