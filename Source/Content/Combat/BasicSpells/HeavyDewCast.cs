using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一团沉露压向点选的干地，只在真正触地时尝试削弱最近的一名接地敌人。</summary>
/// <param name="order">正式入口收到的点选和地图许可。</param>
/// <param name="targets">整阵只削弱同一敌人一次时，共用的已作用人物记录。</param>
/// <param name="appearance">露团形体的外观倍率和增长时间。</param>
/// <param name="radiusScale">真正用于脚点判定的半径倍率。</param>
internal static partial class HeavyDewCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HeavyDew", "element_root/water",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.heavy_dew";

    /// <summary>灵力费用、点选距离、脚点判定半径和削弱的基础秒数。</summary>
    internal const float Cost = 4f, Range = 3.8f, Radius = .75f, WeakenTime = 2.2f;

    /// <summary>沿用原版攻击伤害倍率，使削弱时的普攻伤害降低两成。</summary>
    internal const float DamageMultiplierDelta = -.2f;

    /// <summary>水团成形、触地及两种散开的时长，按世界秒计。</summary>
    internal const float ReleaseAt = .12f, LandAt = .49f, GroundTail = .36f, BlockedTail = .21f;

    /// <summary>受理前只认近处的干地点选，允许点空地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">要检查的点选和地图许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>复核实际坐标、手够到的距离和当前地面。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">要落下露团的位置。</param>
    /// <param name="target">正式入口提供的许可。</param>
    internal static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        World.world is { } map && source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && AllowsGround(map, point, target);

    /// <summary>确认地面仍然干燥、畅通并允许本次作用。</summary>
    /// <param name="map">本次世界。</param>
    /// <param name="point">要核对的真实地面位置。</param>
    /// <param name="target">本次地图许可。</param>
    internal static bool AllowsGround(MapBox map, Vector2 point, in ActiveAbilityTarget target) =>
        WallSparkContact.TileAt(map, point) is { Type: { ground: true, liquid: false, lava: false } } tile &&
        !IsWall(tile) && !IsStructure(tile.building) && target.WorldScope?.Allows(AbilityId, tile) != false;
}
