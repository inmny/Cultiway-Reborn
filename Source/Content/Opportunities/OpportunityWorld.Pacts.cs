using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Coordination;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Components;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    internal sealed class Pact
    {
        public long Bearer, Reader, Defector;
        public bool Settled;
        internal long Partner(long id) => id == Bearer ? Reader : id == Reader ? Bearer : 0;
    }

    internal sealed partial class Site
    {
        /// <summary>地表采收批号。零表示洞天，原件与暂存共用世界物件索引。</summary>
        public long Lot;
        public int Shares, NaturalCode;
        public Prize YieldKind;
        public List<Pact> Agreements = new();
        public Dictionary<long, double> Service = new();
        public long Raider, Target;
        public double ChaseUntil;
        public bool Finished;
        internal Pact Ally(long id) => Agreements.Find(a => a.Defector == 0 && a.Partner(id) > 0);
        internal double Contribution(long id) => Math.Min(8, Effort.GetValueOrDefault(id)) + Math.Min(4, Service.GetValueOrDefault(id));
    }

    public Dictionary<long, int> Reputation = new();
    // 战斗判断只读已发布的快照。换图随世界丢弃，不通过原版仇恨列表把临时敌意变成世仇。
    private volatile Dictionary<long, Side> sides = new();
    private readonly struct Side(long site, long leader, long partner, long opponent, long other)
    {
        internal readonly long Site = site, Leader = leader, Partner = partner, Opponent = opponent, Other = other;
    }

    internal static int Relation(long source, long target)
    {
        var table = Current.sides;
        if (table.Count == 0 || !table.TryGetValue(source, out var side) ||
            !table.TryGetValue(target, out var other) || side.Site != other.Site) return 0;
        if (side.Partner == target) return 1;
        return side.Opponent == target || side.Other == target ? -1 : 0;
    }

    internal static bool PresentAt(Site site, long id)
    {
        var manager = ModClass.I.SubWorldManager;
        if (site.Lot == 0) return manager.TryGetVisitor(id, out long where, out _) && where == site.Space;
        var actor = World.world.units.get(id);
        return actor?.current_tile != null && actor.isAlive() && actor.hasHealth() && !manager.IsAway(actor) &&
            Math.Abs(actor.current_tile.x - site.Ground.x) + Math.Abs(actor.current_tile.y - site.Ground.y) <= 24;
    }

    internal void Publish(Site site)
    {
        var snapshot = new Dictionary<long, Side>(sides);
        foreach (var old in sides)
            if (old.Value.Site == site.Id) snapshot.Remove(old.Key);
        if (!site.Finished && (!site.Closed || site.Raider > 0))
        {
            var attacker = site.Ally(site.Raider)?.Partner(site.Raider) ?? 0;
            var escort = site.Ally(site.Target)?.Partner(site.Target) ?? 0;
            foreach (long id in site.Visits.Keys)
            {
                if (!PresentAt(site, id)) continue;
                var pact = site.Ally(id);
                long partner = pact?.Partner(id) ?? 0;
                if (partner != 0 && !PresentAt(site, partner)) partner = 0;
                bool attacking = id == site.Raider || id == attacker;
                bool defending = id == site.Target || id == escort;
                if (!attacking && !defending && partner == 0) continue;
                snapshot[id] = new Side(site.Id, pact?.Bearer ?? id, partner, attacking ? site.Target : defending ? site.Raider : 0,
                    attacking ? escort : defending ? attacker : 0);
            }
        }
        sides = snapshot;
    }

    internal Bargain Interest(Site site, ActorExtend actor)
    {
        var a = actor.Base;
        bool reckless = a.hasTrait("greedy") || a.hasTrait("deceitful");
        bool familiar = site.Spell == null || actor.GetLearnedSkillsInOrder().Any(s => !s.IsNull &&
            s.TryGetComponent(out SkillContainer spell) && spell.SkillEntityAssetID == site.Spell);
        var book = site.Book == null ? null : Libraries.Manager.CultibookLibrary.get(site.Book);
        bool newKnowledge = !familiar || book != null && actor.GetMaster(book) < Math.Min(50, site.Mastery * .5f);
        double health = Math.Max(.1, (double)a.getHealth() / Math.Max(1, a.getMaxHealth()));
        double weapon = site.HasItem || !site.Carried.IsNull ? actor.HasEquippedArtifacts() ? .65 : 1.4 : 0;
        if (site.Lot > 0)
        {
            // 可立即补足配方的原料比一般储备值钱，已经分过份额时边际收益下降。
            weapon = site.Reports.GetValueOrDefault(a.id);
            if (site.Heir == a.id) weapon *= .18;
        }
        if (reckless) weapon *= 1.6;
        return new Bargain(a.id, weapon, site.Shares > 1 ? weapon : newKnowledge ? 1.3 + PathSupport.Interest(actor,book) : 0,
            health * (1 + LearnedSpellV4Abilities.StudyLevel(actor)), .2 + Reputation.GetValueOrDefault(a.id) * .12, reckless);
    }

    /// <summary>在场择伴。偏好、分工、先前信用和共同威胁决定是否接受，不改变国家归属。</summary>
    internal void Negotiate(Site site, ActorExtend person)
    {
        if (site.Shares < 2 && (!site.HasItem || site.Spell == null && site.Book == null)) return;
        if (site.Ally(person.Base.id) != null) { Publish(site); return; }
        var me = Interest(site, person);
        double best = 0;
        Pact deal = null;
        foreach (var id in site.Visits.Keys)
        {
            if (id == me.Person || site.Ally(id) != null || !PresentAt(site, id) || World.world.units.get(id) is not { } actor || !actor.isAlive() ||
                SkillTargetRelationResolver.HasHostileRelation(actor, person.Base) ||
                SkillTargetRelationResolver.HasHostileRelation(person.Base, actor)) continue;
            var other = Interest(site, actor.GetExtend());
            double utility = me.Offer(other, 1 + site.Rank + site.Visits.Count * .25, out bool carry);
            // 已经到场且互不敌对的同道才可凭共同传承、共同证物增信。
            if (utility > 0 && Accord(person, actor.GetExtend(), site.Book)) utility += 1.5;
            if (utility <= best) continue;
            best = utility;
            if (site.Lot > 0) carry = true;
            deal = new Pact { Bearer = carry ? me.Person : id, Reader = carry ? id : me.Person };
        }
        if (deal == null) return;
        site.Agreements.Add(deal);
        Publish(site);
        RecordSite(site, person.Base, "Pact");
    }

    private sealed class ExpeditionGroups : ICoordinationGroupProvider, ICombatGroupProvider
    {
        public string Id => "cultiway.expedition";
        public bool UsesRoutMechanics => false;
        public bool TryResolveGroup(Actor actor, out CombatGroupKey key)
        {
            key = default;
            if (actor?.data == null || !Current.sides.TryGetValue(actor.id, out var side) || side.Partner == 0) return false;
            key = new CombatGroupKey(Id, side.Leader);
            return true;
        }
        public bool IsValid(in CoordinationGroupKey key) => Current.sides.TryGetValue(key.OwnerId, out var side) && side.Leader == key.OwnerId && side.Partner > 0;
        public bool Contains(in CoordinationGroupKey key, Actor actor) => actor?.data != null && Current.sides.TryGetValue(actor.id, out var side) && side.Leader == key.OwnerId;
        public void CollectMembers(in CoordinationGroupKey key, IList<Actor> output)
        {
            if (!IsValid(key)) return;
            var side = Current.sides[key.OwnerId];
            if (World.world.units.get(key.OwnerId) is { } lead && lead.isAlive()) output.Add(lead);
            if (Current.sides.ContainsKey(side.Partner) && World.world.units.get(side.Partner) is { } mate && mate.isAlive()) output.Add(mate);
        }
        public void CollectMembers(in CombatGroupKey key, IList<Actor> output) => CollectMembers(new CoordinationGroupKey(Id, key.OwnerId), output);
        public Actor ResolveLeader(in CoordinationGroupKey key) => World.world.units.get(key.OwnerId);
        public Actor ResolveLeader(in CombatGroupKey key) => World.world.units.get(key.OwnerId);
        public CombatDirective ResolveDefaultDirective(in CombatGroupKey key, Actor actor) => CombatDirective.Protect;
    }

    private static void RegisterGroups()
    {
        SkillTargetRelationResolver.FieldRelation = Relation;
        Core.SubWorlds.SubWorldManager.VisitorDeparted += (space, person) =>
        {
            var world = Current;
            if (world.sides.TryGetValue(person, out var side) && world.Sites.TryGetValue(side.Site, out var site) &&
                site.Space == space) world.Publish(site);
        };
        var provider = new ExpeditionGroups();
        CoordinatedActivityService.RegisterGroupProvider(provider);
        CombatWorldService.RegisterGroupProvider(provider, 120);
    }
}
