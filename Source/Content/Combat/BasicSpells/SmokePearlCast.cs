using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一颗低飞的烟珠送到点选友人的脚边，只在接触时施加一次现有隐匿。</summary>
/// <param name="order">点选的人物、阵营和本次任务许可。</param>
/// <param name="appearance">各阵位自身的烟幕展幅和生长时间。</param>
/// <param name="veilDirection">整列烟幕共同铺展的方向。</param>
internal static class SmokePearlCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SmokePearl", "element_root/neg",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术和实录共用的编号。</summary>
    internal const string AbilityId = "basic.smoke_pearl";

    /// <summary>灵力消耗、点选距离和隐匿世界秒数。</summary>
    internal const float Cost = 5f, Range = 4.5f, Duration = 2f;

    /// <summary>飞行速度、瞄点补正速度、短弧和接触珠体半径。</summary>
    internal const float Speed = 10f, AimSpeed = 4f, Arc = .12f, Radius = .19f;

    /// <summary>碰脚和空收后的绘制时长，以世界秒计。</summary>
    internal const float SplitTime = .42f, FoldTime = .14f;

    /// <summary>大烟幕铺开后逐层拆散所需的世界秒数。</summary>
    internal const float CurtainTime = 1.46f;

    /// <summary>在支付前检查另一位友人、射程、任务许可和已有隐匿。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">本次点选及任务范围。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && !source.isRekt() && source.isAlive() && request.Object is Actor target &&
        CanReach(source, target, request);

    /// <summary>按当前敌我关系、距离和脚下地图格判定能否作用。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选人物。</param>
    /// <param name="request">本次点选及任务范围。</param>
    private static bool CanReach(Actor source, Actor target, in ActiveAbilityTarget request) =>
        CanDeliverTo(source, target, request) &&
        !CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Concealed, out _);

    internal static bool CanDeliverTo(Actor source, Actor target, in ActiveAbilityTarget request) =>
        target.data != null && target != source && !target.isRekt() && target.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(source, target, request.AttackKingdom) &&
        (target.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        request.WorldScope?.IsValid() != false && Allows(World.world, target.current_position, request);

    /// <summary>按实际坐标核对脚点或触点所在的地图格。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">需要检查的实际位置。</param>
    /// <param name="request">本次施放的许可。</param>
    private static bool Allows(MapBox map, Vector2 point, in ActiveAbilityTarget request) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.Allows(AbilityId, tile) != false;

    internal static float Conceal(Actor source, Actor target, float strength)
    {
        if (CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Concealed, out _)) return 0f;
        var status = CombatStatusEffects.ApplyConfirmedStatus(
            target, StatusEffects.Concealed, Duration * strength, source, source.GetExtend().GetPowerLevel());
        if (status.IsNull) return 0f;
        status.RemoveComponent<StatusParticleState>();
        target.updateStats();
        return status.GetComponent<AliveTimeLimit>().value;
    }
}
