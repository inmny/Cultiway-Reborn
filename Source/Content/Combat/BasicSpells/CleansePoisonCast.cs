using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短蓄后清掉指定友方身上的中毒，接触画面以实际移除结果为准。</summary>
/// <param name="order">正式入口选定的人物和本次任务边界。</param>
/// <param name="paymentCost">配方在实际清毒后应支付的灵力，普通施放已预付。</param>
/// <param name="restoreBreath">主位是否在清毒成功后帮受术者恢复体力。</param>
/// <param name="appearance">折息的外观倍率和长成时间。</param>
internal static partial class CleansePoisonCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CleansePoison", "skills/purification_wave",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareTarget = (caster, target) => target.isActor() && SkillTargetRelationResolver.IsFriendly(caster, target) &&
            HasActivePoison(target.a),
        Role = BasicSpellRole.Support,
    };

    /// <summary>正式能力与实录使用的编号。</summary>
    internal const string AbilityId = "basic.cleanse_poison";

    /// <summary>单次清毒的基础灵力消耗。</summary>
    private const float Cost = 5f;

    /// <summary>允许受术者与施术者相距的最大地块数。</summary>
    internal const float Range = 8f;

    /// <summary>聚息、送出、成功收尾和失败收尾各用的世界秒数。</summary>
    internal const float GatherTime = .26f, TravelTime = .10f, CleanAfter = .46f, EmptyAfter = .13f;

    /// <summary>供正式入口在支付前判断指定人物身上是否还有有效的模组中毒。</summary>
    /// <param name="target">已经选中的人物，可以是施术者自身。</param>
    internal static bool HasActivePoison(Actor target) =>
        target?.data != null && !target.isRekt() && target.isAlive() && StatusEffects.Poison != null &&
        CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Poison, out _);

    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget order) =>
        caster?.data != null && receiver?.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, order.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (order.WorldScope == null || order.WorldScope.IsValid() && order.WorldScope.Allows(AbilityId, tile));

    internal static Vector3 TouchPoint(Vector3 foot, float height, Vector2 forward) =>
        foot - (Vector3)forward * (height * .23f) + Vector3.forward * (height * .48f);
}
