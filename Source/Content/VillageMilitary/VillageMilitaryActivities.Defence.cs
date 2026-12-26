using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Administration;
using Cultiway.Content.Exploration;
using strings;

namespace Cultiway.Content.VillageMilitary;

/// <summary>地方警情在原有小队协调行动中执行，不改写原版国家目标。</summary>
public static partial class VillageMilitaryActivities
{
    /// <summary>优先保留国家军令和手动命令，普通警情只唤醒获派小队。</summary>
    private static bool National(City city, VillageMilitaryData data) =>
        !data.DistrictArmy ? IsOrdered(city) : city.hasAttackZoneOrder() || city.hasArmy() && orders.TryGetValue(city.army.id, out var order) && World.world.getCurWorldTime() < order.until;

    /// <summary>同村警情汇总。先处理已交战或正在增援的队，再按辖区与路程补足。</summary>
    private static void Respond(City city, VillageMilitaryData data, bool national)
    {
        data.Local.Alerts.Clear();
        if (!data.DistrictArmy || national || !city.isInDanger())
        {
            foreach (var squad in data.Squads) squad.Response = null;
            return;
        }
        var incidents = new Dictionary<int, (WorldTile point, int need)>();
        var sight = SightSystem.For(city.kingdom);
        foreach (var zone in city.danger_zones)
        {
            if (zone.city != city || !data.Local.Owners.TryGetValue(zone.id, out var village) ||
               !sight.Visible.Contains(zone.id)) continue;
            village = data.Districts.Hub(village);
            incidents.TryGetValue(village.Id, out var incident);
            foreach (var tile in zone.tiles)
            {
                if (!tile.hasUnits()) continue;
                foreach (var enemy in tile._units)
                {
                    if (enemy == null || !enemy.isAlive() || enemy.current_tile != tile || enemy.kingdom == null ||
                       ModClass.I.SubWorldManager?.IsAway(enemy) == true || enemy.isInsideSomething() || !city.kingdom.isEnemy(enemy.kingdom) ||
                       enemy.kingdom.isCiv() && !enemy.profession_asset.can_capture) continue;
                    incident.point ??= tile;
                    incident.need += Power(enemy);
                }
            }
            if (incident.point != null) incidents[village.Id] = incident;
        }

        var map = data.Districts;
        var used = new HashSet<int>();
        foreach (var incident in incidents.OrderByDescending(p => p.Value.need).ThenBy(p => p.Key))
        {
            var target = incident.Value.point;
            var units = new List<ResponseUnit>();
            foreach (var squad in data.Squads)
            {
                if (used.Contains(squad.Id) || squad.Members.Count == 0) continue;
                int power = 0, distance = int.MaxValue;
                bool engaged = false;
                foreach (long id in squad.Members.Keys)
                {
                    var a = World.world.units.get(id);
                    if (!Eligible(a, city, true, target)) continue;
                    int d = Toolbox.SquaredDistTile(a.current_tile, target);
                    if (a.isFighting() && d > 24 * 24) { engaged = true; break; }
                    distance = Math.Min(distance, d);
                    power += Power(a);
                }
                if (engaged || power == 0) continue;
                bool assigned = squad.Response?.zone is { } prior && data.Local.Owners.TryGetValue(prior.id, out var area) &&
                    map.Hub(area).Id == incident.Key;
                int scope = DistrictRuntime.Distance(map, incident.Key, squad.Id);
                units.Add(new ResponseUnit(squad.Id, scope, power,
                    assigned ? -1 : distance));
            }
            var selected = new HashSet<int>();
            data.Local.Alerts[incident.Key] = ResponsePlan.Dispatch(map, map.Get(incident.Key), incident.Value.need, units, selected);
            foreach (var squad in data.Squads)
            {
                if (!selected.Contains(squad.Id)) continue;
                used.Add(squad.Id);
                squad.Response = target;
                if (squad.Ordered) squad.TargetTile = target.tile_id;
            }
        }
        foreach (var squad in data.Squads)
            if (!used.Contains(squad.Id)) squad.Response = null;
    }

    /// <summary>用当前生命比例、实际伤害和士兵身份粗估双方战力。</summary>
    private static int Power(Actor actor) => Math.Max(1, (int)((actor.isWarrior() ? 10 : 6) *
        Math.Min(2f, 1 + actor.stats[S.damage] / 100f) * actor.getHealth() / Math.Max(1, actor.getMaxHealth())));
}
