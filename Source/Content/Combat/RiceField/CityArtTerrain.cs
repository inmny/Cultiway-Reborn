using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.Combat.RiceField;

/// <summary>把落剑和岩层的接触带交给原版地形与建筑规则。</summary>
internal static class CityArtTerrain
{
    /// <summary>城区中的建筑沿原版流程化为废墟或倒塌。</summary>
    private static readonly TerraformOptions Ruins = new() { make_ruins = true, remove_frozen = true };

    /// <summary>修改实际接触带内的陆地。落剑留下干坑，岩层留下丘地。</summary>
    /// <param name="world">当前施术地图。</param>
    /// <param name="point">本段演出与结算共用的地图位置。</param>
    /// <param name="radius">本段作用半径。</param>
    /// <param name="swords">剑尖触地或地脉抬升。</param>
    /// <param name="affected">同一次施放已处理的地块。</param>
    internal static bool Apply(MapBox world, Vector2 point, float radius, bool swords, HashSet<WorldTile> affected)
    {
        // 地面留下的形状跟随长而窄的裁切口，外沿扬尘不改变地块。
        float across = radius * (swords ? .86f : 1f);
        float depth = radius * (swords ? .53f : .49f);
        TileType type = swords ? TileLibrary.pit_shallow_waters : TileLibrary.hills;
        bool foundLand = false;
        for (int y = Mathf.Max(0, Mathf.FloorToInt(point.y - depth));
             y < Mathf.Min(MapBox.height, Mathf.CeilToInt(point.y + depth)); y++)
            for (int x = Mathf.Max(0, Mathf.FloorToInt(point.x - across));
                 x < Mathf.Min(MapBox.width, Mathf.CeilToInt(point.x + across)); x++)
            {
                float u = (x + .5f - point.x) / across;
                float v = (y + .5f - point.y) / depth;
                if (u * u + v * v > 1f) continue;
                WorldTile tile = world.GetTileSimple(x, y);
                if (tile == null || tile.Type.liquid || tile.Type.lava) continue;
                foundLand = true;
                if (!affected.Add(tile)) continue;

                // 剑只切开落点附近地面，抬升遇到本来更高的山体时保留其层级。
                TileType result = !swords && tile.main_type == TileLibrary.mountains ? tile.main_type : type;
                MapAction.terraformMain(tile, result, Ruins);
            }

        return foundLand;
    }
}
