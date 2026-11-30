using System;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一簇凝露送到一名友方脚边，补一次原版营养。</summary>
internal static class NourishDewCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.NourishDew", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>基础法术登记与实录使用的编号。</summary>
    internal const string AbilityId = "basic.nourish_dew";

    /// <summary>每次灵力消耗、最远选人距离和最多补充的营养点数。</summary>
    internal const float Cost = 4f, Range = 3f;
    internal const int MaxNutritionGain = 12;

    /// <summary>聚露、飞行、成功余势与空收各自的世界秒数。</summary>
    internal const float GatherTime = .10f, TravelTime = .24f, SplashTime = .28f, FadeTime = .13f;

    /// <summary>支付前检查附近的另一名友方是否需要食物且能补营养。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">本次点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        target.Object is Actor receiver && CanReach(caster, receiver, caster.current_position, target) &&
        receiver.needsFood() && receiver.getNutrition() < receiver.getMaxNutrition();

    /// <summary>检查友方、距离和当前所在格。是否还有营养缺口另在受理和触脚时检查。</summary>
    /// <param name="caster">本次施术者。</param>
    /// <param name="receiver">本次受术者。</param>
    /// <param name="from">当前出手脚点。凝露离手后固定。</param>
    /// <param name="target">本次施放的阵营和世界边界。</param>
    internal static bool CanReach(Actor caster, Actor receiver, Vector2 from, in ActiveAbilityTarget target) =>
        receiver.data != null && receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - from).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));
}
