using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Systems.Logic;
using strings;

namespace Cultiway.Content;

/// <summary>首座大厅按原版选址失败后，允许腾退本村占用地基的建筑。</summary>
internal static class HallConstruction
{
    /// <summary>先核对造价和地基。大厅放下后由原版拆除占地建筑，再结算造价和库存。</summary>
    /// <param name="city">准备新建大厅的村庄。</param>
    /// <param name="asset">普通建造令选中的大厅。</param>
    internal static Building BuildAfterClearance(City city, BuildingAsset asset)
    {
        if (!city.hasEnoughResourcesFor(asset.cost) || city.getBuildingToBuild() != null ||
            city.countBuildingsType(S_BuildingType.type_hall, pCountOnlyFinished: false) > 0) return null;
        var site = FindSite(city, asset, out var displaced);
        if (site == null) return null;

        var stores = displaced.Where(b => b.asset.storage && b.isUsable()).Select(b => b.resources).ToArray();
        var hall = World.world.buildings.addBuilding(asset, site);
        if (hall == null) return null;

        PayAndMoveStock(city, hall, asset.cost, stores);
        hall.setUnderConstruction();
        if (hall.isUnderConstruction()) city.under_construction_building = hall;
        return hall;
    }

    /// <summary>按内城、少拆建筑、少影响居民和靠近中心的顺序选址。</summary>
    /// <param name="city">查找地基的村庄。</param>
    /// <param name="asset">目标大厅。</param>
    /// <param name="displaced">会被新地基覆盖的建筑。</param>
    internal static WorldTile FindSite(City city, BuildingAsset asset, out List<Building> displaced)
    {
        displaced = new List<Building>();
        var center = city.getTile();
        if (center == null) return null;
        var walls = Plots.UsesHallHearthPlacement(city, asset) ? Plots.GetWallPlacement(city) : null;
        var clearance = new BuildingUpgradeClearance(asset);
        var footprint = asset.fundament;
        var obstacles = new HashSet<Building>();
        var best = (area: int.MaxValue, buildings: int.MaxValue, bonfire: true, residents: int.MaxValue,
            distance: int.MaxValue, tileId: int.MaxValue);
        WorldTile selected = null;
        foreach (var zone in city.zones)
        foreach (var anchor in zone.tiles)
        {
            obstacles.Clear();
            if (!GatherObstacles(anchor)) continue;
            var rank = (area: walls?.Area(anchor, footprint) ?? 0,
                buildings: obstacles.Count(b => !BuildingUpgradeClearance.IsNatural(b.asset)),
                bonfire: obstacles.Any(b => b.asset.type == S_BuildingType.type_bonfire),
                residents: obstacles.Sum(b => b.countResidents()),
                distance: Toolbox.SquaredDistTile(center, anchor), tileId: anchor.tile_id);
            if (rank.CompareTo(best) >= 0 || !HouseSites.CanBuild(city, anchor, asset, obstacles)) continue;
            best = rank;
            selected = anchor;
            displaced.Clear();
            displaced.AddRange(obstacles);
        }
        return selected;

        // 只腾出实际地基，不扩大到周围建筑。原版还会检查地形、留距和其他选址条件。
        bool GatherObstacles(WorldTile anchor)
        {
            for (int y = anchor.y - footprint.bottom; y <= anchor.y + footprint.top; y++)
            for (int x = anchor.x - footprint.left; x <= anchor.x + footprint.right; x++)
            {
                var tile = World.world.GetTile(x, y);
                if (tile?.zone?.city != city || tile.Type.liquid || tile.top_type?.wall == true ||
                    RoadConstruction.IsRoad(tile) || CityStreetSystem.IsGateRoad(tile) || Plots.IsReservedWallTile(tile)) return false;
                var building = tile.building;
                if (building == null || building.asset.flora) continue;
                if (!clearance.CanRemove(city, building)) return false;
                obstacles.Add(building);
            }
            return true;
        }
    }

    /// <summary>先从被腾退的仓库扣造价，再用本村剩余库存补足，并把余货迁到大厅和可用仓库。</summary>
    /// <param name="city">付费并接收余货的村庄。</param>
    /// <param name="hall">实际放置的新大厅。</param>
    /// <param name="cost">本次建造的完整造价。</param>
    /// <param name="removedStores">腾退前仍能使用的库存。</param>
    private static void PayAndMoveStock(City city, Building hall, ConstructionCost cost, CityResources[] removedStores)
    {
        city.spendResourcesForBuildingAsset(new ConstructionCost(
            TakeFromRemovedStores("wood", cost.wood), TakeFromRemovedStores("stone", cost.stone),
            TakeFromRemovedStores("common_metals", cost.common_metals), TakeFromRemovedStores("gold", cost.gold)));
        if (removedStores.Length == 0) return;

        var destinations = city.storages.Where(b => b.isUsable()).Prepend(hall).Distinct().ToArray();
        foreach (var source in removedStores)
        foreach (var slot in source.getSlots())
        {
            foreach (var destination in destinations)
            {
                if (slot.amount == 0) break;
                if (!destination.asset.storage || destination.asset.storage_only_food && !slot.asset.food) continue;
                int before = destination.resources.get(slot.id);
                int moved = Math.Min(slot.amount, slot.asset.maximum - before);
                if (moved <= 0) continue;
                destination.resources.set(slot.id, before + moved);
                slot.amount -= moved;
            }
        }
        city._storage_version++;

        int TakeFromRemovedStores(string resource, int remaining)
        {
            foreach (var source in removedStores)
            {
                if (remaining == 0) break;
                int available = source.get(resource);
                int taken = Math.Min(available, remaining);
                if (taken <= 0) continue;
                source.set(resource, available - taken);
                remaining -= taken;
            }
            return remaining;
        }
    }
}
