using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Content.Systems.Logic;

/// <summary>把有官道文化和已完工大厅的村庄接入本国首都的陆路网络。</summary>
public sealed class OfficialRoadSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>无工程时每两秒检查一次实际道路。</summary>
    private const float ScanInterval = 2f;
    /// <summary>无法通行的一对村庄等待三十秒后重新尝试。</summary>
    private const float FailedRouteInterval = 30f;
    /// <summary>每帧最多扫描的村庄地块数量。</summary>
    private const int ScanTilesPerFrame = 2048;
    /// <summary>每帧最多铺设的道路格数。</summary>
    private const int RoadTilesPerFrame = 16;
    /// <summary>当前世界的系统实例，供大厅完工通知使用。</summary>
    private static OfficialRoadSystem instance;
    /// <summary>当前正在检查、寻路或铺路的分帧工作。</summary>
    private IEnumerator work;
    /// <summary>工作所属世界，避免读档后使用旧地块。</summary>
    private MapBox world;
    /// <summary>下次开始检查的实际时间。</summary>
    private float nextScan;
    /// <summary>下一次重新尝试失败路线的实际时间。</summary>
    private float retryFailedAt;
    /// <summary>同一画面帧只推进一次。</summary>
    private int lastFrame = -1;
    /// <summary>暂时不可行的村庄连接，防止连续重复搜索。</summary>
    private readonly HashSet<(long, long)> failedPairs = new();

    /// <summary>记录当前实例。</summary>
    public OfficialRoadSystem() => instance = this;

    /// <summary>大厅完工后尽快检查，不打断已经开始的工作。</summary>
    internal static void RequestRefresh()
    {
        if (instance != null) instance.nextScan = 0f;
    }

    /// <summary>按实际帧推进少量工作，不随游戏加速在同一帧反复铺路。</summary>
    protected override void OnUpdateGroup()
    {
        if (!Config.game_loaded || World.world?.tiles_list == null || lastFrame == Time.frameCount) return;
        if (world != World.world)
        {
            ClearWorldState();
            world = World.world;
        }
        lastFrame = Time.frameCount;
        if (Time.realtimeSinceStartup >= retryFailedAt)
        {
            failedPairs.Clear();
            retryFailedAt = Time.realtimeSinceStartup + FailedRouteInterval;
        }
        if (work == null)
        {
            if (Time.realtimeSinceStartup < nextScan) return;
            work = MaintainNetwork();
        }
        if (work.MoveNext()) return;
        (work as IDisposable)?.Dispose();
        work = null;
    }

    /// <summary>切换世界时丢弃未完成工作；道路本身随原版地图保存。</summary>
    public void ClearWorldState()
    {
        (work as IDisposable)?.Dispose();
        work = null;
        world = null;
        nextScan = retryFailedAt = 0f;
        lastFrame = -1;
        failedPairs.Clear();
    }

    /// <summary>依次收集道路、从首都遍历、选择邻近村庄、分帧寻路并分批铺路。</summary>
    private IEnumerator MaintainNetwork()
    {
        nextScan = Time.realtimeSinceStartup + ScanInterval;
        List<VillageNode> nodes = CollectVillages();
        if (nodes.Count == 0) yield break;

        // 道路段之间可以通过同一村庄换接；只收集大厅所在陆地上的道路。
        var villageByCity = nodes.ToDictionary(node => node.City);
        int scanned = 0;
        foreach (VillageNode node in nodes)
        {
            foreach (TileZone zone in node.City.zones.ToArray())
            {
                if (zone.city != node.City) continue;
                foreach (WorldTile tile in zone.tiles)
                {
                    if (CitySurfaceSystem.IsCenter(tile) && CanTraverse(tile, node.Country)
                        && tile.region?.island == node.Anchor.region?.island) node.Roads.Add(tile);
                }
                scanned += zone.tiles.Length;
                if (scanned < ScanTilesPerFrame) continue;
                scanned = 0;
                yield return null;
            }
        }

        var connected = new HashSet<VillageNode>();
        foreach (VillageNode capital in nodes)
        {
            if (capital.City != capital.Country.capital) continue;
            var queue = new Queue<VillageNode>();
            var roadQueue = new Queue<WorldTile>();
            var visitedRoads = new HashSet<WorldTile>();
            var previous = new Dictionary<WorldTile, WorldTile>();
            connected.Add(capital);
            queue.Enqueue(capital);
            while (queue.Count > 0)
            {
                VillageNode current = queue.Dequeue();
                foreach (WorldTile road in current.Roads)
                {
                    if (visitedRoads.Add(road)) { roadQueue.Enqueue(road); previous[road] = null; }
                    if (++scanned < ScanTilesPerFrame) continue;
                    scanned = 0;
                    yield return null;
                }
                // 原版没有维护 road_island；直接沿实际道路行走，避免反复修同一对村庄。
                while (roadQueue.Count > 0)
                {
                    WorldTile road = roadQueue.Dequeue();
                    City owner = road.zone.city;
                    if (owner != null && CitySurfaceSystem.IsCenter(road) && villageByCity.TryGetValue(owner, out VillageNode neighbour)
                        && neighbour.Country == capital.Country
                        && road.region?.island == neighbour.Anchor.region?.island && connected.Add(neighbour))
                    {
                        queue.Enqueue(neighbour);
                        var line = new List<WorldTile>();
                        for (var t = road; t != null; t = previous[t]) line.Add(t);
                        var origin = line[line.Count - 1].zone.city;
                        if (origin != null && origin != owner) IntercityRoads.Remember(owner, origin, line, discovered: true);
                    }
                    foreach (WorldTile next in road.neighbours)
                    {
                        if (RoadConstruction.IsRoad(next) && CanTraverse(next, capital.Country)
                            && next.region?.island == capital.Anchor.region?.island && visitedRoads.Add(next))
                        { roadQueue.Enqueue(next); previous[next] = road; }
                    }
                    if (++scanned < ScanTilesPerFrame) continue;
                    scanned = 0;
                    yield return null;
                }
            }
        }

        // 只从已通首都的节点向外扩展，不让几个邻近村庄形成孤立的小圈。
        VillageNode from = null;
        VillageNode to = null;
        int bestDistance = int.MaxValue;
        foreach (VillageNode candidate in nodes)
        {
            if (connected.Contains(candidate) || !HasOfficialRoads(candidate.City)) continue;
            foreach (VillageNode target in connected)
            {
                if (candidate.Country != target.Country || candidate.Anchor.region?.island == null
                    || target.Anchor.region?.island == null
                    || failedPairs.Contains(Pair(candidate.City, target.City))) continue;
                int distance = Toolbox.SquaredDistTile(candidate.Anchor, target.Anchor);
                if (distance >= bestDistance) continue;
                from = candidate;
                to = target;
                bestDistance = distance;
            }
            yield return null;
        }
        if (from == null) yield break;

        City originalCapital = from.Country.capital;
        var path = new List<WorldTile>();
        var startBuilding = to.Anchor.building;
        var endBuilding = from.Anchor.building;
        var start = startBuilding == null ? to.Anchor : RoadConstruction.Entrance(startBuilding, from.Anchor, endBuilding);
        var endTile = endBuilding == null ? from.Anchor : RoadConstruction.Entrance(endBuilding, to.Anchor, startBuilding);
        var grade = CitySurfaceSystem.BridgeFor(from.City, to.City);
        bool CanBuild(WorldTile tile) => (CanTraverse(tile, from.Country) || RoadBridge.CanSpan(tile, grade) &&
            CanCrossTerritory(tile, from.Country)) &&
            !RoadConstruction.CoversDestination(tile, startBuilding) && !RoadConstruction.CoversDestination(tile, endBuilding);
        if (start != null && endTile != null)
        {
            foreach (object _ in IntercityRoads.Plan(start, endTile, path, CanBuild))
            {
                if (!CanContinue(from, to, originalCapital)) yield break;
                yield return null;
            }
        }
        if (path.Count == 0 || !path.TrueForAll(CanBuild) ||
            !RoadBridge.BuildRoute(path, CitySurfaceSystem.BridgeFor(from.City, to.City)))
        {
            failedPairs.Add(Pair(from.City, to.City));
            yield break;
        }

        // 从已经接通的一端向新村庄分批铺路。
        for (int i = 0; i < path.Count;)
        {
            if (!CanContinue(from, to, originalCapital)) yield break;
            int end = Math.Min(i + RoadTilesPerFrame, path.Count);
            for (; i < end; i++)
            {
                WorldTile tile = path[i];
                if (!CanBuild(tile) || tile.Type.liquid) yield break;
                if (!RoadConstruction.IsRoad(tile) || tile.building != null) MapAction.createRoadTile(tile);
            }
            yield return null;
        }
        if (CanContinue(from, to, originalCapital) && path.All(RoadConstruction.IsRoad))
            IntercityRoads.Remember(from.City, to.City, path);
        nextScan = 0f;
    }

    /// <summary>只为存在官道需求的国家收集已完工大厅和首都节点。</summary>
    /// <returns>本轮稳定的村庄列表。</returns>
    private List<VillageNode> CollectVillages()
    {
        var countries = new HashSet<Kingdom>();
        foreach (City city in world.cities.list)
        {
            if (HasOfficialRoads(city) && city.kingdom?.capital != null && Anchor(city) != null)
                countries.Add(city.kingdom);
        }
        var result = new List<VillageNode>();
        foreach (City city in world.cities.list)
        {
            if (!city.isAlive() || !countries.Contains(city.kingdom)) continue;
            WorldTile anchor = Anchor(city);
            // 大厅用于定位村庄，真正的路从地基外的入口开始。
            if (RoadConstruction.HasRoadGround(anchor) && CanCrossTerritory(anchor, city.kingdom))
                result.Add(new VillageNode(city, anchor));
        }
        return result;
    }

    /// <summary>大厅作为村庄节点；首都尚无完工大厅时使用原版城市中心。</summary>
    /// <param name="city">需要定位的村庄。</param>
    /// <returns>节点地块；普通村庄未建好大厅时返回空。</returns>
    private static WorldTile Anchor(City city)
    {
        return city.getBuildingOfType("type_hall")?.current_tile
               ?? WagonTransportSystem.AdministrativeStop(city)?.current_tile
               ?? (city.kingdom?.capital == city ? city.getTile() : null);
    }

    /// <summary>确认城市仍有官道文化。</summary>
    /// <param name="city">需要检查的村庄。</param>
    /// <returns>城市存活且文化选中官道时返回真。</returns>
    internal static bool HasOfficialRoads(City city)
    {
        return city.isAlive() && city.hasCulture() && city.culture.hasTrait(CultureTraits.OfficialRoadsId);
    }

    /// <summary>施工途中重新检查国家、首都和大厅，避免沿用失效的端点。</summary>
    /// <param name="from">待接通的村庄。</param>
    /// <param name="to">已经连通的村庄。</param>
    /// <param name="capital">开始规划时的首都。</param>
    /// <returns>原连接仍然有效时返回真。</returns>
    private static bool CanContinue(VillageNode from, VillageNode to, City capital)
    {
        return HasOfficialRoads(from.City) && to.City.isAlive()
               && from.City.kingdom == from.Country && to.City.kingdom == from.Country
               && from.Country.capital == capital && Anchor(from.City) == from.Anchor && Anchor(to.City) == to.Anchor;
    }

    /// <summary>官道可清除本国及无主陆地的占道物，经过外国时只走已有路面或空地。</summary>
    /// <param name="tile">待经过的地块。</param>
    /// <param name="country">修路的国家。</param>
    /// <returns>该格允许施工时为真。</returns>
    internal static bool CanTraverse(WorldTile tile, Kingdom country) =>
        (RoadConstruction.CanLay(tile) || RoadBridge.IsDeck(tile) && !tile.isOnFire()) && CanCrossTerritory(tile, country);

    /// <summary>按地格归属判断能否经过，外国领地只允许使用普通空地和可让路的植被。</summary>
    /// <param name="tile">已通过地形检查的地格。</param>
    /// <param name="country">修路的国家。</param>
    private static bool CanCrossTerritory(WorldTile tile, Kingdom country) =>
        tile.zone.city?.kingdom == null || tile.zone.city.kingdom == country ||
        !tile.Type.wall && !tile.Type.farm_field && (tile.building == null || tile.building.asset.flora && !tile.building.asset.wheat);

    /// <summary>统一失败连接的两端顺序。</summary>
    /// <param name="a">一端村庄。</param>
    /// <param name="b">另一端村庄。</param>
    /// <returns>不区分方向的村庄编号对。</returns>
    private static (long, long) Pair(City a, City b) => a.id < b.id ? (a.id, b.id) : (b.id, a.id);

    /// <summary>一次路网检查中固定的村庄节点。</summary>
    private sealed class VillageNode
    {
        /// <summary>村庄对象。</summary>
        internal readonly City City;
        /// <summary>收集节点时所属的国家。</summary>
        internal readonly Kingdom Country;
        /// <summary>大厅或首都中心。</summary>
        internal readonly WorldTile Anchor;
        /// <summary>该村庄所在陆地上的实际道路格子。</summary>
        internal readonly List<WorldTile> Roads = new();

        /// <summary>记录稳定的节点端点。</summary>
        /// <param name="city">村庄。</param>
        /// <param name="anchor">节点地块。</param>
        internal VillageNode(City city, WorldTile anchor)
        {
            City = city;
            Country = city.kingdom;
            Anchor = anchor;
        }
    }
}
