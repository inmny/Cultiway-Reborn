using System;
using System.Collections.Generic;
using strings;

namespace Cultiway.Content;

/// <summary>核对扩建占地里哪些建筑可以腾退。</summary>
/// <param name="target">升级后的建筑样式。</param>
internal sealed class BuildingUpgradeClearance(BuildingAsset target)
{
    /// <summary>本轮已经核对过的房型等级。</summary>
    private readonly Dictionary<BuildingAsset, int> levels = new();

    /// <summary>大厅可以腾退本村任何建筑。其他建筑只可腾退较低级的民房和原有的自然障碍。</summary>
    /// <param name="city">正在扩建的村庄。</param>
    /// <param name="obstacle">占用新地基的建筑。</param>
    internal bool CanRemove(City city, Building obstacle) =>
        !(obstacle.asset.type == S_BuildingType.type_bonfire &&
            (obstacle.resources != null || Administration.DistrictConstruction.Active(city) != null)) &&
        obstacle.city == city && (target.type == S_BuildingType.type_hall || IsNatural(obstacle.asset) ||
            obstacle.asset.type == S_BuildingType.type_house && Level(obstacle.asset) < Level(target));

    /// <summary>树木、草花和作物沿用原有的清理规则。</summary>
    /// <param name="asset">占用地基的物体类型。</param>
    internal static bool IsNatural(BuildingAsset asset) => asset.flora ||
        asset.building_type == BuildingType.Building_Wheat ||
        asset.flora_type is FloraType.Tree or FloraType.Plant or FloraType.Fungi ||
        asset.type is "type_crops" or "type_tree" or "type_vegetation" or "type_flower";

    /// <summary>结合配置等级和实际升级顺序，区分编号相同的帐篷、民房和风车。</summary>
    /// <param name="asset">要比较等级的建筑类型。</param>
    private int Level(BuildingAsset asset)
    {
        if (levels.TryGetValue(asset, out int level)) return level;
        level = asset.upgrade_level;
        int steps = 0;
        var seen = new HashSet<BuildingAsset> { asset };
        for (var current = asset; !string.IsNullOrEmpty(current.upgraded_from);)
        {
            var previous = AssetManager.buildings.get(current.upgraded_from);
            if (previous == null || previous.type != asset.type || !seen.Add(previous)) break;
            level = Math.Max(level, previous.upgrade_level + ++steps);
            current = previous;
        }
        levels.Add(asset, level);
        return level;
    }
}
