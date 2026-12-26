using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Friflo.Engine.ECS.Systems;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.Systems.Logic;

/// <summary>保存建筑用路关系，并按实际路面变化安排街道施工和回收。</summary>
internal sealed partial class CityStreetSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>和原版地图一起保存的街道记录。</summary>
    private const string SaveKey = "cw.content.street_connections";
    /// <summary>当前模组的街道维护系统。</summary>
    private static CityStreetSystem instance;
    /// <summary>运行状态所属的地图。</summary>
    private MapStats map;
    /// <summary>同一画面帧只处理一批工作。</summary>
    private int lastFrame = -1;
    /// <summary>读取旧档以及重新登记建筑时分帧处理。</summary>
    private IEnumerator restoring;
    /// <summary>本轮正在进行的选址或断路检查。</summary>
    private IEnumerator work;
    /// <summary>下一次检查待回收格的时刻。</summary>
    private float nextRecycle;
    /// <summary>按两个建筑编号存储唯一的道路关系。</summary>
    private readonly Dictionary<(long, long), StreetLink> links = new();
    /// <summary>按建筑查到所有涉及它的道路关系。</summary>
    private readonly Dictionary<long, HashSet<StreetLink>> byBuilding = new();
    /// <summary>按路格查到实际依赖它的建筑对，集合大小就是计数。</summary>
    private readonly Dictionary<int, HashSet<StreetLink>> byTile = new();
    /// <summary>本系统实际新铺地格的旧地表，供最后一次回收使用。</summary>
    private readonly Dictionary<int, StreetGround> managedGround = new();
    /// <summary>城门和护城河工程打通的道路，扩建时保留。</summary>
    private readonly HashSet<int> gateRoads = new();
    /// <summary>目前已交给原版筑路工的格子和委托城市编号。</summary>
    private readonly Dictionary<int, long> buildingWork = new();
    /// <summary>等待登记道路的建筑。字典保存能否新铺支路。</summary>
    private readonly Dictionary<long, bool> requests = new();
    /// <summary>按请求次序逐个找建筑的接入道路。</summary>
    private readonly Queue<long> requested = new();
    /// <summary>待复查的建筑对，同一批地形变化只登记一次。</summary>
    private readonly HashSet<StreetLink> reviews = new();
    /// <summary>当前没有可用施工线的建筑对，周围变化后再检查。</summary>
    private readonly HashSet<StreetLink> blocked = new();
    /// <summary>等待回收检查的路格。</summary>
    private readonly HashSet<int> recycling = new();
    /// <summary>按顺序检查闲置格，已被重新使用的标记直接略过。</summary>
    private readonly Queue<int> recycleQueue = new();
    /// <summary>地形和建筑入口交给模拟线程消费的变更。</summary>
    private ConcurrentQueue<Change> changes = new();

    /// <summary>为游戏入口提供路网维护实例。</summary>
    public CityStreetSystem() => instance = this;

    /// <summary>地图或建筑变动的类型。</summary>
    private enum ChangeKind { Register, ReviewBuilding, RemoveBuilding, Terrain, Paved, Shoulder, GateRoad }

    /// <summary>事件仅保存本世界的编号或地格以及施工前的表层。</summary>
    private readonly struct Change
    {
        /// <summary>变动的种类。</summary>
        internal readonly ChangeKind Kind;
        /// <summary>建筑编号或筑路城市编号。</summary>
        internal readonly long Id;
        /// <summary>发生地表改变的格子。</summary>
        internal readonly WorldTile Tile;
        /// <summary>允许新铺支路或旧路已被破坏。</summary>
        internal readonly bool Flag;
        /// <summary>施工前的地表。</summary>
        internal readonly StreetGround Ground;

        /// <summary>创建一条只属于当前地图的变动记录。</summary>
        /// <param name="kind">道路或建筑变动类型。</param>
        /// <param name="id">建筑或施工城市编号。</param>
        /// <param name="tile">发生变动的地块。</param>
        /// <param name="flag">该变动携带的施工或断路状态。</param>
        /// <param name="ground">供回收使用的旧地表。</param>
        internal Change(ChangeKind kind, long id, WorldTile tile = null, bool flag = false, StreetGround ground = default)
        {
            Kind = kind;
            Id = id;
            Tile = tile;
            Flag = flag;
            Ground = ground;
        }
    }

    /// <summary>两个建筑和沿途的地格编号。线路顺序从起点到终点。</summary>
    private sealed class StreetLink
    {
        /// <summary>起点建筑编号。</summary>
        public long From;
        /// <summary>终点建筑编号。</summary>
        public long To;
        /// <summary>实际接入线路，包括已经登记但暂未铺好的格子。</summary>
        public int[] Tiles;
    }

    /// <summary>铺路前的底层和可恢复的表层编号。</summary>
    internal readonly struct StreetGround
    {
        /// <summary>铺路时的底层地面。</summary>
        public readonly string Base;
        /// <summary>可恢复的原表层地皮。</summary>
        public readonly string Top;

        /// <summary>从当前地形或存档建立地表记录。</summary>
        /// <param name="base">铺路时的底层。</param>
        /// <param name="top">可以恢复的表层。</param>
        [JsonConstructor]
        public StreetGround(string @base, string top)
        {
            Base = @base;
            Top = top;
        }

        /// <summary>记录本来能恢复的地面，墙和作物的拆除不随道路回收撤回。</summary>
        /// <param name="tile">准备铺路的格子。</param>
        internal static StreetGround Capture(WorldTile tile) =>
            new(tile.main_type.id, tile.top_type?.is_biome == true ? tile.top_type.id : null);
    }

    /// <summary>道路关系与可回收的地皮来源。</summary>
    private sealed class StreetSave
    {
        /// <summary>世界中的所有建筑道路关系。</summary>
        public StreetLink[] Links;
        /// <summary>本系统铺过的地格记录。</summary>
        public Dictionary<int, StreetGround> Ground;
        /// <summary>城门道路的地格编号。</summary>
        public int[] GateRoads;
    }

    /// <summary>将新建筑的接路需求交给下一轮维护。</summary>
    /// <param name="building">新放置或原版正在检查的建筑。</param>
    /// <param name="allowPaving">本次允许为建筑修支路。</param>
    internal static void RequestStreet(Building building, bool allowPaving)
    {
        if (building?.asset?.build_road_to == true)
            Send(new Change(ChangeKind.Register, building.id, flag: allowPaving));
    }

    /// <summary>建筑拆除或地基改变时复查涉及它的路线。</summary>
    /// <param name="building">即将退出路网或改变地基的建筑。</param>
    /// <param name="removed">建筑已经失去作用。</param>
    internal static void BuildingChanged(Building building, bool removed)
    {
        if (building.asset.city_building)
            Send(new Change(removed ? ChangeKind.RemoveBuilding : ChangeKind.ReviewBuilding, building.id));
    }

    /// <summary>记录道路是否已断，以及有可能让待修路线恢复的地表变化。</summary>
    /// <param name="tile">改变的格子。</param>
    /// <param name="previous">以前存在而且能用的道路。</param>
    internal static void TerrainChanged(WorldTile tile, bool previous)
    {
        if (instance?.map == null) return;
        bool road = RoadConstruction.HasRoadBed(tile);
        if (previous != road || instance.blocked.Count != 0 || instance.buildingWork.ContainsKey(tile.tile_id))
            Send(new Change(ChangeKind.Terrain, 0, tile, previous && !road));
    }

    /// <summary>筑路工或主道加宽施工改变路面后，保留旧地表供回收。</summary>
    /// <param name="tile">已经铺好的格子。</param>
    /// <param name="oldGround">施工前的地表。</param>
    /// <param name="cityId">原版筑路工所在村庄的编号，路肩用零。</param>
    internal static void RoadPaved(WorldTile tile, StreetGround oldGround, long cityId)
        => Send(new Change(cityId == 0 ? ChangeKind.Shoulder : ChangeKind.Paved, cityId, tile, ground: oldGround));

    /// <summary>把并入城门通道的路格交给城建保留，仍可供建筑共用。</summary>
    /// <param name="tile">已经铺通的城门道路。</param>
    internal static void KeepGateRoad(WorldTile tile)
    {
        if (instance?.map != null && instance.map == World.world.map_stats)
            instance.gateRoads.Add(tile.tile_id);
        Send(new Change(ChangeKind.GateRoad, 0, tile));
    }

    /// <summary>墙门和桥头属于城防通道，普通建筑升级不得拆除。</summary>
    /// <param name="tile">可能会被扩建占用的路格。</param>
    internal static bool IsGateRoad(WorldTile tile) =>
        instance?.map != null && instance.map == World.world.map_stats && instance.gateRoads.Contains(tile.tile_id);

    /// <summary>把建筑已经占用的地格撤出施工队列，让受影响的道路重新选线。</summary>
    /// <param name="building">已落地的新建或扩建建筑。</param>
    internal static void KeepBuildingFootprint(Building building)
    {
        var city = building.city;
        foreach (var tile in building.tiles)
        {
            city?.road_tiles_to_build.Remove(tile);
            if (instance?.map == null || instance.map != World.world.map_stats ||
                !instance.buildingWork.TryGetValue(tile.tile_id, out long owner)) continue;
            instance.buildingWork.Remove(tile.tile_id);
            World.world.cities.get(owner)?.road_tiles_to_build.Remove(tile);
            if (instance.byTile.TryGetValue(tile.tile_id, out var users)) instance.reviews.UnionWith(users);
        }
    }

    /// <summary>只接受当前地图上的实际变更。</summary>
    /// <param name="change">等待处理的变更。</param>
    private static void Send(Change change)
    {
        if (instance?.map != null && instance.map == World.world?.map_stats && Config.game_loaded && !Config.worldLoading)
            instance.changes.Enqueue(change);
    }

    /// <summary>取当前格子依赖的建筑对数量。</summary>
    /// <param name="id">路格编号。</param>
    internal int UseCount(int id) => byTile.TryGetValue(id, out var users) ? users.Count : 0;

    /// <summary>地图抓取快照时保存已经确认的道路关系和实际地皮。</summary>
    internal static void Save()
    {
        if (instance?.map == null || instance.map != World.world.map_stats || !Config.game_loaded || Config.worldLoading) return;
        // 恢复尚未完成时保留原始记录，避免半成品覆盖整个道路存档。
        if (instance.restoring != null) return;
        while (instance.changes.TryDequeue(out var change)) instance.Apply(change);
        var data = new StreetSave { Links = instance.links.Values.ToArray(), Ground = instance.managedGround,
            GateRoads = instance.gateRoads.ToArray() };
        instance.map.custom_data.set(SaveKey, JsonConvert.SerializeObject(data));
    }

    /// <summary>隔离不同世界的建筑编号、路格和未完成工程。</summary>
    public void ClearWorldState()
    {
        (restoring as IDisposable)?.Dispose();
        (work as IDisposable)?.Dispose();
        restoring = work = null;
        map = null;
        lastFrame = -1;
        nextRecycle = 0;
        links.Clear();
        byBuilding.Clear();
        byTile.Clear();
        managedGround.Clear();
        gateRoads.Clear();
        buildingWork.Clear();
        requests.Clear();
        requested.Clear();
        reviews.Clear();
        blocked.Clear();
        recycling.Clear();
        recycleQueue.Clear();
        changes = new ConcurrentQueue<Change>();
    }

    /// <summary>先恢复存档，再处理变更、修复、建筑接入和空闲路面回收。</summary>
    protected override void OnUpdateGroup()
    {
        if (!Config.game_loaded || Config.worldLoading || SmoothLoader.isLoading() || lastFrame == Time.frameCount) return;
        if (map != World.world.map_stats)
        {
            ClearWorldState();
            map = World.world.map_stats;
            restoring = Restore().GetEnumerator();
        }
        lastFrame = Time.frameCount;
        if (restoring != null)
        {
            if (restoring.MoveNext()) return;
            restoring = null;
        }

        for (int i = 0; i < 96 && changes.TryDequeue(out var change); i++) Apply(change);
        if (work != null)
        {
            if (work.MoveNext()) return;
            work = null;
        }
        if (reviews.Count != 0)
        {
            var link = reviews.First();
            reviews.Remove(link);
            work = Repair(link).GetEnumerator();
        }
        else if (requested.Count != 0)
        {
            long id = requested.Dequeue();
            bool canBuild = requests[id];
            requests.Remove(id);
            work = Attach(id, canBuild).GetEnumerator();
        }
        else Recycle();
    }

    /// <summary>从存档恢复计数和有效路线，复接已登记的孤立街道。</summary>
    private IEnumerable Restore()
    {
        map.custom_data.get(SaveKey, out string json, null);
        var data = json == null ? null : JsonConvert.DeserializeObject<StreetSave>(json);
        var tiles = World.world.tiles_list;
        if (data?.GateRoads != null)
            foreach (int id in data.GateRoads)
                if ((uint)id < (uint)tiles.Length) gateRoads.Add(id);
        if (data?.Ground != null)
        {
            foreach (var pair in data.Ground)
                if ((uint)pair.Key < (uint)tiles.Length) managedGround.Add(pair.Key, pair.Value);
        }
        int scanned = 0;
        if (data?.Links != null)
        {
            foreach (var link in data.Links)
            {
                if (link?.Tiles is { Length: > 0 } && link.From != link.To &&
                    link.Tiles.All(id => (uint)id < (uint)tiles.Length) && !links.ContainsKey(Key(link)))
                {
                    Add(link);
                    if (GetEnds(link, out _, out _) == null || link.Tiles.Any(id => !CityStreetPlanner.IsPassableRoad(tiles[id])))
                        reviews.Add(link);
                }
                if (++scanned % 64 == 0) yield return null;
            }
        }
        foreach (int id in managedGround.Keys)
            if (UseCount(id) == 0) MarkRecycle(id);

        foreach (var city in World.world.cities.list.ToArray())
        {
            foreach (var b in city.buildings.ToArray())
                if (CityStreetPlanner.CanServe(b)) QueueBuilding(b.id, byBuilding.ContainsKey(b.id));
            yield return null;
        }
    }

    /// <summary>处理原版事件登记的需求，批量地形变化对同一关系只安排一次复查。</summary>
    /// <param name="change">当前世界的变更。</param>
    private void Apply(Change change)
    {
        switch (change.Kind)
        {
            case ChangeKind.Register:
                if (!byBuilding.ContainsKey(change.Id)) QueueBuilding(change.Id, change.Flag);
                break;
            case ChangeKind.ReviewBuilding:
                if (byBuilding.TryGetValue(change.Id, out var linksForBuilding)) reviews.UnionWith(linksForBuilding);
                else QueueBuilding(change.Id, true);
                break;
            case ChangeKind.RemoveBuilding:
                if (byBuilding.TryGetValue(change.Id, out var removed))
                    foreach (var link in removed.ToArray()) Remove(link, change.Id);
                break;
            case ChangeKind.Terrain:
                int tileId = change.Tile.tile_id;
                if ((change.Flag || buildingWork.ContainsKey(tileId) && !RoadConstruction.CanLay(change.Tile)) &&
                    byTile.TryGetValue(tileId, out var crossed)) reviews.UnionWith(crossed);
                if (blocked.Count != 0)
                    foreach (var link in blocked)
                        if (change.Tile.zone.city?.id == World.world.buildings.get(link.From)?.current_tile?.zone?.city?.id ||
                            byTile.TryGetValue(change.Tile.tile_id, out var hits) && hits.Contains(link))
                            reviews.Add(link);
                if (change.Flag)
                {
                    MarkRecycle(change.Tile.tile_id);
                    foreach (var neighbor in change.Tile.neighboursAll) MarkRecycle(neighbor.tile_id);
                }
                break;
            case ChangeKind.Paved:
                if (!buildingWork.TryGetValue(change.Tile.tile_id, out long city) || city != change.Id) break;
                buildingWork.Remove(change.Tile.tile_id);
                goto case ChangeKind.Shoulder;
            case ChangeKind.Shoulder:
                if (!managedGround.ContainsKey(change.Tile.tile_id)) managedGround.Add(change.Tile.tile_id, change.Ground);
                MarkRecycle(change.Tile.tile_id);
                break;
            case ChangeKind.GateRoad:
                int gateTile = change.Tile.tile_id;
                managedGround.Remove(gateTile);
                if (buildingWork.TryGetValue(gateTile, out long builderCity))
                {
                    buildingWork.Remove(gateTile);
                    World.world.cities.get(builderCity)?.road_tiles_to_build.Remove(change.Tile);
                }
                break;
        }
    }

    /// <summary>重复收到同一建筑需求时只排一次队，正常建造可以提升旧档接入请求。</summary>
    /// <param name="id">需要接入的建筑编号。</param>
    /// <param name="allowPaving">是否允许补铺支路。</param>
    private void QueueBuilding(long id, bool allowPaving)
    {
        if (!requests.TryGetValue(id, out bool previous)) requested.Enqueue(id);
        requests[id] = allowPaving || previous;
    }

    /// <summary>建筑对的唯一编号与铺路方向无关。</summary>
    /// <param name="link">要索引的建筑关系。</param>
    private static (long, long) Key(StreetLink link) =>
        link.From < link.To ? (link.From, link.To) : (link.To, link.From);

    /// <summary>添加建筑对并给每个道路格登记一次使用。</summary>
    /// <param name="link">新接入的建筑关系。</param>
    private void Add(StreetLink link)
    {
        links.Add(Key(link), link);
        Index(byBuilding, link.From, link);
        Index(byBuilding, link.To, link);
        foreach (int id in link.Tiles) Index(byTile, id, link);
    }

    /// <summary>把一条建筑道路关系登记到索引集合。</summary>
    /// <typeparam name="T">建筑或地格的编号类型。</typeparam>
    /// <param name="index">待更新的索引。</param>
    /// <param name="id">要登记的编号。</param>
    /// <param name="link">对应建筑对。</param>
    private static void Index<T>(Dictionary<T, HashSet<StreetLink>> index, T id, StreetLink link)
    {
        if (!index.TryGetValue(id, out var values)) index.Add(id, values = new HashSet<StreetLink>());
        values.Add(link);
    }

    /// <summary>删除一个道路关系，并清理只用于它的未完成工程。</summary>
    /// <param name="link">拆除或失效的建筑连接。</param>
    /// <param name="removed">明确已毁的建筑编号。</param>
    private void Remove(StreetLink link, long removed = 0)
    {
        links.Remove(Key(link));
        reviews.Remove(link);
        blocked.Remove(link);
        foreach (long end in new[] { link.From, link.To })
        {
            var neighbors = byBuilding[end];
            neighbors.Remove(link);
            if (neighbors.Count != 0) continue;
            byBuilding.Remove(end);
            if (end != removed) QueueBuilding(end, true);
        }
        foreach (int id in link.Tiles.Distinct()) Release(id, link);
    }

    /// <summary>给一格路扣掉一对建筑的使用，最后一次扣除同时取消未启动的施工。</summary>
    /// <param name="id">路格编号。</param>
    /// <param name="link">不再走过该格的建筑对。</param>
    private void Release(int id, StreetLink link)
    {
        var users = byTile[id];
        users.Remove(link);
        if (users.Count != 0) return;
        byTile.Remove(id);
        if (buildingWork.TryGetValue(id, out long cityId))
        {
            World.world.cities.get(cityId)?.road_tiles_to_build.Remove(World.world.tiles_list[id]);
            buildingWork.Remove(id);
        }
        MarkRecycle(id);
    }

    /// <summary>只排入可回收且当前没有引用的地格。</summary>
    /// <param name="id">待检查的路格编号。</param>
    private void MarkRecycle(int id)
    {
        if (managedGround.ContainsKey(id) && UseCount(id) == 0 && recycling.Add(id)) recycleQueue.Enqueue(id);
    }
}
