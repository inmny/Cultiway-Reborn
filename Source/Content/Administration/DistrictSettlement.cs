using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.VillageMilitary;
using strings;

namespace Cultiway.Content.Administration;

/// <summary>同一座原版城市内按家庭迁居。住房交接后再改户籍，不传送人物。</summary>
internal static class DistrictSettlement
{
    /// <summary>查日常活动所属驻地。没有登记过的新生居民先跟随原版流程。</summary>
    internal static District Home(Actor actor, out DistrictRuntime local)
    {
        local = null;
        if (actor?.city == null) return null;
        var state = VillageMilitaryService.FindCachedState(actor.city.id);
        if (state?.Policy.Administration.Enabled != true || state.Local.Offices.Count == 0 ||
            !state.Districts.Homes.TryGetValue(actor.id, out int id)) return null;
        local = state.Local;
        return state.Districts.Manager(state.Districts.Get(id));
    }

    /// <summary>分配户籍时优先沿用住宅，外出和临时巡逻不改变原籍。</summary>
    internal static int Address(Actor actor)
    {
        var city = actor.city;
        if (city == null) return 0;
        if (actor.home_building?.current_tile?.zone is { } zone && zone.city == city) return zone.id + 1;
        var map = VillageMilitaryService.FindCachedState(city.id)?.Districts;
        if (map != null && map.Homes.TryGetValue(actor.id, out int home) && map.Get(home) is { } village)
            return village.Center + 1;
        return actor.current_tile?.zone is { } here && here.city == city ? here.id + 1 : 0;
    }

    /// <summary>恢复现场身份时按当前边界落户，原区块已易主时由新城市重新安置。</summary>
    internal static void RestoreHome(City city, long id, int domicile)
    {
        var state = VillageMilitaryService.FindCachedState(city.id);
        if (state?.Policy.Administration.Enabled == true && state.Local.Owners.TryGetValue(domicile - 1, out var area))
            state.Districts.Homes[id] = area.Id;
    }

    /// <summary>托管家庭与现场农户共用一套驻地范围。</summary>
    internal static District Farm(City city, int domicile, Actor actor, out DistrictRuntime local)
    {
        if (actor != null) return Home(actor, out local);
        var state = VillageMilitaryService.FindCachedState(city.id);
        local = state?.Local;
        if (state?.Policy.Administration.Enabled != true || local.Owners.Count == 0) return null;
        return local.Offices.TryGetValue(domicile - 1, out var office) ? office :
            local.Offices.TryGetValue(state.Districts.Root().Center, out var root) ? root : null;
    }

    /// <summary>只分配同岛、完工、有床位的安全住宅。</summary>
    internal static bool Available(Building b, WorldTile from) =>
        b.asset.type == S_BuildingType.type_house && b.isUsable() && !b.isAbandoned() &&
        !b.isUnderConstruction() && b.hasResidentSlots() && b.current_tile != null &&
        !b.current_tile.isOnFire() && from?.region?.island != null && b.current_tile.isSameIsland(from);

    /// <summary>按直管土地和床位分配人口，先补缺少成年人的村。整户有房可住后才搬家。</summary>
    internal static void Update(City city, VillageMilitaryData state, bool settle)
    {
        var map = state.Districts;
        var local = state.Local;
        var needs = local.Housing;
        needs.Clear();
        var villages = map.Areas.Where(v => v.Level == 0).ToDictionary(v => v.Id, map.Manager);
        int Source(Actor a) => villages[map.Homes[a.id]].Id;
        foreach (int id in map.Homes.Values)
        {
            int office = villages[id].Id;
            needs.TryGetValue(office, out int count);
            needs[office] = count + 1;
        }
        foreach (var block in local.Blocks.Values)
            if (block.Delegated > 0 && local.Offices.TryGetValue(block.Id, out var area))
            {
                needs.TryGetValue(area.Id, out int count);
                needs[area.Id] = count + block.Delegated;
            }
        if (!settle || map.SettledMonth == local.Month || !WorldLawLibrary.world_law_civ_migrants.isEnabled() ||
            city.isCityUnderDangerFire() || villages.Count < 2 || needs.Count == 0) return;

        var offices = villages.Values.Distinct().ToList();
        if (offices.Count < 2) return;
        var balance = offices.ToDictionary(d => d.Id, d => new SettlementBalance
            { People = needs.TryGetValue(d.Id, out int n) ? n : 0 });
        foreach (var block in local.Blocks.Values)
            if (local.Offices.TryGetValue(block.Id, out var office))
            {
                if (block.Effective) balance[office.Id].Land++;
                balance[office.Id].Adults += block.Adults;
            }
        // 已全员入伍的新村仍需有人主持扩地和耕种，军人计入人口，不抵当地民用劳力。
        foreach (var actor in city.units)
            if (map.Homes.ContainsKey(actor.id) && actor.isAdult() && !actor.isWarrior()) balance[Source(actor)].Adults++;
        var grouped = city.buildings.Where(b => b.asset.type == S_BuildingType.type_house && b.current_tile != null &&
            b.isUsable() && !b.isAbandoned() && !b.isUnderConstruction() && local.Offices.ContainsKey(b.current_tile.zone.id))
            .ToLookup(b => local.Offices[b.current_tile.zone.id].Id);
        foreach (var group in grouped) balance[group.Key].Beds = group.Sum(b => b.asset.housing_slots);
        SettlementBalance.Allocate(balance.Values);

        var targets = offices.Where(d => balance[d.Id].Adults < 2 || balance[d.Id].People < balance[d.Id].Target)
            .OrderBy(d => System.Math.Min(2, balance[d.Id].Adults))
            .ThenBy(d => balance[d.Id].People).ThenByDescending(d => balance[d.Id].Target).ThenBy(d => d.Id);
        var families = Families(city, map).ToList();
        if (families.Count == 0) return;
        foreach (var target in targets)
        {
            var place = balance[target.Id];
            var anchor = local.Owners[target.Center];
            var center = World.world.zone_calculator.getZoneByID(target.Center).centerTile;
            var destination = grouped[target.Id].FirstOrDefault(b => Available(b, b.current_tile))?.current_tile ?? center;
            if (destination.region?.island == null) continue;
            var rooms = grouped[target.Id].Where(b => Available(b, destination))
                .OrderBy(b => Toolbox.SquaredDistTile(center, b.current_tile)).ToList();
            // 先给本地无房户留床位，避免迁入后把原住户挤走。
            int slots = System.Math.Min(place.Beds - place.People,
                rooms.Sum(b => b.asset.housing_slots - b.countResidents()));
            var family = families.Where(f => place.CanReceive(balance[Source(f[0])], f.Length) &&
                    f.All(a => a.current_tile.isSameIsland(destination)))
                .OrderByDescending(f => f.Length <= slots)
                .ThenByDescending(f => balance[Source(f[0])].People - balance[Source(f[0])].Target)
                .ThenByDescending(f => f.Count(a => a.isAdult()) >= 2)
                .ThenByDescending(f => f.Any(a => map.Homes[a.id] == anchor.Origin))
                .ThenBy(f => map.Distance(map.Homes[f[0].id], anchor.Id))
                .ThenBy(f => f.Length).FirstOrDefault();
            if (family == null) continue;
            needs[target.Id] = place.People + family.Length;
            if (slots < family.Length) continue;

            int source = Source(family[0]);
            needs[source] = balance[source].People - family.Length;
            foreach (var actor in family)
            {
                var room = rooms.First(b => b.hasResidentSlots());
                actor.home_building?.residents.Remove(actor.id);
                actor.setHomeBuilding(room);
                map.Homes[actor.id] = local.Owners[room.current_tile.zone.id].Id;
            }
            map.SettledMonth = local.Month;
            return;
        }
    }

    /// <summary>本城整户迁居，原驻地留足两名成年人。任职、战斗和受玩家指挥的人不抽调。</summary>
    internal static IEnumerable<Actor[]> Families(City city, DistrictMap map)
    {
        var people = city.units.Where(a => a.city == city && VillageDutyService.IsResident(a) &&
            map.Homes.ContainsKey(a.id)).ToList();
        var offices = map.Areas.Where(v => v.Level == 0).ToDictionary(v => v.Id, v => map.Manager(v).Id);
        var chiefs = new HashSet<long>(map.Areas.Select(a => a.Chief));
        int Source(Actor a) => offices[map.Homes[a.id]];
        var adults = people.Where(a => a.isAdult() && !a.isWarrior()).GroupBy(Source).ToDictionary(g => g.Key, g => g.Count());
        foreach (var household in people.GroupBy(a => (family: a.family != null, id: a.family?.id ?? a.id)))
        {
            var family = household.ToArray();
            int source = Source(family[0]);
            int grown = family.Count(a => a.isAdult());
            if (grown > 0 && adults.TryGetValue(source, out int count) && count >= grown + 2 &&
                family.All(a => Source(a) == source &&
                !chiefs.Contains(a.id) && !a.isKing() && !a.isCityLeader() && !a.isWarrior() &&
                !a.isEgg() && a.current_tile?.region?.island != null &&
                (!a.hasLover() || family.Contains(a.lover)) && VillageDutyService.CanChangeAssignment(a)))
                yield return family;
        }
    }
}
