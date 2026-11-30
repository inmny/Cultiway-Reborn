using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从施术者掌前送出小雷，到另一名友方脚边解除原版昏眩。</summary>
/// <param name="order">受理时点选的人物、阵营和世界范围。</param>
/// <param name="paymentCost">阵位实际醒转时应付的灵力，原术已预付。</param>
/// <param name="recoveryPower">解眩后用于恢复体力的额外作用量。</param>
/// <param name="appearance">电体大小和成形时间。</param>
internal static partial class WakeSparkCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WakeSpark", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>登记和实录使用的同一个法术编号。</summary>
    internal const string AbilityId = "basic.wake_spark";

    /// <summary>一次施放的灵力消耗与最远地块距离。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>聚电、离手、触脚回落和空落的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .17f, RecoilTime = .25f, EmptyTime = .13f;

    /// <summary>巨相留出架起电桥和逐段折落的时间。</summary>
    internal const float BridgeTravelTime = .51f, BridgeRecoilTime = .62f;

    /// <summary>支付之前检查目标仍在可达范围内，且原版昏眩还有效。</summary>
    /// <param name="caster">准备施放的原版人物。</param>
    /// <param name="target">本次点选。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target)
    {
        Actor receiver = target.Object as Actor;
        return CanReach(caster, receiver, target) && FindStun(receiver) != null;
    }

    /// <summary>受理和追踪沿用友方支援的距离、阵营和世界范围规则。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">候选受术者。</param>
    /// <param name="target">本次点选的阵营和世界范围。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        receiver?.data != null && receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>原版可能稍后才从表里取走状态，这里只认尚未结束且有剩余时间的昏眩。</summary>
    /// <param name="receiver">有效的受术者。</param>
    internal static Status FindStun(Actor receiver)
    {
        StatusAsset stun = WorldboxGame.StatusEffects.Stunned;
        return stun != null && receiver.getStatusesDict().TryGetValue(stun.id, out Status status) &&
            status.asset == stun && !status.is_finished && status.getRemainingTime() > 0d ? status : null;
    }

    internal static Vector3 BoltPoint(Vector3 hand, Vector3 foot, Vector2 incoming, float footScale,
        float height, float progress)
    {
        Vector3 crest = foot + Vector3.forward * (height * footScale) - (Vector3)incoming * .16f;
        if (progress < .63f)
        {
            float approach = progress / .63f;
            return Vector3.Lerp(hand, crest, approach) + Vector3.forward * (.75f * approach * (1f - approach));
        }

        float fall = (progress - .63f) / .37f;
        return Vector3.Lerp(crest, foot, fall * (.4f + .6f * fall));
    }
}
