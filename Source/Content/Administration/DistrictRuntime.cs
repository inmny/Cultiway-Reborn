using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.VillageMilitary;
using Cultiway.Core;

namespace Cultiway.Content.Administration;

/// <summary>每座原版城市独立维护一次分区，军制关闭时仍能办理户籍与建设。</summary>
internal sealed class DistrictRuntime
{
    /// <summary>上次完成分区的月份。</summary>
    internal int Month = -1;
    internal Dictionary<int, DistrictBlock> Blocks = new();
    internal readonly Dictionary<int, District> Owners = new();
    /// <summary>区块实际归属的独立村、镇区或县城。</summary>
    internal readonly Dictionary<int, District> Offices = new();
    /// <summary>按实际管理驻地列出可查田的区块，镇区和县城包含各自接管的村地。</summary>
    internal readonly Dictionary<int, List<int>> FarmZones = new();
    internal readonly Dictionary<int, int> Population = new();
    /// <summary>住宅需求单独统计镇区、县城与各村，避免上级重复计算下辖人口。</summary>
    internal readonly Dictionary<int, int> Housing = new();
    internal readonly Dictionary<int, int> Alerts = new();
    internal List<GuardGroup> Groups;
    internal bool Pending;
    internal bool Conflict;
    internal readonly DistrictColonization Expedition = new();
    /// <summary>各级负责人尚未完成的逐块占地任务。</summary>
    internal readonly DistrictGrowth Growth = new();

    /// <summary>扩地预选和正式划界共用同一套陆地标准。</summary>
    /// <param name="tile">要计入区块面积的地格。</param>
    internal static bool IsLand(WorldTile tile) =>
        tile?.main_type is { ground: true, block: false, lava: false, liquid: false };

    /// <summary>负责人只在露出水面的可站立陆地上举旗。</summary>
    /// <param name="tile">候选落脚点。</param>
    internal static bool CanStand(WorldTile tile) =>
        IsLand(tile) && tile.Type is { liquid: false, block: false, lava: false };

    /// <summary>按实际陆地计数，建筑和农田下方的地面仍然有效。</summary>
    internal static Dictionary<int, DistrictBlock> Inspect(City city)
    {
        var blocks = new Dictionary<int, DistrictBlock>();
        foreach (var zone in city.zones)
        {
            if (zone.city != city) continue;
            int dry = 0;
            var b = new DistrictBlock { Id = zone.id, X = zone.x, Y = zone.y };
            foreach (var tile in zone.tiles)
            {
                if (tile?.main_type == null) continue;
                if (IsLand(tile)) dry++;
                if (tile.Type?.road == true || RoadBridge.IsDeck(tile)) b.Road = true;
            }
            b.Effective = dry >= DistrictBlock.MinimumLand;
            blocks.Add(b.Id, b);
        }
        Autonomy.PopulationRegister.CountByBlock(city, blocks);
        foreach (var a in city.units)
            if (a.city == city && a.isAlive() && a.home_building?.current_tile?.zone is { } z &&
                blocks.TryGetValue(z.id, out var b)) b.Residents++;
        foreach (var building in city.buildings)
            if (building.current_tile?.zone is { } z && blocks.TryGetValue(z.id, out var b) &&
                !building.asset.flora && building.isUsable())
            {
                b.Built = true;
                b.Fire |= building.asset.type == "type_bonfire";
            }
        foreach (var zone in city.zones)
        {
            if (!blocks.TryGetValue(zone.id, out var b)) continue;
            b.Built |= b.Residents > 0;
            b.Neighbours = zone.neighbours.Where(n => n != null && blocks.ContainsKey(n.id) &&
                Math.Abs(n.x - zone.x) + Math.Abs(n.y - zone.y) == 1 &&
                Crossing(zone, n) != null)
                .OrderByDescending(n => blocks[n.id].Road).ThenBy(n => n.id).Select(n => n.id).ToArray();
        }
        return blocks;
    }

    /// <summary>划界时允许陆路或桥面相接。举旗时目标必须是与负责人同岛的岸上落脚点。</summary>
    /// <param name="from">出发区块。</param>
    /// <param name="to">相邻区块。</param>
    /// <param name="island">举旗者所在岛屿，普通划界不指定。</param>
    internal static WorldTile Crossing(TileZone from, TileZone to, TileIsland island = null)
    {
        foreach (var tile in from.tiles)
        {
            if (!Passable(tile)) continue;
            foreach (var n in tile.neighbours)
            {
                if (n.zone != to || !Passable(n)) continue;
                if (island == null) return n;
                if (tile.region?.island == island && n.region?.island == island && CanStand(n)) return n;
            }
        }
        return null;

        static bool Passable(WorldTile t) => t?.Type != null && (RoadBridge.IsDeck(t) ||
            t.main_type.ground && !t.main_type.block && !t.main_type.liquid && !t.Type.block);
    }

    /// <summary>供正式划分与界面试算共用的规划入口。</summary>
    internal static DistrictPlanner Planner(City city, Dictionary<int, DistrictBlock> blocks, AdministrationRules rules, DistrictMap before)
    {
        // 新村补建篝火后，原版可能先枚举到新村的篝火。辖区仍沿用原驻地。
        int center = before.Root()?.Center ?? city.getTile()?.zone?.id ?? -1;
        if (!blocks.TryGetValue(center, out var block) || !block.Effective)
            center = blocks.Values.OrderByDescending(b => b.Effective).ThenByDescending(b => b.Residents).ThenBy(b => b.Id).First().Id;
        return new DistrictPlanner(blocks, center, city.name, rules, before);
    }

    /// <summary>按实际住房和户籍登记成年候选人，使用原版治理能力，预览不变更居民。</summary>
    private static void Organize(City city, DistrictMap map, DistrictPlanner planner)
    {
        planner.Retain();
        if (map.Areas.Count == 1) return;
        var homes = new Dictionary<int, int>();
        foreach (var village in map.Areas.Where(a => a.Level == 0))
            foreach (int block in village.Parts) homes[block] = village.Id;
        var candidates = new List<(long, int, int)>();
        int main = homes[map.Root().Center];
        foreach (var actor in city.units)
        {
            if (actor.city != city || !VillageDutyService.IsResident(actor) || ModClass.I.SubWorldManager?.IsAway(actor) == true || !actor.isAdult() || actor.isKing() || actor.isWarrior()) continue;
            if (!homes.TryGetValue(actor.home_building?.current_tile?.zone?.id ?? -1, out int id) &&
                (!map.Homes.TryGetValue(actor.id, out id) || map.Get(id)?.Level != 0)) id = main;
            candidates.Add((actor.id, id, actor.stewardship));
        }
        planner.Organize(candidates);
    }

    /// <summary>试算现有聚落的接壤关系，不派遣家庭，不占用新土地。</summary>
    internal static DistrictMap Preview(City city, KingdomMilitaryPolicy policy, DistrictMap before,
        Dictionary<int, DistrictBlock> blocks, out int teams, out bool locked, out bool militaryLimit)
    {
        var map = new DistrictMap
        {
            Next = before.Next, Areas = before.Areas.Select(a => a.CopyBoundary()).ToList(),
            Locked = new HashSet<int>(before.Locked), Applied = before.Applied, Homes = before.Homes
        };
        var planner = Planner(city, blocks, policy.Administration, map);
        Organize(city, map, planner);
        planner.Develop(map, (int)WorldCalendar.MonthsSince(0), false);
        var groups = planner.Groups(map, policy.SquadsPerBattalion);
        teams = groups.Count;
        militaryLimit = groups.GroupBy(g => g.Camp).Any(g => g.Count() > policy.SquadsPerBattalion) ||
            groups.Select(g => g.Camp).Distinct().Count() > policy.BattalionsPerArmy;
        locked = before.Locked.Any(i => blocks.ContainsKey(i) && before.At(i)?.Id != map.At(i)?.Id);
        return map;
    }

    /// <summary>列出当前行政索引中有资格接收的邻村和上级。正式执行时重新检查连接与兵额。</summary>
    internal static IEnumerable<(District target, int operation)> Targets(VillageMilitaryData state, int block)
    {
        var map = state.Districts;
        if (!state.Policy.Administration.Enabled || map.Locked.Contains(block) ||
            !state.Local.Owners.TryGetValue(block, out var from) || map.Manager(from) != from) yield break;
        foreach (var to in map.Areas)
        {
            if (to == from || to.Level > 1 || map.Manager(to) != to) continue;
            int operation = to.Level == 0 ? 1 : 2;
            if (Eligible(map, state.Local.Blocks, block, from, to, operation)) yield return (to, operation);
        }
    }

    /// <summary>菜单和最终提交共用接收地、面积和负责人限制。</summary>
    private static bool Eligible(DistrictMap map, Dictionary<int, DistrictBlock> blocks, int block,
        District from, District to, int operation)
    {
        var source = operation == 1 ? from : map.Get(from.Parent);
        if (source == null || source == to || source.Level != to.Level || source.Parent != to.Parent ||
            operation == 1 && (blocks[block].Fire || from.Center == block || !blocks[block].Neighbours.Any(to.Parts.Contains) ||
                blocks[block].Effective && to.Parts.Count(i => blocks[i].Effective) >= map.Applied.VillageMaximum) ||
            operation == 2 && (source.Level != 1 || from.Parts.Contains(source.Center) || from.Parts.Any(map.Locked.Contains) ||
                source.Parts.Count <= AdministrationRules.MinimumChildren || to.Parts.Count >= to.Capacity || to.Chief == 0)) return false;
        return true;
    }

    /// <summary>玩家选中的地块可锁定、转村或连同整个村调镇，提交前检查中心、面积和连接。</summary>
    internal static bool Edit(City city, VillageMilitaryData state, int block, int target, int operation)
    {
        var map = state.Districts;
        var from = map.At(block);
        if ((uint)operation > 2 || from == null || !state.Policy.Administration.Enabled || !state.Local.Blocks.ContainsKey(block) ||
            World.world.zone_calculator.getZoneByID(block).city != city) return false;
        if (operation == 0)
        {
            if (!map.Locked.Add(block)) map.Locked.Remove(block);
            state.Local.Month = -1;
            state.NextUpdate = 0;
            return true;
        }
        var to = map.Get(target);
        if (to == null || from == to || map.Locked.Contains(block) || map.Manager(to) != to ||
            map.Manager(from) != from) return false;
        var blocks = Inspect(city);
        var planner = Planner(city, blocks, map.Applied, map);
        if (!new HashSet<int>(blocks.Keys).SetEquals(LandIds())) return false;
        var source = operation == 1 ? from : map.Get(from.Parent);
        int unit = operation == 1 ? block : from.Id;
        if (!Eligible(map, blocks, block, from, to, operation)) return false;
        source.Parts.Remove(unit);
        to.Parts.Add(unit);
        if (operation == 2) from.Parent = to.Id;
        var proposed = planner.Groups(map, state.Policy.SquadsPerBattalion);
        if (operation == 1 && !planner.Mature(source) || !planner.Connected(map, source) || !planner.Connected(map, to) ||
            proposed.GroupBy(g => g.Camp).Any(g => g.Count() > state.Policy.SquadsPerBattalion))
        {
            source.Parts.Add(unit); to.Parts.Remove(unit);
            if (operation == 2) from.Parent = source.Id;
            return false;
        }
        map.Locked.Add(block);
        state.Local.Blocks = blocks;
        planner.Develop(map, (int)WorldCalendar.MonthsSince(0), !city.kingdom.getWars().Any());
        state.Local.Index(city, state, planner);
        state.NextUpdate = 0;
        return true;

        IEnumerable<int> LandIds() => map.Areas.Where(a => a.Level == 0).SelectMany(a => a.Parts);
    }

    /// <summary>每月一次。单纯改称谓和调兵权时，保留实际边界、军籍与驻地。</summary>
    internal void Update(City city, VillageMilitaryData state)
    {
        var rules = state.Policy.Administration;
        if (!rules.Enabled)
        {
            Expedition.Cancel();
            Growth.Clear();
            if (Month != -1 || Blocks.Count != 0 || state.Districts.Guards.Count > 0)
            {
                Month = -1; Groups = null; Conflict = false;
                Population.Clear(); Blocks.Clear(); Owners.Clear(); Offices.Clear();
                FarmZones.Clear(); Housing.Clear(); Alerts.Clear(); state.Districts.Guards.Clear();
                Pending = false;
            }
            return;
        }
        int month = (int)WorldCalendar.MonthsSince(0);
        Expedition.Travel(city, state, month);
        if (Month == month && Blocks.Count == city.zones.Count) return;
        DistrictConstruction.SyncStore(city);
        Month = month;
        var old = state.Districts;
        Blocks = Inspect(city);
        if (Blocks.Count == 0)
        {
            Growth.Clear(); Owners.Clear(); Offices.Clear(); FarmZones.Clear(); Housing.Clear();
            Population.Clear(); Alerts.Clear(); Groups = null; old.Guards.Clear(); return;
        }
        bool peace = !city.isInDanger() && !city.kingdom.getWars().Any() && !city.isGettingCaptured();
        var planner = Planner(city, Blocks, rules, old);
        Organize(city, old, planner);
        // 沿用原版建城命名入口，东人词库与其他文化命名规则在此生效。
        old.NamePlaces(city.name, (area, attempt) =>
        {
            var resident = city.units.FirstOrDefault(a => VillageDutyService.IsResident(a) &&
                old.Homes.TryGetValue(a.id, out int id) && id == area.Id && a.culture == city.getCulture())
                ?? city.units.FirstOrDefault(a => VillageDutyService.IsResident(a) && a.culture == city.getCulture())
                ?? city.leader ?? city.units.FirstOrDefault(VillageDutyService.IsResident);
            return resident?.generateName(MetaType.City, unchecked(city.id * 1000003L + area.Id * 31L + attempt));
        });
        planner.Develop(old, month, peace);
        Index(city, state, planner, peace && !Expedition.Active);
        if (peace) Expedition.Send(city, state, planner, month);
    }

    /// <summary>住房优先，同一家庭的无房成员跟随已有住户，外出不迁户。</summary>
    internal void Index(City city, VillageMilitaryData state, DistrictPlanner planner, bool settle = false)
    {
        var map = state.Districts;
        Owners.Clear(); Offices.Clear(); Population.Clear(); FarmZones.Clear();
        foreach (var area in map.Areas.Where(a => a.Level == 0))
        {
            var office = map.Manager(area);
            if (!FarmZones.TryGetValue(office.Id, out var zones)) FarmZones.Add(office.Id, zones = new());
            zones.AddRange(area.Parts);
            foreach (int id in area.Parts) { Owners[id] = area; Offices[id] = office; }
        }
        var households = new Dictionary<long, int>();
        var homes = new Dictionary<long, int>();
        int main = Owners[map.Root().Center].Id;
        foreach (var actor in city.units)
        {
            if (actor.city != city || !VillageDutyService.IsResident(actor)) continue;
            // 拆房、等待施工或临时外出时保留原户籍。新生儿优先跟随成年家属。
            if (actor.home_building?.current_tile?.zone is { } z && Owners.TryGetValue(z.id, out var v))
                homes[actor.id] = v.Id;
            else if (map.Homes.TryGetValue(actor.id, out int saved) && map.Get(saved)?.Level == 0)
                homes[actor.id] = saved;
            else continue;
            if (actor.family != null && (actor.isAdult() || !households.ContainsKey(actor.family.id)))
                households[actor.family.id] = homes[actor.id];
        }
        foreach (var actor in city.units)
        {
            if (actor.city != city || !VillageDutyService.IsResident(actor)) continue;
            if (!homes.TryGetValue(actor.id, out int v))
            {
                if (actor.family == null || !households.TryGetValue(actor.family.id, out v))
                {
                    v = actor.current_tile?.zone is { } zone && Owners.TryGetValue(zone.id, out var current)
                        ? current.Id : main;
                    if (actor.family != null) households[actor.family.id] = v;
                }
                homes[actor.id] = v;
            }
        }
        map.Homes = homes;
        planner.ElectVillages(city.units.Where(a => homes.ContainsKey(a.id) && ModClass.I.SubWorldManager?.IsAway(a) != true && a.isAdult() && !a.isWarrior() && !a.isKing())
            .Select(a => (a.id, homes[a.id], a.stewardship)));
        Growth.Refresh(city, map, this, planner);
        DistrictSettlement.Update(city, state, settle);
        foreach (int v in homes.Values) Count(v, 1);
        foreach (var block in Blocks.Values)
            if (block.Delegated > 0 && Owners.TryGetValue(block.Id, out var village))
                Count(village.Id, block.Delegated);
        void Count(int v, int amount)
        {
            for (var area = map.Get(v); area != null; area = map.InCountySeat(area) ? map.Top(area) : map.Get(area.Parent))
            {
                Population.TryGetValue(area.Id, out int n);
                Population[area.Id] = n + amount;
            }
        }
        Groups = planner.Groups(map, state.Policy.SquadsPerBattalion);
        Conflict = !map.Applied.SamePlan(state.Policy.Administration) ||
            Groups.GroupBy(g => g.Camp).Any(g => g.Count() > state.Policy.SquadsPerBattalion) ||
            Groups.Select(g => g.Camp).Distinct().Count() > state.Policy.BattalionsPerArmy;
        var guards = map.Guards;
        var camps = new Dictionary<int, int>();
        var used = new HashSet<int>();
        Pending = Groups.Count != state.Squads.Count || guards.Count != Owners.Values.Select(v => v.Id).Distinct().Count();
        foreach (var group in Groups)
        {
            if (Pending) break;
            if (!guards.TryGetValue(group.Villages[0], out int id) || !used.Add(id) ||
               group.Villages.Any(v => !guards.TryGetValue(v, out int n) || n != id)) { Pending = true; break; }
            var squad = state.Squads.Find(s => s.Id == id);
            if (squad == null || (camps.TryGetValue(group.Camp, out int camp) ? camp != squad.BattalionId :
                camps.ContainsValue(squad.BattalionId))) { Pending = true; break; }
            camps[group.Camp] = squad.BattalionId;
        }
    }

    /// <summary>等旧队全部能安全交接，再按原守区和实际户籍匹配队号。空队也保留。</summary>
    internal void Bind(City city, VillageMilitaryData data, List<Actor> active)
    {
        if (!Pending || Conflict || Groups == null || VillageMilitaryActivities.IsOrdered(city) ||
            !active.All(VillageDutyService.CanChangeAssignment)) return;
        var map = data.Districts;
        var remaining = new List<VillageSquad>(data.Squads);
        var squads = new List<VillageSquad>();
        var camps = new Dictionary<int, VillageBattalion>();
        var guards = new Dictionary<int, int>();
        var retained = new HashSet<int>();
        foreach (var g in Groups)
            if (map.Guards.TryGetValue(g.Villages[0], out int prior)) retained.Add(prior);
        foreach (var g in Groups)
        {
            map.Guards.TryGetValue(g.Villages[0], out int prior);
            var team = remaining.Find(s => s.Id == prior) ?? remaining.Where(s => !retained.Contains(s.Id))
                .OrderByDescending(s => s.Members.Keys.Count(id => map.Homes.TryGetValue(id, out int v) && g.Villages.Contains(v)))
                .ThenBy(s => s.Id).FirstOrDefault() ?? new VillageSquad { Id = data.NextId++ };
            remaining.Remove(team);
            if (!camps.TryGetValue(g.Camp, out var camp))
            {
                camp = data.Battalions.Find(b => b.Id == team.BattalionId && !camps.ContainsValue(b))
                    ?? new VillageBattalion { Id = data.NextId++ };
                camps[g.Camp] = camp;
            }
            VillageMilitaryService.Cancel(team);
            team.BattalionId = camp.Id;
            squads.Add(team);
            foreach (int v in g.Villages) guards[v] = team.Id;
        }
        foreach (var removed in remaining)
        {
            VillageMilitaryService.Cancel(removed);
            foreach (long id in removed.Members.Keys) data.Memberships.Remove(id);
        }
        data.Squads = squads;
        data.Battalions = camps.Values.ToList();
        map.Guards = guards;
        data.FormationOffsets.Clear();
        data.FormationDirty = data.AppointmentsDirty = true;
        Pending = false;
    }

    /// <summary>优先本村再同镇，范围相同时优先缺员最多的队伍。</summary>
    internal VillageSquad Vacancy(VillageMilitaryData data, Actor actor)
    {
        var map = data.Districts;
        map.Homes.TryGetValue(actor.id, out int home);
        return data.Squads.Where(s => s.Members.Count < data.Policy.SquadSize)
            .OrderBy(s => Distance(map, home, s.Id)).ThenBy(s => s.Members.Count).ThenBy(s => s.Id).FirstOrDefault();
    }

    /// <summary>先给空缺最大的守区物色合格候选人。</summary>
    internal Dictionary<long, int> RecruitPriorities(VillageMilitaryData data, List<Actor> candidates)
    {
        var target = data.Squads.OrderBy(s => s.Members.Count).ThenBy(s => s.Id).First();
        return candidates.ToDictionary(a => a.id, a => data.Districts.Homes.TryGetValue(a.id, out int v) ?
            Distance(data.Districts, v, target.Id) : 3);
    }

    /// <summary>联防队以所辖各村中最近的一处计算。</summary>
    internal static int Distance(DistrictMap map, int home, int squad)
    {
        int best = 2;
        foreach (var pair in map.Guards)
            if (pair.Value == squad) best = Math.Min(best, map.Distance(home, pair.Key));
        return best;
    }
}
