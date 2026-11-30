using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在一名友方脚边引出短泉，触脚时恢复一次原版体力。</summary>
internal static class StaminaSpringCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StaminaSpring", "element_root/water",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>正式能力和实录共用的编号。</summary>
    internal const string AbilityId = "basic.stamina_spring";

    /// <summary>消耗的灵力和最远点选距离。</summary>
    internal const float Cost = 4f, Range = 3f;

    /// <summary>一次最多恢复的原版体力点数。</summary>
    internal const int MaxStaminaGain = 8;

    /// <summary>水芽聚成、泉水触脚以及收尾所用的世界秒数。</summary>
    internal const float GatherTime = .16f, ContactTime = .42f, DrainTime = .34f, EmptyTime = .18f;

    /// <summary>泉水送到脚位时可达到的离地高度。画面用相同的高度画出水尖。</summary>
    internal const float ReachHeight = .40f;

    /// <summary>付费前检查活着的施术者是否点选了附近缺体力的友方。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">本次点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && !caster.isRekt() &&
        target.Object is Actor receiver && CanReach(caster, receiver, target) && NeedsStamina(receiver);

    /// <summary>检查距离、敌我以及受术者是否还在可作用的格子内。</summary>
    /// <param name="caster">本次施术者。</param>
    /// <param name="receiver">本次受术者。</param>
    /// <param name="target">本次请求的阵营和世界边界。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        receiver != caster && receiver.data != null && receiver.isAlive() && !receiver.isRekt() &&
        !receiver.isInsideSomething() &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>读取人物当前的普通体力缺口。</summary>
    /// <param name="receiver">要检查体力的人物。</param>
    private static bool NeedsStamina(Actor receiver) => receiver.getStamina() < receiver.getMaxStamina();
}
