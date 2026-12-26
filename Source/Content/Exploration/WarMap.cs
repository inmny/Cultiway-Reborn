using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.Railways;
using Cultiway.Content.Systems.Logic;
using Cultiway.Core.Pathfinding;
using Friflo.Engine.ECS.Systems;
using Newtonsoft.Json;

namespace Cultiway.Content.Exploration;

/// <summary>每个国家只保存看过的地形、已接触的国家和玩家意向。兵力与视野随人员重算。</summary>
internal sealed class WarMap
{
    /// <summary>未探索为零，其他值为最后一次目视的地貌。</summary>
    internal enum Land : byte { Unknown, Plains, Water, Mountains, Desert, Lava, Forest }
    /// <summary>按区域编号排列，存档时由序列化库压成一段文本。</summary>
    public byte[] Terrain;
    /// <summary>已建立联系的国家编号。</summary>
    public HashSet<long> Contacts = new();
    /// <summary>本国在直接或共享视野内见过领土或人员的国家，单纯结盟和参战不计入。</summary>
    public HashSet<long> Sightings = new();
    /// <summary>玩家选中的目的区域，负数表示自动探索。</summary>
    public int Focus = -1;
    /// <summary>此轮确实看见的区域。</summary>
    internal readonly HashSet<int> Visible = new();
    /// <summary>人员、建筑和非官道路面提供周边视野，同一地点只扩展一次。</summary>
    internal readonly HashSet<TileZone> Sources = new();
    /// <summary>其他国家本轮送来的直接视野，等所有国家发送完毕后再合入。</summary>
    internal readonly HashSet<int> Shared = new();
    /// <summary>本国军人所在区域。</summary>
    internal readonly HashSet<int> Troops = new();
    /// <summary>有未探索邻居的已知区域。</summary>
    internal readonly HashSet<int> Frontier = new();
    /// <summary>当前探索任务，不保存旧世界的寻路。</summary>
    internal readonly Survey Expedition = new();
    /// <summary>已探索的区域总数。</summary>
    internal int Explored;
    /// <summary>视野刷新次数，仅供图层判断是否需要重绘。</summary>
    internal int Revision;

    /// <summary>只在实际看到地形时记录，邻居的地形仍然未知。</summary>
    /// <param name="zone">视野覆盖的区域。</param>
    internal void Observe(TileZone zone)
    {
        if (zone?.centerTile?.Type == null || !Visible.Add(zone.id)) return;
        if (Terrain[zone.id] == 0)
        {
            Explored++;
            Frontier.Add(zone.id);
        }
        var type = zone.centerTile.main_type;
        Terrain[zone.id] = (byte)(type.lava ? Land.Lava : type.ocean || type.liquid ? Land.Water :
            type.mountains || type.summit ? Land.Mountains : type.sand ? Land.Desert :
            zone.centerTile.Type.is_biome ? Land.Forest : Land.Plains);
        if (Focus == zone.id) Focus = -1;
    }

    /// <summary>载入后从地形重建探索边界，避免把旧视野当作当前视野。</summary>
    internal void Restore()
    {
        var grid = World.world.zone_calculator;
        foreach (var zone in grid.zones)
        {
            if (Terrain[zone.id] == 0) continue;
            Explored++;
            if (IsFrontier(zone.id)) Frontier.Add(zone.id);
        }
    }

    /// <summary>边界只根据已知记录判断，避免凭空知道远处城镇。</summary>
    /// <param name="id">已知区域编号。</param>
    internal bool IsFrontier(int id)
    {
        foreach (var near in World.world.zone_calculator.getZoneByID(id).neighbours)
            if (Terrain[near.id] == 0) return true;
        return false;
    }
}

/// <summary>按模拟时间采集各国视野，先计算直接视野，再共享并汇总相遇信息。</summary>
internal sealed class SightSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>随原版国家保存。</summary>
    private const string Key = "cw.kingdom.warmap";
    /// <summary>当前世界的国家地图。</summary>
    private static readonly Dictionary<long, WarMap> maps = new();
    /// <summary>当前存档，避免不同存档复用同一国家编号。</summary>
    private static MapStats world;
    /// <summary>每个区域第一支到达的队伍及其他来客。</summary>
    private static readonly Dictionary<int, List<Kingdom>> visitors = new();
    /// <summary>复用人员分布列表。</summary>
    private static readonly Stack<List<Kingdom>> pool = new();
    /// <summary>下次视野刷新时刻。</summary>
    private double next;
    /// <summary>高倍率时一帧只采一次现场，不补扫已经过去的位置。</summary>
    private int sampledFrame = -1;

    /// <summary>切换世界时移除旧视野和派遣任务。</summary>
    public void ClearWorldState()
    {
        maps.Clear(); visitors.Clear(); pool.Clear(); world = null; next = 0; sampledFrame = -1;
    }

    /// <summary>读取独立地图，首次使用时只显示本国城市所在位置。</summary>
    /// <param name="country">地图持有国。</param>
    internal static WarMap For(Kingdom country)
    {
        if (world != World.world.map_stats)
        {
            maps.Clear(); visitors.Clear(); pool.Clear(); world = World.world.map_stats;
        }
        if (maps.TryGetValue(country.id, out var map)) return map;
        country.data.get(Key, out string text, null);
        int size = World.world.zone_calculator.zones.Count;
        map = string.IsNullOrEmpty(text) ? null : JsonConvert.DeserializeObject<WarMap>(text);
        if (map?.Terrain?.Length != size || map.Contacts == null || map.Sightings == null)
            map = new WarMap { Terrain = new byte[size] };
        else
        {
            if ((uint)map.Focus >= (uint)size) map.Focus = -1;
            map.Restore();
        }
        maps[country.id] = map;
        foreach (var city in country.cities) map.Observe(city.getTile()?.zone);
        return map;
    }

    /// <summary>只保存已建立的地图，未访问的存档数据保持原状。</summary>
    /// <param name="country">正在存档的国家。</param>
    internal static void Save(Kingdom country)
    {
        if (world == World.world.map_stats && maps.TryGetValue(country.id, out var map))
            country.data.set(Key, JsonConvert.SerializeObject(map));
    }

    /// <summary>国家消亡即释放整张地图，不让旧编号留在其他国家名册中。</summary>
    internal static void Remove(long id)
    {
        maps.Remove(id);
        foreach (var map in maps.Values)
        {
            map.Contacts.Remove(id);
            map.Sightings.Remove(id);
        }
    }

    /// <summary>既有战争和盟约视为已经接触，不让旧存档丢失外交资格。</summary>
    /// <param name="a">发起国。</param>
    /// <param name="b">目标国。</param>
    internal static bool Known(Kingdom a, Kingdom b) => a == b || a != null && b != null && (For(a).Contacts.Contains(b.id) ||
        a.isInWarWith(b) || a.hasAlliance() && a.getAlliance() == b.getAlliance());

    /// <summary>国内直接通商。跨国建线只检查发起国自己的发现记录，离开视野后仍有效。</summary>
    /// <param name="from">发起贸易的国家。</param>
    /// <param name="to">目标城市或港口的当前所属国。</param>
    internal static bool CanStartTrade(Kingdom from, Kingdom to) =>
        from != null && to != null && from.isAlive() && to.isAlive() &&
        (from == to || For(from).Sightings.Contains(to.id));

    /// <summary>接触关系双向记录，只有实际观察的一方取得通商所需的发现记录。</summary>
    /// <param name="a">发起接触的国家。</param>
    /// <param name="b">对方国家。</param>
    /// <param name="witness">目视接触时传入观察国地图，外交接触时留空。</param>
    private static void Meet(Kingdom a, Kingdom b, WarMap witness = null)
    {
        if (b == null || a == b || !b.isAlive() || b.wild || !b.isCiv()) return;
        witness?.Sightings.Add(b.id);
        if ((witness ?? For(a)).Contacts.Add(b.id)) For(b).Contacts.Add(a.id);
    }

    /// <summary>收集本国已完工的建筑和领土内的路面，按区域查道路，不逐格扫描地图。</summary>
    /// <param name="country">提供视野的国家。</param>
    /// <param name="map">本国战争地图。</param>
    private static void CollectInfrastructure(Kingdom country, WarMap map)
    {
        foreach (var city in country.cities)
        {
            if (!city.isAlive() || city.kingdom != country) continue;
            map.Observe(city.getTile()?.zone);
            foreach (var building in city.buildings)
            {
                if (building?.current_tile?.zone is not { } zone || zone.city != city ||
                    !building.isUsable() || building.isAbandoned() || building.data.hasFlag("under_construction")) continue;
                map.Sources.Add(zone);
            }
            foreach (var zone in city.zones)
            {
                if (zone.city != city || map.Sources.Contains(zone)) continue;
                CollectCityRoads(map, zone);
            }
        }
    }

    /// <summary>官道只照亮经过的区块。同区块另有普通街道时，仍保留街道的周边视野。</summary>
    /// <param name="map">领土所属国家的地图。</param>
    /// <param name="zone">尚无人员或建筑提供周边视野的区块。</param>
    private static void CollectCityRoads(WarMap map, TileZone zone)
    {
        bool hasOfficialRoad = false;
        foreach (var pair in zone.getTileTypes())
        {
            if (pair.Value.Count == 0 || !RoadTravelSpeed.IsRoad(pair.Key)) continue;
            foreach (var tile in pair.Value)
            {
                if (!RoadConstruction.HasRoadBed(tile)) continue;
                if (!IsOfficialRoad(tile))
                {
                    map.Sources.Add(zone);
                    return;
                }
                hasOfficialRoad = true;
            }
        }
        if (hasOfficialRoad) map.Observe(zone);
    }

    /// <summary>官道加宽后的路肩和共用官道的商路线段都按官道计算。</summary>
    /// <param name="tile">仍可通行的路面。</param>
    private static bool IsOfficialRoad(WorldTile tile)
    {
        if (IntercityRoads.MaintainsRoad(tile)) return true;
        if (CitySurfaceSystem.IsCenter(tile)) return false;
        foreach (var next in tile.neighboursAll)
            if (CitySurfaceSystem.IsCenter(next) && IntercityRoads.MaintainsRoad(next) &&
                RoadConstruction.HasRoadBed(next)) return true;
        return false;
    }

    /// <summary>领地外有登记的官道和商道归线路发起国。进入别国领地后由当地国家掌握。</summary>
    /// <param name="routes">已通车的路线，只采用尚未损毁的路面。</param>
    private static void CollectRoutes(IEnumerable<(City from, City to, int[] tiles)> routes)
    {
        var tiles = World.world.tiles_list;
        foreach (var (from, to, path) in routes)
        {
            var owner = from.kingdom;
            if (owner == null || !owner.isAlive() || !from.isAlive() || !to.isAlive() ||
                !maps.TryGetValue(owner.id, out var map)) continue;
            foreach (int id in path)
            {
                if ((uint)id >= (uint)tiles.Length) continue;
                var tile = tiles[id];
                if (tile.zone.city != null || !RoadConstruction.HasRoadBed(tile)) continue;
                if (IsOfficialRoad(tile)) map.Observe(tile.zone);
                else map.Sources.Add(tile.zone);
            }
        }
    }

    /// <summary>只发送本国此刻看到的区域，不发送历史地形、外交名册或从第三国收到的视野。</summary>
    /// <param name="country">主动开放边境的国家。</param>
    /// <param name="map">尚未合并友国视野的本国地图。</param>
    private static void ShareSight(Kingdom country, WarMap map)
    {
        if (!KingdomPolicyService.Get(country).Has(KingdomPolicyCard.OpenBorders)) return;
        var alliance = country.getAlliance();
        foreach (long id in map.Contacts)
        {
            var friend = World.world.kingdoms.get(id);
            if (friend == null || friend == country || !friend.isAlive() || !maps.TryGetValue(id, out var target) ||
                country.isInWarWith(friend)) continue;
            if ((alliance != null && alliance == friend.getAlliance()) ||
                RailTrackRoutePlanner.HasPermission(country, friend))
                target.Shared.UnionWith(map.Visible);
        }
    }

    /// <summary>先收集视野来源，再统一发送本国视野，最后合并并更新外交与探索任务。</summary>
    protected override void OnUpdateGroup()
    {
        if (!Config.game_loaded || World.world == null || SmoothLoader.isLoading() || World.world.isPaused()) return;
        double now = Core.Performance.SimulationTime.Now;
        if (world == World.world.map_stats && (now < next || sampledFrame == UnityEngine.Time.frameCount)) return;
        sampledFrame = UnityEngine.Time.frameCount;
        Sample(now);
    }

    /// <summary>仅游戏线程读取世界，按本轮直接视野、共享、相遇的顺序发布。</summary>
    private void Sample(double now)
    {
        next = now + 1;
        foreach (var list in visitors.Values) { list.Clear(); pool.Push(list); }
        visitors.Clear();
        var countries = World.world.kingdoms;
        foreach (var country in countries)
        {
            if (!country.isAlive() || country.wild || !country.isCiv()) continue;
            var map = For(country);
            map.Visible.Clear(); map.Sources.Clear(); map.Troops.Clear(); map.Shared.Clear();
            // 先登记在场人员，避免同一地点的建筑和道路被当成来访者。
            foreach (var actor in country.units)
            {
                if (actor == null || !actor.isAlive() || actor.kingdom != country || actor.isInsideSomething() ||
                    ModClass.I.SubWorldManager?.IsAway(actor) == true || actor.asset == Actors.Wagon || actor.asset == Actors.Train ||
                    actor.current_tile?.zone is not { } zone) continue;
                if (actor.isWarrior()) map.Troops.Add(zone.id);
                if (!map.Sources.Add(zone)) continue;
                if (!visitors.TryGetValue(zone.id, out var list))
                    visitors[zone.id] = list = pool.Count > 0 ? pool.Pop() : new List<Kingdom>();
                list.Add(country);
            }
            CollectInfrastructure(country, map);
        }
        CollectRoutes(IntercityRoads.OfficialRoutes());
        CollectRoutes(WagonTransportSystem.TradeRoutes());
        foreach (var country in countries)
        {
            if (!country.isAlive() || country.wild || !country.isCiv() || !maps.TryGetValue(country.id, out var map)) continue;
            foreach (var zone in map.Sources)
            {
                map.Observe(zone);
                foreach (var near in zone.neighbours_all) map.Observe(near);
            }
            // 老存档中的战争与盟约也是接触记录，即使停战或退盟也保留。
            if (country.hasAlliance())
                foreach (var ally in country.getAlliance().kingdoms_hashset) Meet(country, ally);
            if (country.hasEnemies())
            {
                foreach (var war in country.getWars())
                    if (war.getOppositeSideKingdom(country) is { } foes)
                        foreach (var foe in foes) Meet(country, foe);
            }
            ShareSight(country, map);
        }
        // 收到的视野也形成地形记忆。下一轮失去共享时只留下灰云。
        foreach (var country in countries)
        {
            if (!country.isAlive() || country.wild || !country.isCiv() || !maps.TryGetValue(country.id, out var map)) continue;
            foreach (int id in map.Shared)
                if (!map.Visible.Contains(id)) map.Observe(World.world.zone_calculator.getZoneByID(id));
            foreach (int id in map.Visible)
            {
                Meet(country, World.world.zone_calculator.getZoneByID(id).city?.kingdom, map);
                if (visitors.TryGetValue(id, out var list))
                    foreach (var other in list) Meet(country, other, map);
            }
            map.Expedition.Update(country, map, now);
            map.Revision++;
        }
    }
}
