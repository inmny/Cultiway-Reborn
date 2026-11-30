using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处点选的正上方压下一楔，劲力只交给途中的敌方构造屏障。</summary>
/// <param name="order">正式点选请求及其地块许可。</param>
/// <param name="heightScale">钢楔开始压下的相对高度。</param>
/// <param name="appearance">钢楔外观的放大与增长。</param>
internal static class BreakScreenCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BreakScreen", "element_root/iron",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.break_screen";
    internal const float Cost = 4f, Range = 5f;

    /// <summary>一次压下的固定劲力与垂直通路的起始高度。</summary>
    internal const float Force = 24f, TopHeight = 3.25f;

    /// <summary>聚楔和收束所用的世界秒数。</summary>
    internal const float GatherTime = .19f;
    internal const float SettleTime = .23f;

    /// <summary>供正式点选在支付前检查距离和地块许可。</summary>
    /// <param name="source">当前施术者。</param><param name="target">点选请求。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>点选只接受近处允许施法的实地。</summary>
    /// <param name="source">当前施术者。</param><param name="point">本次使用的地面坐标。</param>
    /// <param name="target">点选请求及其地块许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        AllowsLand(World.world, point, target);

    /// <summary>受理和压下时各确认一次地表及任务许可。</summary>
    /// <param name="map">本次施放所在世界。</param><param name="point">锁定的地面坐标。</param>
    /// <param name="target">本次点选请求。</param>
    internal static bool AllowsLand(MapBox map, Vector2 point, in ActiveAbilityTarget target, string ability = AbilityId)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, block: false, liquid: false } &&
               target.WorldScope?.IsValid() != false && target.WorldScope?.Allows(ability, tile) != false;
    }
}
