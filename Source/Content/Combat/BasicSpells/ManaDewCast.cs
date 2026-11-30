using System;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一滴水送给附近的另一名友方，触身时补一次原版法力。</summary>
internal static class ManaDewCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ManaDew", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术表和实录使用的编号。</summary>
    internal const string AbilityId = "basic.mana_dew";

    /// <summary>本次施放的灵力消耗与最远点选距离。</summary>
    internal const float Cost = 4f, Range = 4f;

    /// <summary>一次最多补充的原版法力。</summary>
    internal const int ManaGain = 6;

    /// <summary>聚露、飞行、有增量时的水膜与空收各自用的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .36f, FilmTime = .29f, FadeTime = .15f;

    /// <summary>付费前检查人物身份、距离、友方关系和原版法力缺口。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">选中的对象和本次许可。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        target.Object is Actor receiver && receiver.data != null &&
        World.world?.units.get(receiver.data.id) == receiver && CanReach(caster, receiver, target);

    /// <summary>检查另一个活着的真实友方是否仍可触及、可受术且确实缺少法力。</summary>
    /// <param name="caster">本次施术者。</param>
    /// <param name="receiver">本次受术者。</param>
    /// <param name="target">本次点选的阵营及世界许可。</param>
    private static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        CanReachBody(caster, receiver, target) &&
        receiver.getMaxMana() is > 0 and var maximum && receiver.getMana() < maximum;

    internal static bool CanReachBody(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        !receiver.isInsideSomething() && !receiver.isInMagnet() &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver) &&
        (target.AttackKingdom == null || SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom)) &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));
}
