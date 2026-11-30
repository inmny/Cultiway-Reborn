using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送一盏薄灯到指定友方身前，在翻芯时解除一份仍生效的虚弱。</summary>
internal static partial class WarmLanternCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WarmLantern", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.warm_lantern";

    /// <summary>消耗的灵力与点选距离上限，距离以地块计。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>成灯、送灯、托灯、升散与空收分别经过的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .28f, HoldTime = .10f, FadeTime = .37f, EmptyTime = .16f;

    /// <summary>支付前确认点选的是近处另一名活友方，且身上确有模组虚弱。</summary>
    /// <param name="caster">准备施放温灯的人物。</param>
    /// <param name="target">正式入口交来的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) &&
        CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.Weaken, out _);

    /// <summary>受理和结算共用的存活、敌我、距离和区域检查。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="receiver">受术者。</param>
    /// <param name="target">点选采用的阵营和作用区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver?.data != null && receiver != caster &&
        receiver.isAlive() && SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    internal static LanternPose ReadLanternPose(Actor recipient)
    {
        Vector3 foot = SpatialActorPose.Foot(recipient);
        float bodyHeight = SpatialActorPose.Height(recipient);
        Vector3 head = foot + Vector3.forward * bodyHeight * .87f;
        if (recipient.getAnimationFrameData() != null)
        {
            Vector3 projectedHead = recipient.getHeadOffsetPositionForFunRendering();
            head = new Vector3(projectedHead.x, foot.y, projectedHead.y - foot.y);
        }
        float side = recipient.flip ? 1f : -1f;
        Vector3 shoulder = head + new Vector3(side * bodyHeight * .21f, 0f, -bodyHeight * .27f);
        Vector3 seat = shoulder + new Vector3(side * bodyHeight * .45f, -bodyHeight * .07f, 0f);
        return new LanternPose(head, shoulder, seat, side, bodyHeight);
    }

    internal readonly struct LanternPose(Vector3 head, Vector3 shoulder, Vector3 seat, float side, float height)
    {
        internal readonly Vector3 Head = head, Shoulder = shoulder, Seat = seat;
        internal readonly float Side = side, Height = height;
    }
}
