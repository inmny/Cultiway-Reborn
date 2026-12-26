using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.Railways;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Content.Systems.Logic;

/// <summary>按完工大厅升级道路，并给符合等级的建筑铺水泥地基。</summary>
internal sealed partial class CitySurfaceSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>三级大厅解锁砖石主路。</summary>
    private const int BrickHallLevel = 3;
    /// <summary>四级大厅解锁柏油主路与砖石支路。</summary>
    internal const int AsphaltHallLevel = 4;
    /// <summary>每个画面帧最多铺设的路段数。</summary>
    private const int TilesPerFrame = 24;
    /// <summary>本轮正在检查和施工的路线。</summary>
    private IEnumerator work;
    /// <summary>一轮结束后再次检查新路和新完工大厅的时间。</summary>
    private float nextSweep;
    /// <summary>避免高倍速下同一画面帧重复施工。</summary>
    private int lastFrame = -1;
    /// <summary>本轮选中的主车道和已铺的石板路肩，供建筑选址及道路回收检查。</summary>
    private static HashSet<WorldTile> mainRoads = new();
    /// <summary>主车道列表所属世界。</summary>
    private static MapStats roadsMap;

    /// <summary>每帧只推进一批路段，读档和新建街道使用同一流程。</summary>
    protected override void OnUpdateGroup()
    {
        if (!Config.game_loaded || SmoothLoader.isLoading() || lastFrame == Time.frameCount ||
            Time.realtimeSinceStartup < nextSweep) return;
        lastFrame = Time.frameCount;
        work ??= MaintainSurfaces().GetEnumerator();
        if (work.MoveNext()) return;
        work = null;
        nextSweep = Time.realtimeSinceStartup + 2f;
    }

    /// <summary>换世界后，从新世界的第一座村庄开始。</summary>
    public void ClearWorldState()
    {
        (work as IDisposable)?.Dispose();
        work = null;
        nextSweep = 0f;
        lastFrame = -1;
        roadsMap = null;
        mainRoads.Clear();
    }

    /// <summary>该格仍属于被选中的主车道或它的石板路肩。</summary>
    /// <param name="tile">准备回收的路格。</param>
    internal static bool MaintainsRoad(WorldTile tile) =>
        roadsMap == World.world.map_stats && mainRoads.Contains(tile);

    /// <summary>返回村庄最高的完工大厅等级，一级从一开始。</summary>
    /// <param name="city">需要铺路的村庄。</param>
    internal static int CompletedHallLevel(City city) => HallLevel(FindCompletedHall(city));

    /// <summary>城内按本城道路等级建桥，城际路线沿用两端较高的道路等级。</summary>
    /// <param name="city">修路城市。</param>
    /// <param name="other">城际路线另一端。</param>
    internal static BridgeGrade BridgeFor(City city, City other = null)
    {
        int level = Math.Max(CompletedHallLevel(city), CompletedHallLevel(other));
        return level >= AsphaltHallLevel ? BridgeGrade.Steel :
            level >= BrickHallLevel ? BridgeGrade.Stone : BridgeGrade.Wood;
    }

    /// <summary>在城市的大厅中找到已经完工且等级最高的一座。</summary>
    /// <param name="city">需要铺路的村庄。</param>
    private static Building FindCompletedHall(City city)
    {
        if (city?.isAlive() != true) return null;
        var halls = city.getBuildingListOfType("type_hall");
        if (halls == null) return null;
        Building best = null;
        foreach (var hall in halls)
            if (IsCompletedHallInCity(hall, city) && HallLevel(hall) > HallLevel(best)) best = hall;
        return best;
    }

    /// <summary>大厅还在本村地块上，并且已经完工。</summary>
    /// <param name="hall">需要核对的大厅。</param>
    /// <param name="city">准备铺路的村庄。</param>
    private static bool IsCompletedHallInCity(Building hall, City city) =>
        hall?.asset?.type == "type_hall" && hall.current_tile?.zone?.city == city && Finished(hall);

    /// <summary>将大厅的内部序号换成玩家看到的等级。</summary>
    /// <param name="hall">大厅建筑。</param>
    private static int HallLevel(Building hall) => hall?.asset.upgrade_level + 1 ?? 0;

    /// <summary>建筑必须能使用且已经撤销施工标记。</summary>
    /// <param name="building">用于解锁路面或铺设地基的建筑。</param>
    private static bool Finished(Building building) => building.isUsable() && !building.data.hasFlag("under_construction");

    /// <summary>道路和地基使用同一轮分批施工。</summary>
    private static IEnumerable MaintainSurfaces()
    {
        foreach (var step in MaintainRoads()) yield return step;
        foreach (var step in PaveFoundations()) yield return step;
    }

    /// <summary>先选主路，再铺三格宽柏油路和两格宽石板路，最后升级四级城市的已有支路。</summary>
    private static IEnumerable MaintainRoads()
    {
        var halls = new Dictionary<City, long>();
        var brick = new HashSet<WorldTile>();
        var asphalt = new HashSet<WorldTile>();
        foreach (var city in World.world.cities.list.ToArray())
        {
            var hall = FindCompletedHall(city);
            int level = HallLevel(hall);
            if (level < BrickHallLevel) continue;
            // 施工跨越多个画面帧，原大厅可能在其间被拆除。
            halls.Add(city, hall.id);
            foreach (var step in SelectMainStreets(city, hall, level >= AsphaltHallLevel ? asphalt : brick))
                yield return step;
            yield return null;
        }
        if (halls.Count > 0)
        {
            foreach (var step in SelectRoutes(IntercityRoads.OfficialRoutes(), true)) yield return step;
            foreach (var step in SelectRoutes(WagonTransportSystem.TradeRoutes(), false)) yield return step;
        }
        brick.ExceptWith(asphalt);
        var centers = new HashSet<WorldTile>(brick);
        centers.UnionWith(asphalt);
        mainRoads = new HashSet<WorldTile>(centers);
        roadsMap = World.world.map_stats;
        Func<City, bool> canLayAsphalt = city => LevelInCity(city) >= AsphaltHallLevel;
        int count = 0;
        foreach (var tile in asphalt)
        {
            if (tile.zone.city == null || canLayAsphalt(tile.zone.city))
                PaveSection(tile, asphalt, canLayAsphalt);
            if (++count % TilesPerFrame == 0) yield return null;
        }
        foreach (var tile in brick)
        {
            if (tile.zone.city == null || LevelInCity(tile.zone.city) >= BrickHallLevel)
                PaveBrickSection(tile, centers);
            if (++count % TilesPerFrame == 0) yield return null;
        }

        if (halls.Keys.Any(canLayAsphalt))
        {
            int scanned = 0, laid = 0;
            // 路面一改，原版土路列表也会跟着变。先取一份列表，分批处理。
            foreach (var tile in TopTileLibrary.road.hashset.ToArray())
            {
                if (tile.top_type == TopTileLibrary.road && canLayAsphalt(tile.zone.city) && PaveBrick(tile)) laid++;
                if (++scanned < 256 && laid < TilesPerFrame) continue;
                scanned = laid = 0;
                yield return null;
            }
        }

        // 主路选线只会覆盖大厅能够连到的桥。城市等级提升后，旧支路上的桥也要同步换材，
        // 否则陆路已经变成石路或柏油路，跨河段仍会留下木桥。
        int bridgeScanned = 0;
        foreach (var bridge in World.world.tiles_list.Where(tile => RoadBridge.IsDeck(tile)).ToArray())
        {
            int level = LevelInCity(bridge.zone?.city);
            if (level < BrickHallLevel) continue;
            var grade = level >= AsphaltHallLevel ? BridgeGrade.Steel : BridgeGrade.Stone;
            RoadBridge.Upgrade(bridge, grade);
            if (++bridgeScanned % TilesPerFrame == 0) yield return null;
        }

        int LevelInCity(City city)
        {
            if (city?.isAlive() != true || !halls.TryGetValue(city, out long hallId)) return 0;
            var hall = World.world.buildings.get(hallId);
            return IsCompletedHallInCity(hall, city) ? HallLevel(hall) : 0;
        }

        IEnumerable SelectRoutes(IEnumerable<(City from, City to, int[] tiles)> routes, bool repair)
        {
            int scanned = 0;
            foreach (var route in routes)
            {
                int outsideLevel = Math.Max(LevelInCity(route.from), LevelInCity(route.to));
                var tiles = World.world.tiles_list;
                for (int i = 0; i < route.tiles.Length; i++)
                {
                    var tile = tiles[route.tiles[i]];
                    int level = tile.zone.city == null ? outsideLevel : LevelInCity(tile.zone.city);
                    bool existing = repair ? RoadConstruction.IsRoad(tile) : IsCenter(tile);
                    if (level >= BrickHallLevel &&
                        (existing || repair && i > 0 && i + 1 < route.tiles.Length &&
                         RoadConstruction.IsRoad(tiles[route.tiles[i - 1]]) && RoadConstruction.IsRoad(tiles[route.tiles[i + 1]])) &&
                        (RoadBridge.IsDeck(tile) || RoadConstruction.CanLay(tile)))
                        (level >= AsphaltHallLevel ? asphalt : brick).Add(tile);
                    if (++scanned % 256 == 0) yield return null;
                }
            }
        }
    }

    /// <summary>把已具备施工条件的支路格换成石板路。</summary>
    /// <param name="tile">准备升级的支路格。</param>
    private static bool PaveBrick(WorldTile tile)
    {
        if (IsBrick(tile.top_type) || IsAsphalt(tile.top_type) || !RoadConstruction.CanLay(tile)) return false;
        RoadConstruction.Pave(tile, TopTileTypes.BrickRoad);
        RoadBridge.UpgradeFromBank(tile, BridgeGrade.Stone);
        return true;
    }

    /// <summary>沿石板主路加铺一侧，横纵相接时铺齐转角或路口。</summary>
    /// <param name="center">官道、商路或城内主路的中心格。</param>
    /// <param name="centers">本轮选中的石板和柏油中心格。</param>
    private static void PaveBrickSection(WorldTile center, HashSet<WorldTile> centers)
    {
        if (RoadBridge.IsDeck(center)) { RoadBridge.Upgrade(center, BridgeGrade.Stone); return; }
        if (IsAsphalt(center.top_type) || !RoadConstruction.CanLay(center)) return;
        if (center.top_type != TopTileTypes.BrickRoad)
        {
            RoadConstruction.Pave(center, TopTileTypes.BrickRoad);
            RoadBridge.UpgradeFromBank(center, BridgeGrade.Stone);
        }

        var city = center.zone.city;
        var horizontalSide = centers.Contains(center.tile_left) || centers.Contains(center.tile_right)
            ? ChooseSide(center.tile_up, center.tile_down, horizontal: true) : null;
        var verticalSide = centers.Contains(center.tile_up) || centers.Contains(center.tile_down)
            ? ChooseSide(center.tile_right, center.tile_left, horizontal: false) : null;
        if (horizontalSide != null && verticalSide != null)
        {
            var corner = World.world.GetTile(verticalSide.x, horizontalSide.y);
            if (CanPaveSide(corner)) PaveSide(corner);
        }

        // 已经并排的车道直接接入，单侧岔路仍按主路原来的方向拓宽。
        WorldTile ChooseSide(WorldTile preferred, WorldTile opposite, bool horizontal)
        {
            if (centers.Contains(preferred) && CanPaveSide(preferred)) return preferred;
            if (centers.Contains(opposite) && CanPaveSide(opposite) && (horizontal
                ? centers.Contains(opposite.tile_left) || centers.Contains(opposite.tile_right)
                : centers.Contains(opposite.tile_up) || centers.Contains(opposite.tile_down))) return opposite;
            if (opposite?.top_type == TopTileTypes.BrickRoadShoulder && preferred?.top_type != TopTileTypes.BrickRoadShoulder)
                (preferred, opposite) = (opposite, preferred);
            var side = CanPaveSide(preferred) ? preferred : CanPaveSide(opposite) ? opposite : null;
            if (side != null) PaveSide(side);
            return side;
        }

        bool CanPaveSide(WorldTile tile)
        {
            if (tile == null || tile.zone.city != city || !RoadConstruction.CanLay(tile) ||
                city?.road_tiles_to_build.Contains(tile) == true) return false;
            var asset = tile.building?.asset;
            return asset == null || !asset.docks && asset != Buildings.TrainStation &&
                asset.type is not ("type_market" or "type_barracks");
        }

        void PaveSide(WorldTile tile)
        {
            mainRoads.Add(tile);
            if (centers.Contains(tile) || IsBrick(tile.top_type) || IsAsphalt(tile.top_type)) return;
            bool newShoulder = !RoadConstruction.IsRoad(tile);
            var previous = newShoulder ? CityStreetSystem.StreetGround.Capture(tile) : default;
            RoadConstruction.Pave(tile, IsCenter(tile) ? TopTileTypes.BrickRoad : TopTileTypes.BrickRoadShoulder);
            if (newShoulder) CityStreetSystem.RoadPaved(tile, previous, 0);
        }
    }

    /// <summary>给四级大厅和六、七级住宅铺设水泥，地基四周各加一格。</summary>
    private static IEnumerable PaveFoundations()
    {
        int checkedTiles = 0, laid = 0;
        foreach (var asset in AssetManager.buildings.list)
        {
            bool needsConcrete = asset.type switch
            {
                "type_hall" => asset.upgrade_level == AsphaltHallLevel - 1,
                "type_house" => asset.upgrade_level is 6 or 7,
                _ => false
            };
            if (!needsConcrete) continue;
            foreach (var building in asset.buildings.ToArray())
            {
                if (building.asset != asset || !Finished(building) || World.world.buildings.get(building.id) != building ||
                    building.current_tile is not { } anchor) continue;
                var footprint = asset.fundament;
                var city = anchor.zone?.city;
                int left = anchor.x - footprint.left, right = anchor.x + footprint.right;
                int bottom = anchor.y - footprint.bottom, top = anchor.y + footprint.top;
                for (int y = bottom - 1; y <= top + 1; y++)
                for (int x = left - 1; x <= right + 1; x++)
                {
                    checkedTiles++;
                    var tile = World.world.GetTile(x, y);
                    if (tile == null || tile.top_type == TopTileTypes.ConcreteGround ||
                        tile.top_type == TopTileTypes.TrainTrack || RoadConstruction.IsRoad(tile) ||
                        !RailTrackRoutePlanner.IsSafeGround(tile)) continue;
                    bool onFootprint = x >= left && x <= right && y >= bottom && y <= top;
                    if (onFootprint)
                    {
                        if (tile.building != building) continue;
                    }
                    else if (tile.building != null || tile.Type.farm_field || tile.Type.wall ||
                             tile.top_type != null && !tile.top_type.is_biome ||
                             tile.zone?.city is { } owner && owner != city) continue;
                    tile.setTopTileType(TopTileTypes.ConcreteGround);
                    laid++;
                }
                if (checkedTiles < 256 && laid < TilesPerFrame) continue;
                checkedTiles = laid = 0;
                yield return null;
            }
        }
    }

    /// <summary>土路、石板中心格和柏油中心格用来决定道路走向。</summary>
    /// <param name="tile">相邻的道路格。</param>
    internal static bool IsCenter(WorldTile tile) => tile?.top_type != null &&
        (RoadBridge.IsDeck(tile) || tile.top_type == TopTileLibrary.road || tile.top_type == TopTileTypes.BrickRoad ||
         tile.top_type == TopTileTypes.AsphaltRoadHorizontal ||
         tile.top_type == TopTileTypes.AsphaltRoadVertical || tile.top_type == TopTileTypes.AsphaltRoadJunction);

    /// <summary>石板路的中心格和路肩使用同一级路面。</summary>
    /// <param name="surface">当前地表。</param>
    internal static bool IsBrick(TopTileType surface) => surface != null &&
        (surface == TopTileTypes.BrickRoad || surface == TopTileTypes.BrickRoadShoulder);

    /// <summary>已铺好的柏油地表，普通筑路工再次路过时保留。</summary>
    /// <param name="surface">当前地表。</param>
    internal static bool IsAsphalt(TopTileType surface) => surface != null &&
        (surface == TopTileTypes.AsphaltRoad || surface == TopTileTypes.AsphaltRoadHorizontal ||
         surface == TopTileTypes.AsphaltRoadVertical || surface == TopTileTypes.AsphaltRoadJunction);

    /// <summary>横纵路线相接，拐角、丁字和十字路口都需要完整的无标线路面。</summary>
    /// <param name="tile">可能的路线交点。</param>
    private static bool IsJunction(WorldTile tile, HashSet<WorldTile> roads) => roads.Contains(tile) &&
        (roads.Contains(tile.tile_left) || roads.Contains(tile.tile_right)) &&
        (roads.Contains(tile.tile_down) || roads.Contains(tile.tile_up));

    /// <summary>直路画方向标线，孤立路格和路口三乘三范围内的中心格留白。</summary>
    /// <param name="tile">本段中心格。</param>
    /// <param name="horizontal">路线有左右连接。</param>
    /// <param name="vertical">路线有上下连接。</param>
    private static TopTileType CenterSurface(WorldTile tile, bool horizontal, bool vertical, HashSet<WorldTile> roads)
    {
        if (horizontal == vertical) return TopTileTypes.AsphaltRoadJunction;
        foreach (var neighbor in tile.neighboursAll)
            if (IsJunction(neighbor, roads)) return TopTileTypes.AsphaltRoadJunction;
        return horizontal ? TopTileTypes.AsphaltRoadHorizontal : TopTileTypes.AsphaltRoadVertical;
    }

    /// <summary>柏油车道、路口和路肩避开大厅与篝火，可铺设的地格才清除占道物。</summary>
    /// <param name="center">正在检查的道路格。</param>
    /// <param name="roads">实际被选为主干的路心。</param>
    /// <param name="canLayAsphalt">判断地块所属村庄是否具备四级大厅。</param>
    private static void PaveSection(WorldTile center, HashSet<WorldTile> roads, Func<City, bool> canLayAsphalt)
    {
        if (RoadBridge.IsDeck(center)) { RoadBridge.Upgrade(center, BridgeGrade.Steel); return; }
        bool horizontal = roads.Contains(center.tile_left) || roads.Contains(center.tile_right);
        bool vertical = roads.Contains(center.tile_up) || roads.Contains(center.tile_down);

        if (!RoadConstruction.CanLay(center)) return;
        bool upgrading = !IsAsphalt(center.top_type);
        RoadConstruction.Pave(center, CenterSurface(center, horizontal, vertical, roads));
        if (upgrading) RoadBridge.UpgradeFromBank(center, BridgeGrade.Steel);
        if (!horizontal && !vertical) return;

        // 横路拓上下，竖路拓左右，交会处检查周围八格。已排队修支路的格子留给筑路工。
        foreach (var tile in center.neighboursAll)
        {
            if ((!horizontal && tile.y != center.y) || (!vertical && tile.x != center.x)) continue;
            if (tile.zone.city != null && !canLayAsphalt(tile.zone.city) || roads.Contains(tile)) continue;
            if (tile.top_type == TopTileTypes.AsphaltRoad && tile.building == null) continue;
            if (RoadConstruction.CanLay(tile) && tile.zone.city?.road_tiles_to_build.Contains(tile) != true)
            {
                bool newShoulder = !RoadConstruction.IsRoad(tile);
                var previous = newShoulder ? CityStreetSystem.StreetGround.Capture(tile) : default;
                RoadConstruction.Pave(tile, IsCenter(tile) ? TopTileTypes.AsphaltRoadJunction : TopTileTypes.AsphaltRoad);
                if (newShoulder) CityStreetSystem.RoadPaved(tile, previous, 0);
            }
        }
    }
}
