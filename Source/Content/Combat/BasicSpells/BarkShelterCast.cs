using Cultiway.Core.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Effects;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一枚带叶木梭送给另一名友方，抵达时只施加一次护甲祝福。</summary>
internal static class BarkShelterCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BarkShelter", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Guard,
    };

    /// <summary>公共登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.bark_shelter";

    /// <summary>灵力消耗、最远点选距离、护甲点数与状态的世界秒数。</summary>
    internal const float Cost = 4f, Range = 3.2f, ArmorBonus = 6f, Duration = 1f;

    /// <summary>聚梭、飞行、拆片和落空收势的世界秒数。</summary>
    internal const float GatherTime = .10f, TravelTime = .24f, SplitTime = .20f, MissTime = .13f;

    /// <summary>供支付前检查，只接受附近一名仍能受护的其他友方。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="target">点选目标以及任务附带的阵营和边界。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && CanReceiveArmor(receiver);

    /// <summary>确认活着的另一名友方仍在射程及允许作用的格内。</summary>
    /// <param name="caster">本次实际施术者。</param>
    /// <param name="receiver">选定的受术者。</param>
    /// <param name="target">本次任务的阵营和边界。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        receiver?.data != null && receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        receiver.hasHealth() && SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>荫护以原版满甲数值为拒绝线，仍挂着的同类祝福交给原状态自行结束。</summary>
    /// <param name="receiver">已经确认有效的受术者。</param>
    internal static bool CanReceiveArmor(Actor receiver) =>
        receiver.stats[S.armor] < WorldboxGame.BaseStats.Armor.normalize_max &&
        !CombatStatusEffects.HasStatus(receiver, StatusEffects.GuardBlessing);

    internal static float RecipientSide(Actor recipient) => recipient.flip ? 1f : -1f;
    internal static float RecipientHeight(Actor recipient) =>
        Mathf.Clamp(SpatialActorPose.Height(recipient), .55f, 2.20f);
    internal static Vector3 Landing(Vector3 foot, float side, float height) =>
        foot + new Vector3(side * .19f, -.19f, .27f) * height;

    internal static StatusReceipt ApplyGuard(Actor source, Actor recipient, float armor) =>
        CanReceiveArmor(recipient) ?
        CombatStatusEffects.ApplyStrongestStats(recipient, StatusEffects.GuardBlessing, Duration, armor, source,
            new BaseStats { [S.armor] = armor }) : default;
}
