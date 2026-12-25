using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Components;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>同一批到场人先分可分的份额，再决定是否值得为已采的原物出手。</summary>
    private bool Convene(DepositLot lot, Actor holder, Entity piece, List<Actor> people)
    {
        if (Sites.Count >= 128 || !people.Contains(holder)) return false;
        var site = new Site
        {
            Id = ++Sequence,
            Lot = lot.Id,
            YieldKind = lot.Kind,
            NaturalCode = lot.Code,
            Shares = lot.Left + 1,
            Tile = lot.Tile,
            Name = ("Cultiway.Bounty." + lot.Kind).Localize(),
            Keeper = holder.id,
            Element = lot.Element,
            Rank = 1,
            Carried = piece,
            Closed = true
        };
        var entrants = new List<ActorExtend>(people.Count);
        foreach (var person in people)
        {
            if (!PresentAt(site, person.id) || sides.ContainsKey(person.id)) continue;
            site.Visits[person.id] = SimulationTime.Now;
            site.Effort[person.id] = Math.Max(2, lot.Helpers.GetValueOrDefault(person.id));
            double shortage = SupplyOrders.RequestedValue(person, piece);
            double useful = person.city != null && SupplyOrders.WantsMaterial(person.city.id, lot.Form.Ore) ? .35 : 0;
            double resonance = Element(person.GetExtend()) == lot.Element ? .45 : 0;
            double rarity = .25 * lot.Form.Count;
            double effort = Math.Min(.35, site.Effort[person.id] * .035);
            site.Reports[person.id] = (1.25 + shortage * .65 + useful + resonance + rarity + effort) / site.Shares;
            entrants.Add(person.GetExtend());
        }
        if (entrants.Count < 2 || !site.Visits.ContainsKey(holder.id)) return false;
        if (lot.Left > 0)
        {
            Negotiate(site, holder.GetExtend());
            if (site.Ally(holder.id) is { } pact)
            {
                var partner = World.world.units.get(pact.Partner(holder.id));
                if (partner != null && Claim(lot, partner))
                {
                    site.Heir = partner.id;
                    Evolution.Bargains++;
                }
                else site.Agreements.Remove(pact);
            }
        }
        if (lot.Left == 0) BeginDispute(site, entrants.ToArray());
        else Finish(site);
        if (site.Finished) return false;
        Sites.Add(site.Id, site);
        piece.AddComponent(new RelicOrigin { Site = site.Id });
        piece.AddTag<TagOccupied>();
        Evolution.Pursuits++;
        Engage(site);
        return true;
    }

    /// <summary>选中目标后交给正常战斗决策。只在本场局部敌意和行动许可都成立时下令。</summary>
    private static void Engage(Site site)
    {
        foreach (var id in site.Visits.Keys)
        {
            if (!PresentAt(site, id) || !Current.sides.TryGetValue(id, out var team) || team.Site != site.Id ||
                team.Opponent <= 0 || !PresentAt(site, team.Opponent)) continue;
            var actor = World.world.units.get(id);
            var enemy = World.world.units.get(team.Opponent);
            if (actor.has_attack_target || !CombatWorldService.ShouldTakeOver(actor) ||
                ControlledTaskOrderService.TryGetActiveOrderId(id, out _) || !CombatWorldService.CanEngageTarget(actor, enemy)) continue;
            if (MainWorldActorTasks.Instance.Owns(actor)) continue;
            actor.setAttackTarget(enemy);
            CombatWorldService.WakeForNearbyThreat(actor);
            if (id == site.Raider) CombatWorldService.RecordThreateningAction(actor, enemy);
        }
    }

    /// <summary>洞天由场内受击入口确认。主图只接手未离场者的实际损血。</summary>
    private void SurfaceHit(Actor source, Actor target, int lost)
    {
        if (lost <= 0 || source?.data == null || target?.data == null || !sides.TryGetValue(source.id, out var side) ||
            !Sites.TryGetValue(side.Site, out var site) || site.Lot == 0 || site.Finished || site.HasItem ||
            Relation(source.id, target.id) >= 0 || !PresentAt(site, source.id) || !PresentAt(site, target.id)) return;
        Evolution.Blows++;
        if (LostGrip(site, source, target, lost)) Spill(site, target.GetExtend());
    }

    /// <summary>把原件转交给原有寄存点，持有者有短暂的拾取冷却。</summary>
    private void Spill(Site site, ActorExtend actor)
    {
        if (site.HasItem || !site.Holds(actor) || actor.Base.current_tile == null || ModClass.I.SubWorldManager.IsAway(actor.Base)) return;
        site.DroppedAt = actor.Base.current_tile.tile_id;
        site.RecoverAfter = SimulationTime.Now + 1.25;
        site.Carried.RemoveTag<TagOccupied>();
        Seal(site, actor, site.Carried);
        Evolution.Dropped++;
        StandDown(site);
    }

    /// <summary>只释放本次争夺建立的目标，原有战争和其他仇恨仍由战斗层决定。</summary>
    private void StandDown(Site site)
    {
        foreach (var id in site.Visits.Keys)
        {
            var actor = World.world.units.get(id);
            if (actor?.attack_target is Actor target && target.data != null && Relation(id, target.id) < 0 &&
                !actor.areFoes(target) && !actor.isInAggroList(target)) actor.clearAttackTarget();
        }
        site.Raider = 0;
        Publish(site);
    }

    [JsonIgnore] private readonly List<Site> fields = new();

    /// <summary>拾取只转交原件。无人留下时转入原有遗址寻访，禁止产生第二份材料。</summary>
    private void ResolveFields(double now)
    {
        if (Sites.Count == 0) return;
        fields.Clear();
        foreach (var site in Sites.Values)
            if (site.Lot > 0 && !site.Remnant) fields.Add(site);
        foreach (var site in fields)
        {
            var holder = World.world.units.get(site.Keeper);
            if (site.HasItem)
            {
                var tile = World.world.tiles_list[site.DroppedAt];
                foreach (var id in site.Visits.Keys.OrderByDescending(site.Contribution).ThenBy(id => id))
                {
                    if (!PresentAt(site, id) || id == site.Keeper && now < site.RecoverAfter) continue;
                    var a = World.world.units.get(id);
                    if (Math.Abs(a.current_tile.x - tile.x) + Math.Abs(a.current_tile.y - tile.y) > 2)
                    {
                        if (SubWorlds.SubWorldSimulation.CanTravel(ModClass.I.SubWorldManager, a, tile))
                            MainWorldActorTasks.Instance.TryJourney(a, tile, false, _ => { });
                        continue;
                    }
                    Take(site, a.GetExtend(), "Loot");
                    if (id != site.Keeper)
                    {
                        Evolution.Captured++;
                        RecordSite(site, a, "Spoils");
                    }
                    holder = a;
                    break;
                }
                if (site.HasItem)
                {
                    if (now < site.ChaseUntil) continue;
                    // 若原地点已有未采的产物，先等其采完，不把两件实物重叠登记。
                    var cache = SeedTreasure(tile, site.YieldKind, site.Element, (int)site.Id);
                    if (cache == null) continue;
                    cache.Estate = site.Id;
                    cache.Left = 1;
                    cache.Code = site.NaturalCode;
                    cache.Stored = cache.Need;
                    cache.Ripe = true;
                    site.Remnant = true;
                    site.Tile = tile.tile_id;
                    Finish(site);
                    continue;
                }
            }
            else if (now < site.ChaseUntil && PresentAt(site, site.Keeper) && PresentAt(site, site.Raider)
                && site.Holds(holder.GetExtend()))
            {
                Engage(site);
                continue;
            }
            if (site.Raider > 0) StandDown(site);
            Finish(site);
            Sites.Remove(site.Id);
            if (!site.Carried.IsNull)
            {
                site.Carried.RemoveTag<TagOccupied>();
                if (holder?.data != null && holder.isAlive() && site.Holds(holder.GetExtend()))
                    SupplyOrders.Offer(holder, site.Carried);
            }
        }
        fields.Clear();
    }
}
