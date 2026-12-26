using System.Collections.Generic;
using System;
using System.Linq;
using Cultiway.Content.Extensions;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    internal sealed partial class Site
    {
        public int DroppedAt = -1;
        public double RecoverAfter;
        public long TakenBy;
        public int Strikes, Transfers;
    }

    // 同一承诺只能结算一次。未到场、拒绝接收与意外死亡不视为违约。
    private void Credit(long id, int delta)
    {
        int value = Math.Max(-5, Math.Min(5, Reputation.GetValueOrDefault(id) + delta));
        if (value == 0) Reputation.Remove(id);
        else if (Reputation.Count < 1024 || Reputation.ContainsKey(id)) Reputation[id] = value;
    }

    internal void BeginDispute(Site site, ActorExtend[] entrants)
    {
        var carrier = entrants.FirstOrDefault(p => site.Holds(p));
        if (carrier == null) { Finish(site); return; }
        var protection = site.Ally(carrier.Base.id);
        double power = Interest(site, carrier).Strength;
        double best = 0;
        ActorExtend raider = null;
        foreach (var person in entrants)
        {
            if (person == carrier || person.Base.hasTrait("pacifist")) continue;
            var bid = Interest(site, person);
            var pact = site.Ally(bid.Person);
            bool breaks = protection != null && pact == protection;
            if (breaks && (!bid.Ruthless || person.Base.hasTrait("honest"))) continue;
            double support = 0, guard = 0;
            foreach (var member in entrants)
            {
                if (member == carrier || member == person) continue;
                if (protection?.Partner(carrier.Base.id) == member.Base.id) guard = Interest(site, member).Strength;
                if (pact?.Partner(bid.Person) == member.Base.id) support = Interest(site, member).Strength;
            }
            double value = bid.Raid(power + guard, support, breaks);
            if (person.sect != null && person.sect == carrier.sect) value -= .6;
            if (person.Base.id == site.Heir) value -= .35;
            if (value <= best) continue;
            best = value; raider = person;
        }
        if (raider == null) { Finish(site); return; }
        site.Target = carrier.Base.id;
        site.Raider = raider.Base.id;
        if (protection?.Partner(site.Target) == site.Raider)
        {
            protection.Defector = site.Raider;
            Credit(site.Raider, -3);
            RecordSite(site, raider.Base, "Breach");
        }
        else RecordSite(site, raider.Base, "Raid");
        site.ChaseUntil = (site.Lot > 0 ? Core.Performance.SimulationTime.Now :
            ModClass.I.SubWorldManager.Get(site.Space).Clock.LocalTime) + 18;
        Publish(site);
    }

    /// <summary>只根据已确认的同场伤害计算掩护。足以使当前携带者失守的实伤才会掉落。</summary>
    internal void Contact(SubWorldRuntime space, Actor source, Actor target, int lost)
    {
        if (lost <= 0 || source?.data == null || target?.data == null || !sides.TryGetValue(source.id, out var side) ||
            !Sites.TryGetValue(side.Site, out var site) || site.Space != space.InstanceId ||
            Relation(source.id, target.id) >= 0 || site.Finished) return;
        if (LostGrip(site, source, target, lost)) Drop(site, space, target);
    }

    /// <summary>护送出力和失守只接受已确认的生命损失。</summary>
    private static bool LostGrip(Site site, Actor source, Actor target, int lost)
    {
        site.Strikes++;
        site.Service[source.id] = Math.Min(4, site.Service.GetValueOrDefault(source.id) + 4d * lost / Math.Max(1, target.getMaxHealth()));
        return target.id == site.Target && (lost * 6 >= target.getMaxHealth() || target.getHealth() * 2 <= target.getMaxHealth());
    }

    internal bool Drop(Site site, SubWorldRuntime space, Actor actor)
    {
        var manager = ModClass.I.SubWorldManager;
        if (actor?.data == null || !actor.isAlive() || !actor.hasHealth() || !site.Closed || site.Finished ||
            !manager.TryGetVisitor(actor.id, out long id, out long local) || id != site.Space || id != space.InstanceId ||
            !space.TryGetActor(local, out var body)) return false;
        var item = site.Carried;
        var owner = actor.GetExtend();
        if (!site.Holds(owner) || !Transferable(item) || owner.GetOperatingArtifacts().Contains(item)) return false;
        site.DroppedAt = body.GetComponent<SubWorldMovement>().CurrentTileIndex;
        site.RecoverAfter = space.Clock.LocalTime + 1.25;
        Seal(site, owner, item);
        return true;
    }

    internal bool PickUp(Site site, SubWorldRuntime space, Actor actor)
    {
        if (actor != null && actor.id == site.Target && space.Clock.LocalTime < site.RecoverAfter) return false;
        if (site.DroppedAt < 0 || !site.HasItem || !site.Closed || actor?.data == null || !actor.isAlive() || !actor.hasHealth() ||
            !ModClass.I.SubWorldManager.TryGetVisitor(actor.id, out long id, out long local) ||
            id != site.Space || id != space.InstanceId || !space.TryGetActor(local, out var body)) return false;
        if (!CanRecover(site, actor) || space.Animals.ContainsKey(local)) return false;
        var foot = body.GetComponent<Position>().value;
        if ((space.GetTileCenter(site.DroppedAt) - foot).sqrMagnitude > 2.25f) return false;
        Take(site, actor.GetExtend(), "Loot");
        site.DroppedAt = -1;
        site.TakenBy = actor.id;
        if (actor.id != site.Target)
        {
            site.Transfers++;
            RecordSite(site, actor, "Spoils");
        }
        return true;
    }

    private static bool CanRecover(Site site, Actor actor) =>
        site.Visits.ContainsKey(actor.id) || site.Raider == 0 && site.DroppedAt >= 0 &&
        actor.TryGetExtend(out var owner) && LearnedSpellV4Abilities.Available(owner);

    internal void Finish(Site site)
    {
        foreach (var pact in site.Agreements)
        {
            if (pact.Settled || pact.Defector != 0) continue;
            if (site.Keeper == pact.Bearer && site.Heir == pact.Reader)
            {
                pact.Settled = true;
                Credit(pact.Bearer, 1); Credit(pact.Reader, 1);
            }
        }
        site.Finished = true;
        Publish(site);
    }

    /// <summary>持有者脱离此界、真实夺取或追逐超时后结束局部敌意。无主原件继续在地上。</summary>
    internal void Pursue(Site site, SubWorldManager manager, SubWorldRuntime space)
    {
        if (site.Finished) return;
        bool ownerHere = false, raiderHere = false;
        var visits = manager.GetVisitors(space).Where(v => !space.Animals.ContainsKey(v.Local) &&
            CanRecover(site, v.Actor)).ToArray();
        foreach (var (person, local) in visits)
        {
            if (site.Holds(person.GetExtend()))
            {
                if (person.id != site.Target)
                {
                    site.TakenBy = person.id;
                    site.Transfers++;
                    RecordSite(site, person, "Spoils");
                    break;
                }
                ownerHere = true;
            }
            if (person.id == site.Raider) raiderHere = true;
        }
        if (site.DroppedAt >= 0)
        {
            foreach (var (person, local) in visits.OrderByDescending(v => site.Contribution(v.Actor.id)).ThenBy(v => v.Actor.id))
            {
                if (PickUp(site, space, person)) break;
                if (space.Combat?.Engaged(local) != true && !space.Tasks.Owns(local))
                    space.Tasks.TryStart(ActorTaskPlan.Roam, local, site.DroppedAt);
            }
            if (site.DroppedAt >= 0)
            {
                if (site.Raider > 0 && (!raiderHere || space.Clock.LocalTime >= site.ChaseUntil))
                {
                    site.Raider = 0;
                    site.Reports.Clear();
                    Publish(site);
                }
                return;
            }
        }
        if (!ownerHere || !raiderHere || site.TakenBy > 0 || space.Clock.LocalTime >= site.ChaseUntil)
            Finish(site);
        foreach (var (person, local) in visits)
        {
            if (space.Combat?.Engaged(local) == true || space.Tasks.Owns(local)) continue;
            if (site.Finished || person.id == site.Target || Relation(person.id, site.Target) == 0)
                space.TryWithdraw(local);
            else if (manager.TryGetVisitor(site.Target, out var where, out var lead) && where == site.Space && space.TryGetActor(lead, out var leader))
                space.Tasks.TryStart(ActorTaskPlan.Roam, local, leader.GetComponent<SubWorldMovement>().CurrentTileIndex);
        }
    }
}
