using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WaterPressEffects;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选处垂直压下一块水，只在触地时沿施术来向推一名近处敌人。</summary>
/// <param name="order">正式入口传来的点选和地块许可。</param>
/// <param name="radiusScale">该阵位选择敌人的地面半径倍率。</param>
/// <param name="appearance">水楔巨相外观和生长时间。</param>
/// <param name="targets">阵位共用的已推过人物名单。</param>
/// <param name="selectedId">寻敌词条为本阵位锁定的人物编号，普通点选为零。</param>
internal static class WaterPressCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WaterPress", "element_root/water",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>供基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.water_press";

    /// <summary>灵力费用、点选距离和判定脚点的半径，距离按地格计。</summary>
    internal const float Cost = 5f, Range = 3.8f, Radius = .62f;

    /// <summary>从施放开始到水面成形、压到地面的世界秒数。</summary>
    internal const float GatherAt = .12f, LandAt = .44f;

    /// <summary>支付前检查是不是近处的实地，也允许点选无人空地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选坐标及本次地块许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>检查来源、距离和这块地能不能承接水楔。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">将要落下水楔的地图坐标。</param>
    /// <param name="target">点选及本次地块许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && AllowsGround(World.world, point, target.WorldScope, AbilityId);
}
