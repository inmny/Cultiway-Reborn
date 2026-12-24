using System;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Performance;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using Site = Cultiway.Content.OpportunityWorld.Site;

namespace Cultiway.Content.SubWorlds;

/// <summary>同一处遗构可以有多位探索者。真实门、通路、工作打断和离场由原有任务推进。</summary>
internal sealed partial class SubWorldSimulation
{
    private static bool Approach(Site site, SubWorldRuntime space, Actor actor, long local)
    {
        if (!actor.TryGetExtend(out var owner) || !LearnedSpellV4Abilities.Available(owner) ||
            space.Withdrawals.Contains(actor.id) || space.WithdrawalFailures.ContainsKey(local) ||
            !space.TryGetActor(local, out var body)) return false;
        if (space.Tasks.Owns(local)) return true;
        double now = space.Clock.LocalTime;
        if (!site.Visits.TryGetValue(actor.id, out var start))
        {
            site.LastArrival = start = now;
            site.Visits[actor.id] = start;
            OpportunityWorld.Current.Negotiate(site, owner);
        }
        if (now - start > 120)
        {
            space.TryWithdraw(local);
            return true;
        }
        int tile = body.GetComponent<SubWorldMovement>().CurrentTileIndex;
        if ((space.GetTileCenter(tile) - space.GetTileCenter(site.Core)).sqrMagnitude > 6.25f)
        {
            if (!space.Tasks.TryStart(ActorTaskPlan.Roam, local, site.Core)) space.TryWithdraw(local);
            return true;
        }
        site.Present.Add(owner);
        return true;
    }

    private void ResolveVisits(SubWorldManager manager, SubWorldRuntime space, Site site)
    {
        double local = space.Clock.LocalTime;
        double dt = Math.Min(1.5, Math.Max(0, local - site.LastWork));
        site.LastWork = local;
        // 受击、离开核心或换层都会退出本轮评选，不计入中断期间的工时。
        foreach (var visitor in site.Present)
        {
            long id = visitor.Base.id;
            // 第一次刚到和交战后重新入列时，不能补记此前还在路上或受击的时间。
            if (!site.Attending.Contains(id)) continue;
            site.Effort.TryGetValue(id, out double work);
            site.Effort[id] = work + dt;
            site.Progress = Math.Min(1, site.Progress + dt * (1 + .08 * LearnedSpellV4Abilities.StudyLevel(visitor)) / (9 + site.Rank * 2));
        }
        site.Attending.Clear();
        foreach (var visitor in site.Present) site.Attending.Add(visitor.Base.id);
        bool ready = site.Progress >= 1 && site.Present.Any(a =>
            site.Effort.TryGetValue(a.Base.id, out double time) && time >= 2);
        if (ready && site.DecideAt <= 0)
            site.DecideAt = Math.Max(local + 1, site.LastArrival + 2);
        if (ready && local >= site.DecideAt)
        {
            OpportunityWorld.Current.Resolve(site);
            if (site.Finished) foreach (var (actor, id) in manager.GetVisitors(space).ToArray())
                if (site.Visits.ContainsKey(actor.id) && space.Combat?.Engaged(id) != true)
                    space.TryWithdraw(id);
            site.Present.Clear();
            return;
        }
        site.Present.Clear();
        Invite(manager, space, site);
    }

    /// <summary>显露与失落共用传播、资格和差事。迟到的访客只能寻找地上的原物。</summary>
    private void Invite(SubWorldManager manager, SubWorldRuntime space, Site site)
    {
        site.Travelling.RemoveWhere(id => !travelling.ContainsKey(id));
        if (site.Visits.Count >= 32 && site.DroppedAt < 0) return;
        double now = SimulationTime.Now;
        if (now < site.NextSignal) return;
        site.NextSignal = now + 2;
        var gate = World.world.buildings.get(site.Gate);
        var point = SubWorldManager.EntranceApproach(gate);
        if (point == null || !gate.isUsable()) return;
        // 每人只第一次听到线索时传播，远方师门收到消息必须等待。
        void Tell(Actor actor, double delay)
        {
            if (site.Reports.Count >= 48 || actor?.data == null || site.Reports.ContainsKey(actor.id) ||
                !actor.TryGetExtend(out var e) || !LearnedSpellV4Abilities.Available(e)) return;
            site.Reports.Add(actor.id, now + delay);
        }
        foreach (var actor in Finder.getUnitsFromChunk(point, 2, 22))
        {
            if (actor?.current_tile == null || Distance(point, actor.current_tile) > 22 || manager.IsAway(actor) ||
                site.Reports.ContainsKey(actor.id)) continue;
            Tell(actor, 0);
            if (!site.Reports.ContainsKey(actor.id)) continue;
            var person = actor.GetExtend();
            Tell(person.GetMaster(), 2);
            foreach (var pupil in person.GetApprentices().Take(3)) Tell(pupil.Base, 3);
            if (person.sect != null)
                foreach (var member in person.sect.getUnits().Take(8)) Tell(member, 4);
        }
        int slots = 10 - travelling.Values.Count(w => w == site.Space) - manager.GetVisitors(space).Count(p => !space.Animals.ContainsKey(p.Local));
        foreach (var report in site.Reports.OrderBy(p => p.Value).ThenBy(p => p.Key).ToArray())
        {
            if (slots <= 0) break;
            if (report.Value > now || travelling.ContainsKey(report.Key) || site.Visits.ContainsKey(report.Key)) continue;
            var actor = World.world.units.get(report.Key);
            if (actor?.data == null || !CanTravel(manager, actor, point) || ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
                !actor.TryGetExtend(out var person) || !LearnedSpellV4Abilities.Available(person)) continue;
            int distance = Distance(actor.current_tile, point);
            var choice = new WorkChoice(actor.id, (int)site.Id);
            int injured = actor.getHealth() * 2 < actor.getMaxHealth() ? 110 : 0;
            choice.Offer("rest", 28 + injured);
            int affinity = OpportunityWorld.Element(person) == site.Element ? 18 : 0;
            var goals = OpportunityWorld.Current.Interest(site, person);
            int need = (int)(9 * (site.Closed ? goals.Item : Math.Max(goals.Item, goals.Study)));
            if (affinity > 0 && OpportunityWorld.Current.Chosen.ContainsKey(actor.id)) need += 12;
            choice.Offer("explore", 78 + affinity + need - distance / 2);
            if (choice.Selected != "explore") continue;
            site.Reports[actor.id] = now + 12;
            if (SendVisitor(manager, space, actor, point)) { site.Travelling.Add(actor.id); slots--; }
        }
    }
}
