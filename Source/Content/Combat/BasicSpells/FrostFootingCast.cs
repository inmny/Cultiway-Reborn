using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让点选的一格浅水短暂成为可步行的薄冰。</summary>
/// <param name="order">正式施放收到的点选和地块许可。</param>
/// <param name="bearing">本阵位是否能由站稳的施术者维持。</param>
/// <param name="appearance">桥面的画面倍率与生长时间。</param>
/// <param name="bridgeAxis">阵中共用的桥向。</param>
internal static class FrostFootingCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrostFooting", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>点选登记使用的编号。</summary>
    internal const string AbilityId = "basic.frost_footing";

    /// <summary>灵力费用、最远点选距离和成冰后的世界秒数。</summary>
    internal const float Cost = 3f, Range = 4f, Lifetime = 3.5f;

    /// <summary>水面开始收拢到实际成冰的世界秒数。</summary>
    internal const float GatherTime = .24f;

    /// <summary>支付前检查普通世界内点到的浅水和任务许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选位置及本次许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        AimTile(source, target) != null;

    /// <summary>取得点到的原版格子，距离按施术者到格心计算。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">地块点选及本次许可。</param>
    private static WorldTile AimTile(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() ||
            !ReferenceEquals(map.units.get(source.id), source) || target.Object != null)
            return null;

        Vector3 point = target.Position;
        WorldTile aim = map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return FrostFootingSurface.CanForm(aim) &&
               ((Vector2)aim.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
               target.WorldScope?.IsValid() != false && target.WorldScope?.Allows(AbilityId, aim) != false
            ? aim : null;
    }
}
