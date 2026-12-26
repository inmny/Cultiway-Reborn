using System;
using System.Collections.Generic;
using System.Linq;
using ai;
using ai.behaviours;
using Cultiway.Content.Territories;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.VillageMilitary;

namespace Cultiway.Content.Administration;

/// <summary>同城各驻地共用一次殖民行程。出发时保留原住房，抵达后才占地并迁户。</summary>
internal sealed class DistrictColonization
{
    private TileZone target;
    private readonly HashSet<long> members = new();
    private int origin, distance;
    private long kingdom;
    private double deadline;
    internal bool Active => target != null;

    /// <summary>行程中断时不需要回滚土地或住房，个人任务下一步自行结束。</summary>
    internal void Cancel()
    {
        target = null;
        members.Clear();
    }

    private static bool Allowed(City city) => WorldLawLibrary.world_law_kingdom_expansion.isEnabled() &&
        WorldLawLibrary.world_law_civ_migrants.isEnabled() && SettlementSupport.CanExpand(city) &&
        !city.isGettingCaptured() && !city.isInDanger() && !city.isCityUnderDangerFire() && !city.kingdom.getWars().Any();

    private static bool Vacant(City city, TileZone zone) => !zone.hasCity() && zone.canStartCityHere() &&
        !zone.isZoneOnFire() && !zone.centerTile.Type.block && zone.centerTile.region?.island != null &&
        TerritoryService.CanClaim(city, zone) && zone.canBeClaimedByCity(city);

    /// <summary>从定居点边缘向外逐圈找地，不穿过他国领土，不占预留地或水域。</summary>
    private static TileZone Find(City city, District village, Actor[] family, int minimum)
    {
        var seen = new HashSet<int>(village.Parts);
        var queue = new Queue<TileZone>();
        foreach (int id in village.Parts) queue.Enqueue(World.world.zone_calculator.getZoneByID(id));
        for (int step = 1; queue.Count > 0 && step <= (long)minimum + 2; step++)
        {
            for (int left = queue.Count; left > 0; left--)
            foreach (var site in queue.Dequeue().neighbours)
            {
                if (!seen.Add(site.id) || site.hasCity() || site.tiles_with_ground == 0) continue;
                queue.Enqueue(site);
                if (step < minimum || !Vacant(city, site) ||
                    city.border_zones.Any(b => Math.Abs(site.x - b.x) + Math.Abs(site.y - b.y) < minimum)) continue;
                if (family.All(a => site.centerTile.isSameIsland(a.current_tile) &&
                    (!a.hasSubspecies() || site.checkCanSettleInThisBiomes(a.subspecies)))) return site;
            }
        }
        return null;
    }

    /// <summary>同一原村先等上一处新村长成或接壤，再派下一户。每月最多启动一次。</summary>
    internal void Send(City city, VillageMilitaryData state, DistrictPlanner planner, int month)
    {
        var map = state.Districts;
        if (Active || map.ExpeditionMonth == month || map.SettledMonth == month || map.Homes.Count < 4 ||
            !Allowed(city)) return;
        map.ExpeditionMonth = month;
        var mature = map.Settlements().Where(planner.CanSend).ToList();
        if (mature.Count == 0) return;
        var waiting = new HashSet<District>(map.Areas.Where(v => v.Level == 0 && v.Parent == 0 && !mature.Contains(v))
            .Select(v => map.Manager(map.Get(v.Origin))));
        var families = DistrictSettlement.Families(city, map).Where(f => f.Length >= 2 && f[0].family != null)
            .OrderByDescending(f => f.Count(a => a.isAdult()) >= 2).ThenBy(f => f.Length)
            .ToLookup(f => map.Manager(map.Get(map.Homes[f[0].id])));
        foreach (var seat in mature.Where(v => !waiting.Contains(v)).OrderByDescending(v => v.Level))
        {
            var family = families[seat].FirstOrDefault();
            if (family == null) continue;
            var source = map.At(seat.Center);
            distance = map.Applied.ColonyDistance;
            target = Find(city, source, family, distance);
            if (target == null) continue;
            origin = source.Id;
            kingdom = city.kingdom.id;
            deadline = World.world.getCurWorldTime() + 30d + distance * 4d;
            foreach (var actor in family)
            {
                members.Add(actor.id);
                actor.cancelAllBeh();
                actor.ai.setJob(ActorJobs.SettleDistrict.id);
            }
            return;
        }
    }

    /// <summary>沿原版道路寻路，抵达者原地等候同行家人。</summary>
    internal bool Walk(Actor actor)
    {
        if (!Active || !members.Contains(actor.id)) return false;
        if (!VillageDutyService.CanChangeAssignment(actor)) { Cancel(); return false; }
        if (actor.current_tile.zone == target || actor.is_moving || actor.isUsingPath()) return true;
        if (actor.goTo(target.centerTile) != ExecuteEvent.False) return true;
        Cancel();
        return false;
    }

    /// <summary>再次确认迁居资格、土地和户籍，家庭全部抵达才登记一个独立新村。</summary>
    internal void Travel(City city, VillageMilitaryData state, int month)
    {
        if (!Active) return;
        var map = state.Districts;
        var source = map.Get(origin);
        if (World.world.getCurWorldTime() > deadline || city.kingdom.id != kingdom || !Allowed(city) ||
            source == null || !map.Applied.SameLand(state.Policy.Administration) || !Vacant(city, target))
        { Cancel(); return; }

        bool arrived = true;
        foreach (long id in members)
        {
            var actor = World.world.units.get(id);
            if (actor == null || actor.city != city || !VillageDutyService.CanChangeAssignment(actor) ||
                actor.ai.job != ActorJobs.SettleDistrict || actor.isKing() || actor.isCityLeader() || actor.isWarrior() ||
                actor.current_tile?.region?.island == null || !actor.current_tile.isSameIsland(target.centerTile) ||
                !map.Homes.TryGetValue(id, out int home) || map.Manager(map.Get(home)) != map.Manager(source))
            { Cancel(); return; }
            if (actor.current_tile.zone != target) arrived = false;
        }
        if (!arrived) return;
        var family = DistrictSettlement.Families(city, map).FirstOrDefault(f => members.SetEquals(f.Select(a => a.id)));
        var seat = map.Manager(source);
        int remaining = map.Areas.Where(v => v.Level == 0 && map.Manager(v) == seat).SelectMany(v => v.Parts)
            .Count(i => state.Local.Blocks.TryGetValue(i, out var b) && b.Effective &&
                World.world.zone_calculator.getZoneByID(i).city == city);
        if (family == null || remaining < map.Applied.Village)
        { Cancel(); return; }
        city.addZone(target);
        if (target.city == city)
        {
            var village = map.Found(target.id, null, origin);
            foreach (var actor in family)
            {
                actor.home_building?.residents.Remove(actor.id);
                actor.clearHomeBuilding();
                map.Homes[actor.id] = village.Id;
            }
            map.SettledMonth = month;
            state.Local.Month = -1;
        }
        Cancel();
    }
}

/// <summary>殖民行程只占用本次出发的家庭成员。</summary>
internal sealed class BehSettleDistrict : BehaviourActionActor
{
    /// <inheritdoc />
    public override BehResult execute(Actor actor) => actor.city != null &&
        VillageMilitaryService.FindCachedState(actor.city.id)?.Local.Expedition.Walk(actor) == true
            ? BehResult.RepeatStep : BehResult.Continue;
}
