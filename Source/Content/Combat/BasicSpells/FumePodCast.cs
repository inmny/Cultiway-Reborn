using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处干地放下一枚蛰雾壳，等首名敌人踏入后只施加一次已有的中毒。</summary>
/// <param name="order">正式地面点选、来源倍率与地图许可。</param>
/// <param name="radiusScale">触脚圈的实际半径倍率。</param>
/// <param name="appearance">巨相硬壳和翻雾的生长曲线。</param>
/// <param name="targets">选择阵中一人只触发一次时，保留已经踩开过壳的人物。</param>
internal static class FumePodCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FumePod", "skill_modifiers/poison",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>基础法术登记与实录使用的编号。</summary>
    internal const string AbilityId = "basic.fume_pod";

    /// <summary>灵力消耗、放置距离和脚点触发半径，距离以地块计。</summary>
    internal const float Cost = 4f, Range = 3.5f, Radius = .52f;

    /// <summary>等待、空收及开壳画面的世界秒数。</summary>
    internal const float WaitFor = 1f, FoldFor = .12f, PuffFor = .34f;

    /// <summary>已有中毒的时长及每秒毒量，沿用基础毒术的单份中毒。</summary>
    internal const float PoisonFor = 2.5f, PoisonPerSecond = 2f;

    /// <summary>正式入口在支付前检查是否点中了近处干地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">地面点选与地图许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) => CanPlaceAt(source, target.Position, target);

    /// <summary>支付前和实际创建时使用同一套距离与地表检查。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">准确的落点。</param>
    /// <param name="target">点地要求及本次地图许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && DryGround(World.world, point, target);

    /// <summary>只认可露出的干地，包括作用发生前重新核对后的实际地块。</summary>
    /// <param name="map">本次所属的世界。</param>
    /// <param name="point">落点或脚点的平面位置。</param>
    /// <param name="target">本次地图许可。</param>
    internal static bool DryGround(MapBox map, Vector2 point, in ActiveAbilityTarget target)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, liquid: false, lava: false, block: false, wall: false, mountains: false } &&
            tile.top_type is not { wall: true } and not { liquid: true } && tile.building?.isAlive() != true &&
            target.WorldScope?.Allows(AbilityId, tile) != false;
    }
}
