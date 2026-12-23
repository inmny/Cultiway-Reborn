using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cultiway.Content.Systems.Logic;

internal sealed partial class CityStreetSystem
{
    /// <summary>支路可以腾给扩建，前提是保留下来的建筑之间有路可走。</summary>
    /// <param name="city">管理街道的村庄。</param>
    /// <param name="site">准备扩建的中心格。</param>
    /// <param name="footprint">新住宅的地基。</param>
    /// <param name="roads">本次要腾出的普通支路。</param>
    /// <param name="retiringId">配额重建中原住宅的编号。</param>
    /// <param name="removed">因占用地基而要腾退的建筑。</param>
    internal static bool CanReplaceBranches(City city, WorldTile site, BuildingFundament footprint,
        List<(WorldTile tile, TopTileType surface)> roads, long retiringId, ISet<Building> removed = null)
    {
        if (instance?.map == null || instance.map != World.world.map_stats) return true;
        var visited = new HashSet<StreetLink>();
        foreach (var (tile, _) in roads)
        {
            if (!instance.byTile.TryGetValue(tile.tile_id, out var linksUsingRoad)) continue;
            foreach (var link in linksUsingRoad)
            {
                if (link.From == retiringId || link.To == retiringId || !visited.Add(link)) continue;
                if (GetEnds(link, out var from, out var to) == city &&
                    removed?.Contains(from) != true && removed?.Contains(to) != true &&
                    !CityStreetPlanner.HasRoadConnection(from, to, city, Occupies)) return false;
            }
        }
        return true;

        bool Occupies(WorldTile tile) =>
            tile.x >= site.x - footprint.left && tile.x <= site.x + footprint.right &&
            tile.y >= site.y - footprint.bottom && tile.y <= site.y + footprint.top;
    }

    /// <summary>让新建筑或孤立路段接入主街。路网刚起步时，从附近设施引出第一条路。</summary>
    /// <param name="id">需要接路的建筑编号。</param>
    /// <param name="allowPaving">本次是否可以修支路。</param>
    /// <param name="sameBankOnly">主街隔水且无法架桥时，仍可接入本岸街道。</param>
    private IEnumerable Attach(long id, bool allowPaving, bool sameBankOnly = false)
    {
        var from = World.world.buildings.get(id);
        if (!CityStreetPlanner.CanServe(from)) yield break;
        var city = from.city;
        allowPaving &= city.hasCulture() && city.culture.canUseRoads();
        var at = from.current_tile;
        if (!allowPaving && (byBuilding.ContainsKey(id) ||
            !CityStreetPlanner.Approaches(from, city).Any(CityStreetPlanner.IsPassableRoad))) yield break;

        var hub = city.getBuildingOfType("type_hall");
        if (!CanTarget(hub))
            hub = city.getBuildingOfType("type_bonfire");
        bool hasHub = CanTarget(hub);
        long hubId = hasHub ? hub.id : -1;
        var main = new HashSet<WorldTile>();
        if (allowPaving && hasHub)
            foreach (var step in CityStreetPlanner.FindMainStreets(hub, city, buildingWork, main)) yield return step;
        if (!StillAtOrigin()) yield break;

        HashSet<WorldTile> existingStarts = null;
        if (byBuilding.TryGetValue(id, out var priorLinks))
        {
            var tiles = World.world.tiles_list;
            if (main.Count == 0 || priorLinks.Any(link => link.Tiles.Any(index => main.Contains(tiles[index])))) yield break;
            var approaches = CityStreetPlanner.Approaches(from, city);
            existingStarts = new HashSet<WorldTile>(priorLinks.Select(link =>
                tiles[link.From == id ? link.Tiles[0] : link.Tiles[link.Tiles.Length - 1]])
                .Where(tile => approaches.Contains(tile) && CityStreetPlanner.IsPassableRoad(tile)));
            if (existingStarts.Count == 0) yield break;
        }
        var exits = new Dictionary<WorldTile, (long id, int distance, bool connected)>();
        long nearestId = -1;
        int bestDistance = int.MaxValue;
        int examined = 0;

        // 有主街时只用和它实际连通的路格作为终点，避免绕到附近一块孤立路面。
        foreach (var to in city.buildings.ToArray())
        {
            if (to != from && CanTarget(to))
            {
                int distance = Toolbox.SquaredDistTile(at, to.current_tile);
                if (distance < bestDistance || distance == bestDistance && to.id < nearestId)
                {
                    nearestId = to.id;
                    bestDistance = distance;
                }
                var choice = (to.id, distance, byBuilding.ContainsKey(to.id));
                foreach (var tile in CityStreetPlanner.Approaches(to, city))
                {
                    if (!CityStreetPlanner.IsPassableRoad(tile) || main.Count != 0 && !main.Contains(tile)) continue;
                    if (!exits.TryGetValue(tile, out var prior) || Prefer(choice, prior)) exits[tile] = choice;
                }
            }
            if (++examined % 12 == 0)
            {
                yield return null;
                if (!StillAtOrigin()) yield break;
            }
        }
        if (nearestId < 0) yield break;

        if (allowPaving && main.Count == 0 && exits.Count == 0)
        {
            var nearest = World.world.buildings.get(nearestId);
            hub = hasHub ? World.world.buildings.get(hubId) : null;
            if (hub != from && CanTarget(hub) &&
                Toolbox.SquaredDistTile(at, hub.current_tile) <= CityStreetPlanner.MaximumRoadSteps * CityStreetPlanner.MaximumRoadSteps)
                nearest = hub;
            if (!CityStreetPlanner.CanServe(nearest) || nearest.city != city) yield break;
            foreach (var entrance in CityStreetPlanner.ConstructionEntrances(nearest, city))
                exits[entrance] = (nearest.id, bestDistance, false);
        }

        var route = new List<WorldTile>();
        foreach (var step in CityStreetPlanner.Search(from, city, exits.Keys, allowPaving, route, existingStarts)) yield return step;
        if (!StillAtOrigin() || existingStarts == null && byBuilding.ContainsKey(id)) yield break;
        if (route.Count == 0)
        {
            // 河道过宽、桥头被占时，不让对岸的主街阻止本岸村民修路。
            if (!sameBankOnly && allowPaving && existingStarts == null &&
                exits.Keys.Any(tile => tile.region?.island != at.region.island))
                foreach (var step in Attach(id, true, true)) yield return step;
            yield break;
        }
        var target = World.world.buildings.get(exits[route[route.Count - 1]].id);
        if (!CityStreetPlanner.CanServe(target) || target.city != city) yield break;
        if (!CityStreetPlanner.TryConnect(from, target, city, route, allowPaving)) yield break;
        var link = new StreetLink { From = id, To = target.id, Tiles = route.Select(t => t.tile_id).ToArray() };
        if (links.TryGetValue(Key(link), out var replaced))
        {
            if (replaced.From != id) route.Reverse();
            ReplaceRoute(replaced, route);
            blocked.Remove(replaced);
        }
        else Add(link);
        QueueWorks(city, route);

        bool StillAtOrigin() => CityStreetPlanner.CanServe(from) && from.id == id &&
            from.current_tile == at && from.city == city;

        bool CanTarget(Building building) => CityStreetPlanner.CanServe(building) && building.city == city &&
            (allowPaving && !sameBankOnly || at.region?.island == building.current_tile.region.island);

        static bool Prefer((long id, int distance, bool connected) candidate, (long id, int distance, bool connected) prior)
        {
            if (candidate.connected != prior.connected) return candidate.connected;
            return candidate.distance < prior.distance || candidate.distance == prior.distance && candidate.id < prior.id;
        }
    }

    /// <summary>读取道路关系的两个有效端点，防止继续为旧址或已毁建筑施工。</summary>
    /// <param name="link">正在检查的道路关系。</param>
    /// <param name="from">起点建筑。</param>
    /// <param name="to">终点建筑。</param>
    private static City GetEnds(StreetLink link, out Building from, out Building to)
    {
        var buildings = World.world.buildings;
        from = buildings.get(link.From);
        to = buildings.get(link.To);
        // 桥被冲毁后两岸暂时分离，保留建筑关系供后续修复。
        return CityStreetPlanner.CanServe(from) && CityStreetPlanner.CanServe(to) && from.city == to.city ? from.city : null;
    }

    /// <summary>先查现有绕道，再试原址补通，最后寻找能合法施工的替代路线。</summary>
    /// <param name="link">受到破坏或入口变化影响的建筑对。</param>
    private IEnumerable Repair(StreetLink link)
    {
        if (!links.ContainsKey(Key(link))) yield break;
        var city = GetEnds(link, out var from, out var to);
        if (city == null)
        {
            Remove(link);
            yield break;
        }

        var tiles = World.world.tiles_list;
        var old = link.Tiles.Select(id => tiles[id]).ToList();
        if (CityStreetPlanner.TryConnect(from, to, city, old, false))
        {
            blocked.Remove(link);
            yield break;
        }

        var targetRoads = CityStreetPlanner.Approaches(to, city);
        targetRoads.RemoveWhere(t => !CityStreetPlanner.IsPassableRoad(t));
        var route = new List<WorldTile>();
        foreach (var step in CityStreetPlanner.Search(from, city, targetRoads, false, route)) yield return step;
        if (GetEnds(link, out from, out to) != city || !links.ContainsKey(Key(link))) yield break;

        if (!CityStreetPlanner.TryConnect(from, to, city, route, false))
        {
            if (CityStreetPlanner.TryConnect(from, to, city, old, true))
            {
                blocked.Remove(link);
                QueueWorks(city, old);
                yield break;
            }
            targetRoads.UnionWith(CityStreetPlanner.ConstructionEntrances(to, city));
            foreach (var step in CityStreetPlanner.Search(from, city, targetRoads, true, route)) yield return step;
            if (GetEnds(link, out from, out to) != city || !links.ContainsKey(Key(link))) yield break;
            if (!CityStreetPlanner.TryConnect(from, to, city, route, true))
            {
                blocked.Add(link);
                foreach (int id in link.Tiles)
                    if (buildingWork.TryGetValue(id, out long owner) && byTile[id].Count == 1)
                    {
                        World.world.cities.get(owner)?.road_tiles_to_build.Remove(tiles[id]);
                        buildingWork.Remove(id);
                    }
                yield break;
            }
        }
        blocked.Remove(link);
        ReplaceRoute(link, route);
        QueueWorks(city, route);
    }

    /// <summary>先登记新增路格再释放旧路格，共用部分的计数保持不变。</summary>
    /// <param name="link">仍然有效的建筑关系。</param>
    /// <param name="route">替换后的实际线路。</param>
    private void ReplaceRoute(StreetLink link, List<WorldTile> route)
    {
        var replacement = route.Select(t => t.tile_id).ToArray();
        foreach (int id in replacement.Except(link.Tiles)) Index(byTile, id, link);
        foreach (int id in link.Tiles.Except(replacement)) Release(id, link);
        link.Tiles = replacement;
    }

    /// <summary>只将尚未铺好的格子交给筑路工，已有地表直接计入共用路线。</summary>
    /// <param name="city">施工村庄。</param>
    /// <param name="route">已经确认的道路关系。</param>
    private void QueueWorks(City city, List<WorldTile> route)
    {
        bool instant = DebugConfig.isOn(DebugOption.CityFastConstruction);
        var needed = new List<WorldTile>();
        foreach (var tile in route)
        {
            if (CityStreetPlanner.IsPassableRoad(tile)) continue;
            if (!instant && buildingWork.TryGetValue(tile.tile_id, out long owner) &&
                World.world.cities.get(owner) is { } crew && crew.isAlive() && crew.road_tiles_to_build.Contains(tile))
                continue;
            buildingWork[tile.tile_id] = city.id;
            if (instant)
            {
                var previous = StreetGround.Capture(tile);
                MapAction.createRoadTile(tile);
                if (CityStreetPlanner.IsPassableRoad(tile)) Apply(new Change(ChangeKind.Paved, city.id, tile, ground: previous));
            }
            else needed.Add(tile);
        }
        if (needed.Count != 0) city.addRoads(needed);
    }

    /// <summary>确认零计数道路仍闲置后恢复地表。仍服务主干或正在等候支路重接的格子延后。</summary>
    private void Recycle()
    {
        if (recycleQueue.Count == 0 || Time.realtimeSinceStartup < nextRecycle) return;
        int budget = Mathf.Min(16, recycleQueue.Count);
        nextRecycle = Time.realtimeSinceStartup + 0.15f;
        for (int i = 0; i < budget; i++)
        {
            int id = recycleQueue.Dequeue();
            recycling.Remove(id);
            if (UseCount(id) != 0 || !managedGround.TryGetValue(id, out var ground)) continue;
            var tile = World.world.tiles_list[id];
            if (RoadConstruction.IsRoad(tile) &&
                (IntercityRoads.MaintainsRoad(tile) || WagonTransportSystem.MaintainsRoad(tile) ||
                 CitySurfaceSystem.MaintainsRoad(tile) || HasRoadBesideShoulder(tile)))
            {
                MarkRecycle(id);
                continue;
            }
            managedGround.Remove(id);
            if (!RoadConstruction.IsRoad(tile)) continue;

            var top = tile.main_type.id == ground.Base && ground.Top != null
                ? AssetManager.top_tiles.get(ground.Top) : null;
            tile.setTopTileType(top);
            foreach (var neighbor in tile.neighboursAll) MarkRecycle(neighbor.tile_id);
        }
    }

    /// <summary>路肩随相邻中心车道保留，读档后也可辨认。</summary>
    /// <param name="tile">正在等待回收的路格。</param>
    private static bool HasRoadBesideShoulder(WorldTile tile) =>
        tile.top_type == TopTileTypes.BrickRoadShoulder && tile.neighboursAll.Any(t => t.top_type == TopTileTypes.BrickRoad) ||
        tile.top_type == TopTileTypes.AsphaltRoad &&
        tile.neighboursAll.Any(t => CitySurfaceSystem.IsAsphalt(t.top_type) && CitySurfaceSystem.IsCenter(t));
}
