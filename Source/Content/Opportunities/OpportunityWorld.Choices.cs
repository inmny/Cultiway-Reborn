using Cultiway.Core.Pathfinding;
using Cultiway.Utils;
using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.SubWorlds;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content;

/// <summary>地表与洞天共用消息和出行仲裁。只在获选后请求真实的移动权。</summary>
internal sealed partial class OpportunityWorld
{
    /// <summary>消息只索引实物或地点。过期后不能占用席位，也不保存原版人物。</summary>
    private sealed class Lead
    {
        internal DepositLot Lot;
        internal Site Estate;
        internal long Passage;
        /// <summary>由本门给出的限期追查，行程只认最初的证词。</summary>
        internal Writ Order;
        internal int ReturnValue;
        internal int Tile;
        internal long Informant;
        internal double Known, Until, Retry;
        internal Func<Actor, Action, bool> Enter;
        internal (long Lot, long Site, long Space) Key => (Lot?.Id ?? 0, Estate?.Id ?? 0, Order == null ? Passage : -Order.Number);
    }

    [JsonIgnore] private readonly Dictionary<long, List<Lead>> leads = new();
    [JsonIgnore] private readonly DecisionSpace appointments = new();

    /// <summary>只保留有限的实际消息。一个来源的重复播报不延后首次可见时间。</summary>
    private void Hear(long id, Lead signal)
    {
        if (!leads.TryGetValue(id, out var list))
        {
            if (leads.Count >= 4096) return;
            leads.Add(id, list = new List<Lead>(2));
        }
        foreach (var entry in list)
        {
            if (entry.Key != signal.Key) continue;
            entry.Tile = signal.Tile;
            entry.Known = Math.Min(entry.Known, signal.Known);
            entry.Until = signal.Until;
            if (signal.Informant == id) entry.Informant = id;
            entry.Enter = signal.Enter;
            entry.ReturnValue = signal.ReturnValue;
            return;
        }
        if (list.Count >= 8) return;
        list.Add(signal);
        appointments.Schedule(id, signal.Known);
        Testing.SimulationLab.Active?.Session.Add("omen.heard");
    }

    /// <summary>把入口报告放入同一候选集，延续原有过门、撤离和访客队列。</summary>
    internal void InviteAt(Site site, Actor actor, WorldTile point, double now, Func<Actor, Action, bool> enter)
    {
        Hear(actor.id, new Lead { Estate = site, Known = now, Until = now + 12, Tile = point.tile_id, Enter = enter });
    }

    /// <summary>入口已有的探索和采集估值也要与个人工作同轮比较。</summary>
    internal void PassageOffer(long space, Actor actor, WorldTile gate, int value, Func<Actor, Action, bool> visit)
    {
        double now = SimulationTime.Now;
        Hear(actor.id, new Lead { Passage = space, Known = now, Until = now + 8, Tile = gate.tile_id,
            ReturnValue = value, Enter = visit });
    }

    /// <summary>同一身份对一批货只做一次首见检定。近处肉眼可见，成熟后提高传播距离。</summary>
    private void Notice(DepositLot f, ActorExtend owner, double now)
    {
        var actor = owner.Base;
        if (f.Witnesses.Contains(actor.id))
        {
            // 再次亲见同一物件可以更新地点，但不得重掷或二次通知整个师门。
            Hear(actor.id, new Lead { Lot = f, Known = now, Until = now + 36, Tile = f.Tile, Informant = actor.id });
            return;
        }
        if (f.Witnesses.Count >= 48) return;
        int range = DistanceTo(actor, f.Ground);
        if (range > 10)
        {
            if (f.Hidden.Count >= 96 || f.Hidden.Contains(actor.id)) return;
            double baseChance = Math.Clamp(.92 - range * .013 + (Element(owner) == f.Element ? .14 : 0), .12, .95);
            if (!Fortune.Chance(owner, FortuneUse.Discovery, baseChance))
            {
                f.Hidden.Add(actor.id);
                return;
            }
        }
        f.Witnesses.Add(actor.id);
        void Pass(Actor recipient, int delay)
        {
            if (recipient?.data == null || !recipient.isAlive() || !recipient.isAdult() ||
                ModClass.I.SubWorldManager.IsAway(recipient)) return;
            Hear(recipient.id, new Lead { Lot = f, Known = now + delay, Until = now + delay + 32,
                Tile = f.Tile, Informant = actor.id });
        }
        Pass(actor, 0);
        if (f.Witnesses.Count > 8) return;
        Pass(owner.GetMaster(), 2);
        foreach (var pupil in owner.GetApprentices().Take(3)) Pass(pupil.Base, 3);
        if (owner.sect != null)
            foreach (var member in owner.sect.getUnits().Take(4)) Pass(member, 4);
        if (actor.city is { } city && SupplyOrders.WantsMaterial(city.id, f.Form.Ore))
        {
            int left = 4;
            foreach (var member in city.units)
            {
                if (--left < 0) break;
                Pass(member, 5);
            }
        }
    }

    private static int DistanceTo(Actor actor, WorldTile tile) =>
        Math.Abs(tile.x - actor.current_tile.x) + Math.Abs(tile.y - actor.current_tile.y);

    /// <summary>资料失效立刻撤回。短期满员可继续等候，不能提前预订物件。</summary>
    private bool Valid(Lead lead, double now)
    {
        if (now >= lead.Until) return false;
        if (lead.Order != null) return CurrentOrder(lead.Order);
        if (lead.Lot is { } f) return f.Left > 0 && Finds.Contains(f);
        if (lead.Passage > 0) return ModClass.I.SubWorldManager.TryGet(lead.Passage, out var space) && !space.Evacuating;
        var s = lead.Estate;
        return Sites.TryGetValue(s.Id, out var live) && live == s && s.Space > 0 && (!s.Closed || s.DroppedAt >= 0);
    }

    /// <summary>在人物自己的实际工作轮次询问。健康、不可打断事项和玩家命令先于消息。</summary>
    internal bool Consider(Actor actor, WorkChoice choice)
    {
        if (actor?.data == null || !leads.TryGetValue(actor.id, out var offers) || choice.Tier != WorkTier.Routine ||
            actor.current_tile == null || !actor.isAlive() || ModClass.I.SubWorldManager.IsAway(actor) || actor.isStarving() || actor.has_attack_target ||
            actor.isTask("store_resources") || actor.ai.task == ActorTasks.FamilyFarmWork ||
            !VillageDuties.VillageDutyService.CanChangeAssignment(actor) ||
            actor.city?.isInDanger() == true || sides.ContainsKey(actor.id) ||
            !actor.isAdult() || SupplyOrders.Assigned(actor.id) || CraftSessionService.HasActiveCraft(actor) ||
            ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) || !actor.TryGetExtend(out var owner)) return false;
        double now = SimulationTime.Now;
        // 线索个人上限为八。只在有第二种合法去向时建立选项，不提前认领地点。
        Lead best = null;
        List<(Lead Offer, int Value)> routes = null;
        int highest = 0;
        foreach (var offer in offers)
        {
            if (offer.Known > now || offer.Retry > now || !Valid(offer, now)) continue;
            var tile = World.world.tiles_list[offer.Tile];
            if (!SubWorldSimulation.CanTravel(ModClass.I.SubWorldManager, actor, tile)) continue;
            int worth, element;
            if (offer.Passage > 0 || offer.Order != null)
            {
                worth = offer.ReturnValue;
                element = -1;
            }
            else if (offer.Lot is { } f)
            {
                if (f.Travelling.Count >= 4 || f.Helpers.GetValueOrDefault(actor.id) < 0 || Near(f, actor) ||
                    !Needs(owner, f)) continue;
                element = f.Element;
                worth = 65 + (f.Ripe ? 15 : 3) + (f.Estate > 0 ? 18 : 0) + (f.Left == 1 ? 8 : 0)
                    + (offer.Informant == actor.id ? 6 * f.Form.Count : 0)
                    + SupplyOrders.MaterialInterest(actor, f.Form.Ore) - 3 * f.Travelling.Count;
            }
            else
            {
                var s = offer.Estate;
                if (s.Visits.ContainsKey(actor.id) || s.Travelling.Contains(actor.id)) continue;
                var interest = Interest(s, owner);
                element = s.Element;
                worth = 78 + (int)(9 * Math.Max(interest.Item, interest.Study));
            }
            if (Element(owner) == element) worth += 15;
            if (actor.isCarryingResources()) worth -= 6;
            if (Chosen.TryGetValue(actor.id, out var mandate) && mandate.Credit > 0 &&
                mandate.Until > FortuneWorld.Current.Month && (mandate.Element == element || mandate.Direction == FortuneUse.Discovery))
                worth += 12;
            if (offer.Informant != 0 && offer.Informant != actor.id) worth -= 8;
            int distance = DistanceTo(actor, tile);
            double speed = Math.Max(.5, actor.stats["speed"] * PathfindingConfig.Default.WalkSpeedScale);
            int travel = (int)Math.Ceiling(2 * distance / speed) + 4;
            int risk = (int)(70 * (1 - actor.getHealth() / (double)Math.Max(1, actor.getMaxHealth()))) +
                (tile.isOnFire() || tile.Type.damage_units ? 100 : 0);
            // 线索过期后不能再出发。地表最后一个有效月同时约束往返时间。
            long remaining = offer.Lot is { Estate: 0 } crop
                ? (long)Math.Ceiling(Math.Max(0, 361L + crop.Since - FortuneWorld.Current.Month) * 30d * WorldCalendar.DaySeconds)
                : long.MaxValue;
            int value = WorkChoice.NetValue(worth, travel, risk, remaining);
            if (value < 36) continue;
            if (best != null)
            {
                routes ??= new List<(Lead, int)>(offers.Count) { (best, highest) };
                routes.Add((offer, value));
            }
            if (value <= highest) continue;
            highest = value;
            best = offer;
        }
        if (best == null) return false;
        Action payment = null;
        if (routes != null)
        {
            // 只在收益相近的真实去向中择优，避免一条微弱消息压倒正在进行的重要工作。
            routes.RemoveAll(x => x.Value + 12 < highest);
            var picked = Fortune.Choose(owner, routes, routes.Count, x => x.Value, out payment);
            best = picked.Offer;
            highest = picked.Value;
        }
        choice.Offer("opportunity", highest);
        if (choice.Selected != "opportunity") return false;
        best.Retry = now + 10;
        bool sent = best.Lot is { } lot ? Visit(lot, actor) : best.Enter(actor, payment);
        Testing.SimulationLab.Active?.Session.Add(sent ? "omen.started" : "omen.refused");
        if (sent)
        {
            if (best.Lot != null) payment?.Invoke();
            if (payment != null) Testing.SimulationLab.Active?.Session.Add("omen.choice");
            best.Retry = now + 18;
            if (best.Lot != null) best.Until = Math.Max(best.Until, now + 36);
        }
        return sent;
    }

    /// <summary>人物页只读本人已经收到的消息，不触发感知或认领。</summary>
    internal IEnumerable<string> Messages(Actor actor)
    {
        if (!leads.TryGetValue(actor.id, out var list) || actor.current_tile == null ||
            ModClass.I.SubWorldManager.IsAway(actor)) yield break;
        double now = SimulationTime.Now;
        foreach (var entry in list)
        {
            if (entry.Known > now || !Valid(entry, now)) continue;
            string name = entry.Order != null ? "Cultiway.Manual.Writ".Localize() + entry.Order.Proof.Name :
                entry.Passage != 0 ? "Cultiway.Profile.FortuneGate".Localize() :
                entry.Lot == null ? entry.Estate.Name : ("Cultiway.Bounty." + entry.Lot.Kind).Localize();
            var source = entry.Informant == 0 ? null : World.world.units.get(entry.Informant);
            string who = source?.data?.name;
            if (string.IsNullOrEmpty(who) || entry.Informant == actor.id)
                who = (entry.Informant == actor.id ? "Cultiway.Profile.FortuneSeen" : "Cultiway.Profile.FortuneHeard").Localize();
            yield return who + " · " + name + " · " + DistanceTo(actor, World.world.tiles_list[entry.Tile]);
        }
    }

    /// <summary>普通居民随自然换工评估。没有城市工作轮的游人也有自己的低频时钟。</summary>
    private void ReviewLeads(double now)
    {
        for (int n = 0; n < 64 && appointments.Take(now, out long id); n++)
        {
            if (!leads.TryGetValue(id, out var list)) continue;
            var actor = World.world.units.get(id);
            list.RemoveAll(o => !Valid(o, now));
            if (actor?.data == null || !actor.isAlive() || list.Count == 0)
            {
                leads.Remove(id);
                continue;
            }
            if (!ActorActionControl.IsBusy(actor.id) && !actor.isFighting() &&
                (actor.city == null || actor.ai.job?.id is null or "decision" or "random_move"))
            {
                var choice = new WorkChoice(id, (int)(now / 4));
                choice.Offer("rest", actor.city == null ? 32 : 53);
                Consider(actor, choice);
            }
            appointments.Schedule(id, now + 2);
        }
    }
}
