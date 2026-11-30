using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一口暖息送到另一名友方脚边，只解除抵达时仍有效的模组冻结。</summary>
/// <param name="order">正式入口选定的人物、阵营和本次施放的世界范围。</param>
/// <param name="paymentCost">配方在实际解冻后应支付的灵力，普通施放已预付。</param>
/// <param name="tendWound">是否在成功解冻后照护伤势。</param>
/// <param name="appearance">暖扇巨相的大小和增长速度。</param>
internal static partial class ThawAidCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThawAid", "element_root/fire",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.thaw_aid";

    /// <summary>一次受理的灵力消耗和允许点选的地块距离。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>聚火、送息、消冰和空收的时长，单位为世界秒。</summary>
    internal const float GatherTime = .14f, TravelTime = .20f, MeltTime = .48f, EmptyTime = .12f;

    /// <summary>支付前检查另一名实际可达的友方身上是否仍有模组冻结。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">正式入口提交的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target)
    {
        Actor receiver = target.Object as Actor;
        return CanReach(caster, receiver, target) && HasActiveFreeze(receiver);
    }

    /// <summary>查询尚未到期的模组冻结，供点选和抵达时使用。</summary>
    /// <param name="target">候选受术人物。</param>
    internal static bool HasActiveFreeze(Actor target) =>
        target?.data != null && !target.isRekt() && target.isAlive() && StatusEffects.Freeze != null &&
        CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Freeze, out _);

    /// <summary>用同一套身份、阵营、距离和区域规则检查受理与抵达。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">点选的人物。</param>
    /// <param name="target">本次提交的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        receiver?.data != null && receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    internal static Vector3 ReadHand(Actor caster, Vector2 direction, float distance)
    {
        float reach = Mathf.Min(SpatialActorPose.Height(caster) * .26f, Mathf.Min(.42f, distance * .42f));
        return SpatialActorPose.Hand(caster, direction, reach);
    }

    internal static Vector3 BreathPoint(Vector3 start, Vector3 end, float progress) =>
        Vector3.Lerp(start, end, progress) + Vector3.forward * (.60f * progress * (1f - progress));
}
