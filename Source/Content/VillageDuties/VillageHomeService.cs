using System.Linq;
using Cultiway.Content.KingdomPolicies;

namespace Cultiway.Content.VillageDuties;

/// <summary>居民优先回登记住房；流浪救助只提供临时空房，不改动住房归属。</summary>
public static class VillageHomeService
{
    /// <summary>限定小范围选址，按人物错开同一块空地，保持原有同岛与空地要求。</summary>
    internal static WorldTile NearbyGround(Actor actor)
    {
        var origin = actor.current_tile;
        for (int i = 0; i < 49; i++)
        {
            int slot = (int)((actor.id + i * 17) % 49);
            var tile = World.world.GetTile(origin.x + slot % 7 - 3, origin.y + slot / 7 - 3);
            if (tile != null && tile.Type.ground && !tile.Type.damage_units && !tile.Type.block &&
                !tile.hasBuilding() && tile.isSameIsland(origin) && VillageDutyService.SafeWorkSite(actor.city, tile))
                return tile;
        }
        return null;
    }

    /// <summary>查找本人住房，或救助政策允许借宿的本城空房。</summary>
    /// <param name="actor">已经准备休息的居民。</param>
    public static Building GetSleepHome(Actor actor)
    {
        var home = actor.getHomeBuilding();
        if (home != null) return home.current_tile.isSameIsland(actor.current_tile) && !home.current_tile.isOnFire() ? home : null;
        if (!KingdomPolicyService.Has(actor.city, KingdomPolicyCard.HomelessRelief)) return null;
        if (IsEmptyShelter(actor, actor.inside_building)) return actor.inside_building;
        return actor.city.buildings.Where(b => IsEmptyShelter(actor, b))
            .OrderBy(b => Toolbox.SquaredDistTile(actor.current_tile, b.current_tile)).FirstOrDefault();
    }

    /// <summary>借宿只能使用同城同岛、完工可用且没有登记住户的安全住宅。</summary>
    /// <param name="actor">没有登记住房的居民。</param>
    /// <param name="building">准备临时过夜的房屋。</param>
    public static bool IsEmptyShelter(Actor actor, Building building) => building != null && building.city == actor.city &&
        building.asset.hasHousingSlots() && !building.hasResidents() && building.isUsable() && !building.isUnderConstruction() &&
        !building.isAbandoned() && !building.current_tile.isOnFire() && building.current_tile.isSameIsland(actor.current_tile);
}
