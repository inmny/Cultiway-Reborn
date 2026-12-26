using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.VillageMilitary;
using strings;

namespace Cultiway.Content.Administration;

/// <summary>复用原版举旗占地任务。选定边界后记录出发辖区，到达时只登记当前一块。</summary>
internal sealed class DistrictGrowth
{
    /// <summary>各级共用原版步行举旗任务和每个人的冷却记录。</summary>
    private static DecisionAsset claim;
    /// <summary>尚未达到村下限或存在无地农户的驻地。</summary>
    private readonly HashSet<int> urgent = new();
    /// <summary>在职人员及其辖区。</summary>
    private Dictionary<long, District> chiefs = new();
    /// <summary>一次行程对应一块边界和一个目标，换任时取消。</summary>
    private readonly Dictionary<long, (int from, int target)> trips = new();
    /// <summary>最近一次正式划界的规则与地块。</summary>
    private DistrictPlanner planner;

    /// <summary>沿用原版扩地条件，行政启用后由各级在职人员领取任务。</summary>
    internal static void Init()
    {
        claim = AssetManager.decisions_library.get("claim_land");
        var allowed = claim.action_check_launch;
        claim.action_check_launch = actor => allowed(actor) &&
            (Active(actor.city) is not { } growth || growth.chiefs.ContainsKey(actor.id));
    }

    /// <summary>只接管已启用并登记了辖区的城市。</summary>
    internal static DistrictGrowth Active(City city)
    {
        if (city == null) return null;
        var state = VillageMilitaryService.FindCachedState(city.id);
        return state?.Policy.Administration.Enabled == true && state.Local.Growth.planner != null
            ? state.Local.Growth : null;
    }

    /// <summary>只给新任负责人补上原版占地决策，不改变职业，原版领袖不重复登记。</summary>
    internal static void Register(Actor actor)
    {
        if (claim == null || Active(actor.city)?.chiefs.ContainsKey(actor.id) != true ||
            Array.IndexOf(actor.decisions, claim, 0, actor.decisions_counter) >= 0) return;
        if (actor.decisions_counter == actor.decisions.Length)
            Array.Resize(ref actor.decisions, actor.decisions_counter + 1);
        actor.decisions[actor.decisions_counter++] = claim;
    }

    /// <summary>仅在任职变化时让原版重建该居民的决策清单。</summary>
    internal void Refresh(City city, DistrictMap map, DistrictRuntime local, DistrictPlanner current)
    {
        planner = current;
        urgent.Clear();
        foreach (var pair in local.FarmZones)
            if (pair.Value.Count(i => current.Blocks[i].Effective) < map.Applied.Village) urgent.Add(pair.Key);
        if (FamilyFarmService.IsPrivate(city))
        {
            var farms = FamilyFarmService.State(city);
            var owners = new HashSet<long>(farms.Data.Plots.Select(p => p.Owner));
            foreach (var pair in farms.Farmers)
            {
                if (owners.Contains(pair.Key)) continue;
                // 农户名单可能还保留已死亡、迁出或被重新使用的居民对象。
                foreach (var farmer in pair.Value)
                {
                    if (farmer?.data == null || farmer.city != city || !farmer.isAlive() ||
                        FamilyFarmService.OwnerOf(farmer) != pair.Key ||
                        !map.Homes.TryGetValue(farmer.id, out int home)) continue;
                    if (map.Manager(map.Get(home)) is { } manager) urgent.Add(manager.Id);
                }
            }
        }
        var next = map.Offices().Where(a => a.Chief != 0).ToDictionary(a => a.Chief);
        var prior = chiefs;
        chiefs = next;
        foreach (var pair in prior)
            if (!next.TryGetValue(pair.Key, out var office) || office != pair.Value)
            {
                trips.Remove(pair.Key);
                World.world.units.get(pair.Key)?.setStatsDirty();
            }
        foreach (long id in next.Keys)
            if (!prior.ContainsKey(id)) World.world.units.get(id)?.setStatsDirty();
    }

    /// <summary>在职负责人留在本地，避免刚当选又被征走或长期在外探索。</summary>
    internal static bool IsChief(Actor actor) => Active(actor.city)?.chiefs.ContainsKey(actor.id) == true;

    /// <summary>空闲时主动安排举旗。普通驻地间隔三十秒，缺地时十二秒，不打断生产、吃饭或作战。</summary>
    internal void Dispatch(City city)
    {
        if (planner == null || !city.canGrowZones() || city.isInDanger() || city.isGettingCaptured() ||
            city.isCityUnderDangerFire()) return;
        foreach (var pair in chiefs)
        {
            var actor = World.world.units.get(pair.Key);
            if (actor?.city != city || actor.citizen_job != null || actor.isWarrior() || actor.timer_action > 0 ||
                actor.ai.job?.id is not (null or "decision" or "unit_citizen") ||
                actor.ai.task?.id is not (null or "make_decision" or "city_idle_walking" or "random_move" or "random_move_near_house") ||
                actor.isHungry() || actor.isCarryingResources() || !actor.isDecisionEnabled(claim.decision_index) ||
                !VillageDutyService.CanChangeAssignment(actor)) continue;
            int interval = urgent.Contains(pair.Value.Id) ? 12 : 30;
            if (actor.isDecisionOnCooldown(claim.decision_index, interval) || !claim.action_check_launch(actor)) continue;
            if (pair.Value.Level == 0 && !planner.CanGrow(pair.Value, pair.Value) &&
                !HasCoastalRemainder(city, pair.Value)) continue;
            actor.setDecisionCooldown(claim);
            actor.cancelAllBeh();
            actor.setTask(claim.id);
        }
    }

    /// <summary>关闭行政时撤销附加决策。</summary>
    internal void Clear()
    {
        if (planner == null) return;
        planner = null;
        foreach (long id in chiefs.Keys) World.world.units.get(id)?.setStatsDirty();
        chiefs.Clear();
        trips.Clear();
    }

    /// <summary>满额村只在边界仍有小块海岸时主动派人，不让内陆村反复空跑。</summary>
    /// <param name="city">所在城市。</param>
    /// <param name="village">已达到有效面积上限的村。</param>
    private static bool HasCoastalRemainder(City city, District village)
    {
        foreach (int id in village.Parts)
        {
            var from = World.world.zone_calculator.getZoneByID(id);
            if (!city.border_zones.Contains(from)) continue;
            foreach (var target in from.neighbours)
                if (target.city == null && target.tiles_with_ground > 0 && target.tiles_with_liquid > 0 &&
                    IsCoast(target) && DistrictBlock.CoastalRemainder(target.tiles.Count(DistrictRuntime.IsLand), true))
                    return true;
        }
        return false;
    }

    /// <summary>海岸须实际含海水，山崖、熔岩和封闭的岩地不享受面积豁免。</summary>
    /// <param name="zone">待占领区块。</param>
    private static bool IsCoast(TileZone zone) => zone.tiles.Any(t => t?.main_type?.ocean == true);

    /// <summary>先核对原版占地条件，再找负责人能够从本侧边界走到的地格。</summary>
    /// <param name="actor">举旗负责人。</param>
    /// <param name="from">己方边界。</param>
    /// <param name="target">待占领区块。</param>
    private static WorldTile Landing(Actor actor, TileZone from, TileZone target)
    {
        var island = actor.current_tile?.region?.island;
        if (island == null || from.city != actor.city || target.city == actor.city || target.tiles_with_ground <= 0 ||
            target.isZoneOnFire() || !actor.city.isZoneToClaimStillGood(actor, target, from.centerTile)) return null;
        var edge = DistrictRuntime.Crossing(from, target, island);
        if (edge == null) return null;
        var center = target.centerTile;
        return center?.region?.island == island && DistrictRuntime.CanStand(center) ? center : edge;
    }

    /// <summary>未占领的地暂时无法通过原版归属检查。只预估地基，正式施工照常核对文化布局和间距。</summary>
    /// <param name="zone">候选区块。</param>
    /// <param name="house">该城市的基础民房。</param>
    /// <param name="people">当地主要亚种，用于判断群系适应性。</param>
    /// <param name="origin">原版建房使用的城市所在岛屿。</param>
    /// <param name="rows">本轮重复使用的空地记录。</param>
    private static (int land, bool buildable) InspectSite(TileZone zone, BuildingAsset house,
        Subspecies people, WorldTile origin, int[] rows)
    {
        int land = 0;
        Array.Clear(rows, 0, rows.Length);
        bool checkTags = house?.check_for_adaptation_tags == true && people != null;
        bool checkBiome = !WorldLawLibrary.world_law_roots_without_borders.isEnabled();
        foreach (var tile in zone.tiles)
        {
            if (!DistrictRuntime.IsLand(tile)) continue;
            land++;
            if (house == null || tile.Type == null || tile.region?.island == null ||
                tile.region.island != origin?.region?.island || tile.Type.block || tile.Type.liquid ||
                tile.top_type?.wall == true || tile.Type.road || RoadConstruction.IsRoad(tile) ||
                tile.building != null && !tile.building.asset.flora ||
                house.only_build_tiles && !tile.Type.can_build_on ||
                checkTags && tile.Type.only_allowed_to_build_with_tag is { } tag && !people.hasMetaTag(tag) ||
                checkBiome && !house.isOverlaysBiomeTags(tile.Type) || !tile.canBuildOn(house)) continue;
            rows[tile.y % rows.Length] |= 1 << (tile.x % rows.Length);
        }
        return (land, house?.fundament is { } f && DistrictBlock.FitsHouse(rows, f.width, f.height));
    }

    /// <summary>先筛合法边界，再按实际管理驻地从内向外补地。同等条件下优先能分田的区块。</summary>
    /// <param name="actor">正在领取举旗任务的负责人。</param>
    internal WorldTile Choose(Actor actor)
    {
        trips.Remove(actor.id);
        if (!chiefs.TryGetValue(actor.id, out var office) || !actor.city.canGrowZones() ||
            actor.isWarrior() || !actor.isAdult()) return null;
        var state = VillageMilitaryService.FindCachedState(actor.city.id);
        var map = state.Districts;
        var zones = World.world.zone_calculator;
        var range = actor.city.getZoneRange();
        var farms = FamilyFarmService.IsPrivate(actor.city) ? FamilyFarmService.Get(actor.city) : null;
        var orders = actor.city.getActorAsset()?.architecture_asset?.building_ids_for_construction;
        var house = orders != null && orders.TryGetValue(S_BuildOrder.order_house_0, out var key)
            ? AssetManager.buildings.get(key) : null;
        var people = actor.city.getMainSubspecies();
        var cityTile = actor.city.getTile();
        var rows = new int[Config.CITY_ZONE_SIZE];
        var seen = new HashSet<(int manager, int target)>();
        var reserved = new HashSet<int>();
        foreach (var trip in trips)
            if (World.world.units.get(trip.Key)?.isTask("claim_land") == true) reserved.Add(trip.Value.target);
        (bool, int, int, bool, bool, int, int) best = default;
        int bestLand = 0;
        bool? bestFarm = null;
        WorldTile result = null;
        foreach (var village in map.Areas.Where(a => planner.CanDirectGrowth(office, a)))
        {
            var manager = map.Manager(village);
            bool coastOnly = !planner.CanGrow(office, village);
            bool local = manager == office;
            bool need = urgent.Contains(manager.Id);
            var origin = zones.getZoneByID(manager.Center);
            foreach (int id in village.Parts)
            {
                var from = zones.getZoneByID(id);
                if (!actor.city.border_zones.Contains(from)) continue;
                foreach (var target in from.neighbours)
                {
                    if (target.city == actor.city || map.Locked.Contains(target.id) || reserved.Contains(target.id) ||
                        seen.Contains((manager.Id, target.id))) continue;
                    int dx = target.x - origin.x, dy = target.y - origin.y;
                    if (dx * dx + dy * dy > range * range || coastOnly && target.tiles_with_liquid == 0) continue;
                    var landing = Landing(actor, from, target);
                    if (landing == null) continue;
                    // 同一块地有多条入口时，只在找到可通行的入口后去重。
                    seen.Add((manager.Id, target.id));
                    bool coast = IsCoast(target);
                    var site = InspectSite(target, house, people, cityTile, rows);
                    if (coastOnly && !DistrictBlock.CoastalRemainder(site.land, coast)) continue;
                    int edges = 0, cityEdges = 0;
                    foreach (var n in target.neighbours)
                    {
                        if (n.city != actor.city) continue;
                        cityEdges++;
                        if (state.Local.Offices.TryGetValue(n.id, out var owner) && owner == manager) edges++;
                    }
                    var score = DistrictBlock.GrowthRank(dx, dy, site.land, site.buildable, edges, local, need, coast, cityEdges);
                    int order = result == null ? -1 : score.CompareTo(best);
                    if (order > 0) continue;
                    bool? farm = null;
                    if (order == 0)
                    {
                        // 整块农田检查较贵，仅在前面的条件全部相同时才做。
                        bestFarm ??= farms != null && FamilyFarmService.FitsFarm(result.zone, farms);
                        farm = farms != null && FamilyFarmService.FitsFarm(target, farms);
                        if ((farm.Value, site.land, -target.id).CompareTo((bestFarm.Value, bestLand, -result.zone.id)) <= 0)
                            continue;
                    }
                    best = score;
                    bestFarm = farm;
                    bestLand = site.land;
                    result = landing;
                    trips[actor.id] = (id, target.id);
                }
            }
        }
        return result;
    }

    /// <summary>举旗后重新检查任职、目标、接壤和村上限，只有原版确实写入城市才登记归属并发放奖励。</summary>
    internal bool Finish(Actor actor)
    {
        if (!trips.TryGetValue(actor.id, out var trip)) return false;
        trips.Remove(actor.id);
        var city = actor.city;
        var target = actor.current_tile?.zone;
        if (target?.id != trip.target || !chiefs.TryGetValue(actor.id, out var office) || !city.canGrowZones() ||
            actor.isWarrior() || !actor.isAdult()) return false;
        var state = VillageMilitaryService.FindCachedState(city.id);
        var village = state.Districts.At(trip.from);
        var from = World.world.zone_calculator.getZoneByID(trip.from);
        bool EffectiveNow(int id)
        {
            var zone = World.world.zone_calculator.getZoneByID(id);
            return zone.city == city && zone.tiles.Count(DistrictRuntime.IsLand) >= DistrictBlock.MinimumLand;
        }
        if (!DistrictRuntime.CanStand(actor.current_tile) || state.Districts.Locked.Contains(target.id) ||
            !from.neighbours.Contains(target) || Landing(actor, from, target) == null ||
            !planner.CanGrow(office, village, target.tiles.Count(DistrictRuntime.IsLand), IsCoast(target), EffectiveNow)) return false;
        city.addZone(target);
        if (target.city != city) return false;
        // 失地与收复可能发生在同一轮统计内，避免相同区块留下两份归属。
        state.Districts.At(target.id)?.Parts.Remove(target.id);
        village.Parts.Add(target.id);
        state.Local.Month = -1;
        state.NextUpdate = 0;
        actor.addLoot(SimGlobals.m.coins_for_zone);
        return true;
    }
}
