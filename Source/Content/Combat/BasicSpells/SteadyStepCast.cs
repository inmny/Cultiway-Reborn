using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短风片在友方实际脚边合拢，结束他当前这一次贴地横滑。</summary>
internal static class SteadyStepCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SteadyStep", "skills/haste_blessing",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        PayOnEffect = true,
        Role = BasicSpellRole.Support,
    };

    /// <summary>基础法术登记与实录使用的编号。</summary>
    internal const string AbilityId = "basic.steady_step";

    /// <summary>生效时的灵力花费与最远点选距离。</summary>
    internal const float Cost = 4f, Range = 4f;

    /// <summary>两片风合拢、触脚后退回以及中途空收所用的世界秒数。</summary>
    internal const float ContactTime = .16f, ReleaseTime = .29f, EmptyTime = .16f;

    /// <summary>受理前确认近处有符合条件且正在横滑的友方。</summary>
    /// <param name="caster">准备施术的人物。</param>
    /// <param name="target">本次点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) &&
        ConstructedActorImpulse.TryGetGroundPush(receiver, out _, out _);

    /// <summary>按受术者此刻的阵营、实际脚下和任务区域检查距离与许可。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">实际受术者。</param>
    /// <param name="target">受理点选时的阵营、区域要求。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver.data != null && receiver != caster && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile && !tile.Type.liquid &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    internal static bool StopSlide(Actor caster, Actor receiver, ConstructedActorImpulse.Motion original)
    {
        using var payment = ConstructionResources.TryBegin(caster.GetExtend(), "wakan", Cost);
        if (payment == null || !ConstructedActorImpulse.TryEndGroundPush(receiver, original)) return false;
        payment.Commit();
        return true;
    }
}
