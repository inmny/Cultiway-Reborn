using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.Combat.RiceField;

/// <summary>给动画返回实际有地面支撑及已改变的地块数量。</summary>
internal readonly struct CityGroundResult(bool land, int changed)
{
    internal readonly bool Land = land;
    internal readonly int Changed = changed;
}

/// <summary>把落剑和岩层的接触带交给原版地形与建筑规则。</summary>
internal static class CityArtTerrain
{
    /// <summary>城区中的建筑沿原版流程化为废墟或倒塌。</summary>
    private static readonly TerraformOptions Ruins = new() { make_ruins = true, remove_frozen = true };

    /// <summary>落剑留下干坑。</summary>
    internal static CityGroundResult Cut(MapBox map, Vector2 point, float radius, HashSet<WorldTile> affected) =>
        Apply(map, point, radius * .86f, radius * .53f, affected, _ => TileLibrary.pit_shallow_waters);

    /// <summary>岩层抬成丘地，原来的高山保留。</summary>
    internal static CityGroundResult Raise(MapBox map, Vector2 point, float radius, HashSet<WorldTile> affected) =>
        Apply(map, point, radius, radius * .49f, affected, tile =>
            tile.main_type == TileLibrary.mountains ? tile.main_type : TileLibrary.hills);

    /// <summary>按地块中心取样，并用原版地图流程提交每一格。</summary>
    /// <param name="world">当前施术地图。</param>
    /// <param name="point">本段演出与结算共用的地图位置。</param>
    /// <param name="across">椭圆横轴半径。</param>
    /// <param name="depth">椭圆纵轴半径。</param>
    /// <param name="affected">同一次施放已处理的地块。</param>
    /// <param name="select">本招根据地块选择新地形。</param>
    private static CityGroundResult Apply(MapBox world, Vector2 point, float across, float depth,
        HashSet<WorldTile> affected, System.Func<WorldTile, TileType> select)
    {
        bool foundLand = false;
        int changed = 0;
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

                var before = (tile.main_type, tile.top_type, tile.Height);
                MapAction.terraformMain(tile, select(tile), Ruins);
                if (before != (tile.main_type, tile.top_type, tile.Height)) changed++;
            }

        return new CityGroundResult(foundLand, changed);
    }
}
