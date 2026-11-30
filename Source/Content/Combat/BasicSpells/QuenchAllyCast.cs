using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>给选中的友方送一股短泉，到脚边时只清除当时仍有效的人物燃烧。</summary>
/// <param name="order">正式入口选中的人物、阵营和任务边界。</param>
/// <param name="paymentCost">配方在实际清火后应支付的灵力，普通施放已预付。</param>
/// <param name="tendBurn">主阵位在确实熄火后是否照护伤员。</param>
/// <param name="appearance">本次短泉外观的增长方式。</param>
internal static partial class QuenchAllyCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.QuenchAlly", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareTarget = (caster, target) => target.isActor() && SkillTargetRelationResolver.IsFriendly(caster, target) &&
            HasActiveBurning(target.a),
        Role = BasicSpellRole.Support,
    };

    /// <summary>登记与实录编号、灵力消耗和最大施放距离。</summary>
    internal const string AbilityId = "basic.quench_ally";
    internal const float Cost = 5f, Range = 4.5f;

    /// <summary>聚水、离手飞行、散沫和散汽分别需要的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .20f, SplashTime = .28f, SteamTime = .48f;

    /// <summary>巨相在确实熄火后继续翻卷和回落的时间。</summary>
    internal const float GrandSettleTime = 1.26f;

    /// <summary>供正式入口在支付前检查两套人物燃烧。</summary>
    /// <param name="target">点选的活人，可以是施术者本人。</param>
    internal static bool HasActiveBurning(Actor target) =>
        target?.data != null && !target.isRekt() && target.isAlive() &&
        (HasModBurn(target) || FindNativeBurn(target) != null);

    /// <summary>检查模组的燃烧是否仍挂在人物身上且未到期。</summary>
    /// <param name="target">实际受术人物。</param>
    private static bool HasModBurn(Actor target) =>
        StatusEffects.Burn != null && CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Burn, out _);

    /// <summary>原版已标为结束的状态可能还在表里，只有未结束且有剩余时间的燃烧才算。</summary>
    /// <param name="target">实际受术人物。</param>
    private static Status FindNativeBurn(Actor target)
    {
        StatusAsset burning = WorldboxGame.StatusEffects.Burning;
        foreach (Status status in target.getStatuses())
            if (status.asset == burning && !status.is_finished && status.getRemainingTime() > 0d) return status;
        return null;
    }

    internal static bool CanReach(Actor source, Actor receiver, in ActiveAbilityTarget order) =>
        source?.data != null && receiver?.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(source, receiver, order.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (order.WorldScope == null || order.WorldScope.IsValid() && order.WorldScope.Allows(AbilityId, tile));

    internal static Vector3 ReadHand(Actor source, Vector2 facing) =>
        SpatialActorPose.Hand(source, facing, Mathf.Clamp(SpatialActorPose.Height(source) * .24f, .18f, .5f));

    internal static (int Mod, bool Native) PutOut(Actor receiver)
    {
        int count = HasModBurn(receiver) ? CombatStatusEffects.RemoveStatus(receiver, StatusEffects.Burn) : 0;
        if (count > 0 && HasModBurn(receiver)) count = 0;
        Status native = FindNativeBurn(receiver);
        if (native == null) return (count, false);
        receiver.finishStatusEffect(native.asset.id);
        return (count, native.is_finished && FindNativeBurn(receiver) == null);
    }

    internal static Vector3 WaterPoint(Vector3 hand, Vector3 foot, float progress) =>
        Vector3.Lerp(hand, foot, progress) + Vector3.forward * (.72f * progress * (1f - progress));
}
