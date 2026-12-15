using System;
using System.Linq;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.Railways;
using Cultiway.Core;

namespace Cultiway.Content.Autonomy;

/// <summary>居民沿用实际农田、矿藏和仓库。住宅扩建随房屋交付，也随房屋损毁失效。</summary>
internal static partial class PopulationRegister
{
    /// <summary>加盖住处只占已完工住宅的实际容量。毁屋后失去对应席位。</summary>
    internal static int AdditionalBeds(City city)
    {
        var book = Local(city);
        if (book.Blocks == 0) return 0;
        int homes = 0;
        foreach (var building in city.buildings)
            if (building.asset.housing_slots > 0 && building.isUsable() && !building.isUnderConstruction()) homes++;
        book.Blocks = Math.Min(book.Blocks, homes);
        return book.Blocks * 8;
    }

    /// <summary>按领地和空闲劳力取用附近未被个人认领的资源，每个矿体仅交付一次。</summary>
    private static void Produce(City city, Census book, int workers)
    {
        if (workers <= 0) return;
        if (workers >= 4 && Residents(city) + 4 >= city.status.housing_total &&
            !WorldLawLibrary.world_law_civ_limit_population_100.isEnabled() &&
            city.getResourcesAmount("wood") >= 14 && city.getResourcesAmount("stone") >= 12 &&
            book.Blocks < city.buildings.Count(b => b.asset.housing_slots > 0 && b.isUsable() && !b.isUnderConstruction()))
        {
            city.takeResource("wood", 4);
            city.takeResource("stone", 2);
            book.Blocks++;
            book.Jobs += 4;
            workers -= 4;
            city.setStatusDirty();
        }
        if (workers <= 0 || city.zones.Count == 0) return;
        int start = (int)(Math.Abs(book.Month) % city.zones.Count);
        int capacity = Math.Min(16, workers);
        for (int z = 0; z < Math.Min(8, city.zones.Count); z++)
        foreach (var tile in city.zones[(start + z) % city.zones.Count].tiles)
        {
            if (capacity == 0) return;
            if (tile?.zone?.city != city || !tile.isSameIsland(city.getTile()) || tile.isTargeted() || tile.isOnFire()) continue;
            if (tile.Type.farm_field && !tile.hasBuilding() && !FamilyFarmService.IsReserved(tile) &&
                (!KingdomPolicyService.Has(city, KingdomPolicyCard.SeasonalFarming) || FarmSeasonRules.SowingSeason(Date.getCurrentMonth()) != 0))
            {
                var wheat = World.world.buildings.addBuilding("wheat", tile);
                if (wheat == null) continue;
                FamilyCropCalendar.Register(wheat);
            }
            else
            {
                var mine = tile.building;
                if (mine?.asset.building_type != BuildingType.Building_Mineral || !mine.isUsable() ||
                    mine.current_tile != tile || mine.asset.resources_given is not { Count: 1 } yieldList) continue;
                var material = yieldList[0];
                if (!RailwayFreightService.Resources.Contains(material.id) || material.amount <= 0) continue;
                int supply = RailwayFreightService.Deposit(city, material.id, material.amount);
                if (supply == 0) continue;
                mine.extractResources(null);
                book.Goods += supply;
            }
            book.Jobs++;
            capacity--;
        }
    }
}
