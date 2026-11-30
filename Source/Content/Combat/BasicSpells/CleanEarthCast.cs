using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>收拢一点焦土，只清除点选地块的原版焦黑。</summary>
/// <param name="order">正式施放核对过的点选和世界许可。</param>
/// <param name="appearance">本阵位翻卷焦壳的外观和生长时间。</param>
/// <param name="axis">阵列朝向，用于确定两岸外翻的方向。</param>
internal static class CleanEarthCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CleanEarth", "element_root/earth",
        4f, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>点选登记和世界许可共用的编号。</summary>
    internal const string AbilityId = "basic.clean_earth";

    /// <summary>从施术者到目标格中心的最大距离。</summary>
    internal const float Range = 3.5f;

    /// <summary>土片收拢到真实翻土的一拍，单位为世界秒。</summary>
    internal const float GatherTime = .26f;

    /// <summary>供正式入口在支付前判断点选的这一格能否清焦。</summary>
    /// <param name="source">当前施术者。</param>
    /// <param name="target">点选位置及任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2 point = target.Position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanClean(source, tile, target.WorldScope);
    }

    /// <summary>受理和翻土前共用同一套格心距离、地表、原版焦黑与许可检查。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">当前地图里的目标格。</param>
    /// <param name="scope">本次行动的动态许可。</param>
    internal static bool CanClean(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanCleanTile(tile, scope) && (CentreOf(tile.pos) - source.current_position).sqrMagnitude <= Range * Range;

    internal static bool CanCleanTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.main_type is { liquid: false } &&
        tile.Type is { ground: true, liquid: false } &&
        tile.burned_stages > 0 && !tile.isOnFire() &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>取原版地图格中心，让距离、画层和结果使用同一处位置。</summary>
    /// <param name="tileCell">原版地图格坐标。</param>
    private static Vector2 CentreOf(Vector2Int tileCell) => new(tileCell.x + .5f, tileCell.y + .5f);
}
