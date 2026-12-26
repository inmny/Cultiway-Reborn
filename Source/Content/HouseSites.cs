using System;
using System.Collections.Generic;
using ai.behaviours;
using Cultiway.Content.Systems.Logic;
using strings;

namespace Cultiway.Content;

/// <summary>同一轮建房、重建和迁建共用的住宅选址。</summary>
internal sealed class HouseSites
{
    /// <summary>无墙村庄把中心周围两块村庄地段的距离作为核心区。</summary>
    private const int CoreRadius = 2 * Config.CITY_ZONE_SIZE;
    /// <summary>本轮要建房的村庄。</summary>
    private readonly City city;
    /// <summary>优先围绕已完工大厅，没有大厅时用篝火。</summary>
    private readonly WorldTile center;
    /// <summary>村镇使用自己的聚落中心，县城才按城墙内外排序。</summary>
    private readonly bool useWallArea, localPlan;
    /// <summary>本轮共用的城墙范围。</summary>
    private readonly Plots.WallPlacement walls;
    /// <summary>本轮共用的主街和专用道路检查。</summary>
    private readonly BuildingUpgradeRoads access;
    /// <summary>当前候选地基中可以腾让的支路。</summary>
    private readonly List<(WorldTile tile, TopTileType surface)> branches = new();

    /// <summary>当前候选地基里允许腾退的低级民房。</summary>
    private readonly HashSet<Building> obstacles = new();

    /// <summary>已经通过完整检查的地基。</summary>
    /// <param name="tile">新房的中心格。</param>
    /// <param name="roads">开工前需要腾让的普通支路。</param>
    /// <param name="removed">开工时需要腾退的其他民房。</param>
    internal sealed class Site(WorldTile tile, List<(WorldTile tile, TopTileType surface)> roads, List<Building> removed)
    {
        /// <summary>新房的中心格。</summary>
        internal readonly WorldTile Tile = tile;
        /// <summary>开工前需要腾让的普通支路。</summary>
        internal readonly List<(WorldTile tile, TopTileType surface)> Roads = roads;
        /// <summary>开工时需要腾退的其他民房。</summary>
        internal readonly List<Building> Removed = removed;
    }

    /// <summary>为本轮工作读取一次大厅、城墙和道路。</summary>
    /// <param name="city">正在安排建设的村庄。</param>
    /// <param name="localCenter">本次安排新住宅的村中心。</param>
    /// <param name="useWallArea">是否优先安排在城墙内。</param>
    internal HouseSites(City city, WorldTile localCenter = null, bool useWallArea = true)
    {
        this.city = city;
        this.useWallArea = useWallArea;
        localPlan = localCenter != null && city.hasCulture() && !Plots.HasHallHearth(city);
        center = localCenter ?? city.getBuildingOfType(S_BuildingType.type_hall)?.current_tile ??
                 city.getBuildingOfType(S_BuildingType.type_bonfire)?.current_tile ?? city.getTile();
        walls = Plots.GetWallPlacement(city);
        access = new BuildingUpgradeRoads(city);
    }

    /// <summary>区域编号越小越靠内，有墙看城墙，无墙看整块地基是否处于中心区。</summary>
    /// <param name="tile">候选住宅的中心格。</param>
    /// <param name="footprint">住宅的全部占地。</param>
    internal int Area(WorldTile tile, BuildingFundament footprint)
    {
        if (useWallArea && walls != null) return walls.Area(tile, footprint);
        if (center == null) return 0;
        int dx = Math.Max(Math.Abs(tile.x - footprint.left - center.x), Math.Abs(tile.x + footprint.right - center.x));
        int dy = Math.Max(Math.Abs(tile.y - footprint.bottom - center.y), Math.Abs(tile.y + footprint.top - center.y));
        return dx * dx + dy * dy <= CoreRadius * CoreRadius ? 0 : 1;
    }

    /// <summary>优先在城内建房，同区先原址，再按腾退户数和考虑道路后的中心距离比较。</summary>
    /// <param name="asset">准备建造的房型。</param>
    /// <param name="zones">本轮可以选址的村庄地段。</param>
    /// <param name="origin">升级时优先尝试的旧址。</param>
    /// <param name="retiring">找到地基后才会拆除的原住宅。</param>
    /// <param name="isUpgrade">升级或兑现名额时，可以腾退低级民房和具备绕行路线的普通支路。</param>
    /// <param name="maximumArea">允许选到的最外区域，同级迁建只找中心。</param>
    internal Site Find(BuildingAsset asset, IEnumerable<TileZone> zones, WorldTile origin = null,
        Building retiring = null, bool isUpgrade = false, int maximumArea = 2)
    {
        var farmland = !isUpgrade && origin == null && Administration.DistrictGrowth.Active(city) != null &&
            FamilyFarming.FamilyFarmService.IsPrivate(city) ? FamilyFarming.FamilyFarmService.State(city).Land : null;
        var bestRank = (farm: true, area: maximumArea + 1, moved: true, removed: int.MaxValue,
            distance: double.MaxValue, id: int.MaxValue);
        WorldTile bestTile = null;
        var bestRoads = new List<(WorldTile tile, TopTileType surface)>();
        var bestRemovals = new List<Building>();
        var clearance = isUpgrade ? new BuildingUpgradeClearance(asset) : null;
        var home = origin == null ? null : Administration.DistrictConstruction.Active(city)?.Districts.At(origin.zone.id);
        if (origin != null) Consider(origin);
        if (!bestRank.moved && (localPlan || bestRank.area == 0)) return new Site(bestTile, bestRoads, bestRemovals);
        // 复用原版文化的区块图案、格内位置和分散特性。厅火之邑仍按本地中心密集填充。
        bool patterned = localPlan && city.hasSpecialTownPlans();
        bool spread = localPlan && city.culture.hasTrait("buildings_spread");
        var placement = localPlan ? city.getTilePlacementFromZone() : CityLayoutTilePlacement.Random;
        foreach (var zone in spread ? zones.LoopRandom() : zones)
        {
            if (home != null && !home.Parts.Contains(zone.id)) continue;
            if (patterned && !city.planAllowsToPlaceBuildingInZone(zone, center.zone)) continue;
            if (localPlan)
            {
                var candidate = CityBehBuild.getTileBasedOnLayout(placement, zone, asset, city);
                if (candidate != null && candidate != origin) Consider(candidate);
                if (spread && bestTile != null && !bestRank.farm) break;
                continue;
            }
            foreach (var tile in zone.tiles)
                if (tile != origin) Consider(tile);
        }
        return bestTile == null ? null : new Site(bestTile, bestRoads, bestRemovals);

        void Consider(WorldTile tile)
        {
            if (tile.zone.city != city || !MayOccupy(tile.building, retiring, clearance)) return;
            int area = Area(tile, asset.fundament);
            bool moved = tile != origin;
            if (area > maximumArea || !bestRank.farm && (area > bestRank.area ||
                area == bestRank.area && !bestRank.moved && moved))
                return;
            // 先按最有利的临街情况筛掉过远地块，再检查周围道路和整块地基。
            double distance = center == null ? 0 : Math.Sqrt(Toolbox.SquaredDistTile(center, tile));
            var rank = (farm: false, area, moved, removed: 0, distance: distance - CityStreetPlanner.LocalStreetBonus, id: tile.tile_id);
            if (rank.CompareTo(bestRank) >= 0) return;
            rank.distance = distance + CityStreetPlanner.HouseRoadAdjustment(tile, asset.fundament, city);
            if (rank.CompareTo(bestRank) >= 0 || !Fits(tile, asset, retiring, clearance)) return;
            // 新建住宅先用不占田的位置。没有其他合法地基时保留原有收割、迁田流程。
            if (farmland?.Count > 0)
            {
                var f = asset.fundament;
                for (int y = tile.y - f.bottom; y <= tile.y + f.top && !rank.farm; y++)
                for (int x = tile.x - f.left; x <= tile.x + f.right; x++)
                    if (farmland.ContainsKey(y * MapBox.width + x)) { rank.farm = true; break; }
            }
            rank.removed = obstacles.Count;
            if (rank.CompareTo(bestRank) >= 0) return;
            bestRank = rank;
            bestTile = tile;
            bestRoads.Clear();
            bestRoads.AddRange(branches);
            bestRemovals.Clear();
            bestRemovals.AddRange(obstacles);
        }
    }

    /// <summary>住宅可使用原住宅或自然植被的占地，只有升级可以腾退其他低级民房。</summary>
    /// <param name="occupant">在候选地基上的建筑。</param>
    /// <param name="retiring">主动升级的原住宅。</param>
    /// <param name="clearance">升级的腾退规则，普通建房为空。</param>
    private bool MayOccupy(Building occupant, Building retiring, BuildingUpgradeClearance clearance) =>
        occupant == null || occupant == retiring || occupant.asset.flora ||
        occupant.asset.type == S_BuildingType.type_house && clearance?.CanRemove(city, occupant) == true;

    /// <summary>核对整块地基、腾退建筑和路网，再交给原版检查地形与间距。</summary>
    /// <param name="anchor">正在检查的住宅中心格。</param>
    /// <param name="asset">准备建造的房型。</param>
    /// <param name="retiring">这次重建会拆除的原住宅。</param>
    /// <param name="clearance">升级的腾退规则，普通建房为空。</param>
    private bool Fits(WorldTile anchor, BuildingAsset asset, Building retiring, BuildingUpgradeClearance clearance)
    {
        branches.Clear();
        obstacles.Clear();
        var world = World.world;
        var f = asset.fundament;
        for (int y = anchor.y - f.bottom; y <= anchor.y + f.top; y++)
        for (int x = anchor.x - f.left; x <= anchor.x + f.right; x++)
        {
            var tile = world.GetTile(x, y);
            if (tile?.zone?.city != city || tile.top_type?.wall == true || CityStreetSystem.IsGateRoad(tile) ||
                walls != null && Plots.IsReservedWallTile(tile) || !MayOccupy(tile.building, retiring, clearance))
                return false;
            if (tile.building is { } occupant && occupant != retiring && !occupant.asset.flora)
                obstacles.Add(occupant);
            if (!RoadConstruction.IsRoad(tile)) continue;
            if (clearance == null || tile.Type != tile.top_type || !access.CanClear(tile)) return false;
            branches.Add((tile, tile.top_type));
        }

        return (branches.Count == 0 || CityStreetSystem.CanReplaceBranches(city, anchor, f, branches,
            retiring?.id ?? -1L, obstacles)) && CanBuild(city, anchor, asset, obstacles, branches, retiring);
    }

    /// <summary>在一次同步检查中预览腾退后的空地，检查结束立即恢复，建筑留到真正落地时才拆。</summary>
    /// <param name="city">安排建房的村庄。</param>
    /// <param name="anchor">正在检查的住宅中心格。</param>
    /// <param name="asset">准备建造的房型。</param>
    /// <param name="removed">计划腾退的其他民房。</param>
    /// <param name="roads">预览时需要临时隐去的支路。</param>
    /// <param name="retiring">主动升级的原住宅。</param>
    internal static bool CanBuild(City city, WorldTile anchor, BuildingAsset asset, IEnumerable<Building> removed,
        List<(WorldTile tile, TopTileType surface)> roads = null, Building retiring = null)
    {
        List<(WorldTile tile, Building owner)> occupied = null;
        try
        {
            if (retiring != null) Hide(retiring);
            foreach (var building in removed) Hide(building);
            if (roads != null)
                foreach (var (tile, _) in roads)
                {
                    tile.top_type = null;
                    tile.cur_tile_type = tile.main_type;
                }
            return CityBehBuild.isGoodTileForBuilding(anchor, asset, city);
        }
        finally
        {
            if (occupied != null)
                foreach (var (tile, owner) in occupied) tile.building = owner;
            if (roads != null)
                foreach (var (tile, surface) in roads)
                {
                    tile.top_type = surface;
                    tile.cur_tile_type = surface;
                }
        }

        void Hide(Building building)
        {
            foreach (var tile in building.tiles)
            {
                if (tile.building != building) continue;
                occupied ??= new List<(WorldTile, Building)>();
                occupied.Add((tile, building));
                tile.building = null;
            }
        }
    }
}
