using Cultiway.Abstract;

namespace Cultiway.Content;

public class TerrainTraversalRules : ICanInit
{
    private const int MountainDamage = 1;
    private const int SummitDamage = 2;

    public void Init()
    {
        ConfigurePassableMountain(TileLibrary.mountains, 0.45f, MountainDamage);
        ConfigurePassableMountain(TileLibrary.summit, 0.35f, SummitDamage);
        ConfigurePassableMountain(TopTileLibrary.snow_block, 0.5f, MountainDamage);
        ConfigurePassableMountain(TopTileLibrary.snow_summit, 0.4f, SummitDamage);
    }

    /// <summary>从区块记录的现有地皮类型判断能否在这里建立村庄。</summary>
    /// <param name="zone">村庄的起始区块。</param>
    internal static bool CanFoundVillage(TileZone zone)
    {
        foreach (var terrain in zone._tile_types)
            if (terrain.Value.Count > 0 && IsMountainTerrain(terrain.Key)) return false;
        return true;
    }

    /// <summary>篝火地基要同时检查基础地皮和覆盖层。</summary>
    /// <param name="tile">篝火占地内的一格。</param>
    internal static bool CanPlaceBonfireOn(WorldTile tile)
        => !IsMountainTerrain(tile.main_type) && !IsMountainTerrain(tile.top_type);

    /// <summary>识别丘陵、高山、山巅及其积雪地皮。</summary>
    /// <param name="terrain">要判断的地皮类型，覆盖层可能为空。</param>
    private static bool IsMountainTerrain(TileTypeBase terrain)
        => terrain != null && (terrain.edge_hills || terrain.mountains || terrain.summit ||
                               terrain == TopTileLibrary.snow_hills);

    private static void ConfigurePassableMountain(TileTypeBase tileType, float walkMultiplier, int damage)
    {
        if (tileType == null)
        {
            return;
        }

        tileType.block = false;
        tileType.block_height = 0f;
        tileType.layer_type = TileLayerType.Ground;
        tileType.ground = true;
        tileType.walk_multiplier = walkMultiplier;
        tileType.damage_units = damage > 0;
        if (damage > 0)
        {
            tileType.damage = damage;
        }
    }
}
