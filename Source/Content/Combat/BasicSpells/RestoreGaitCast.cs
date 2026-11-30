using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处友方的脚跟合拢两片暖金折带，解除一次原版旧伤。</summary>
internal static partial class RestoreGaitCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RestoreGait", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>能力登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.restore_gait";

    /// <summary>一次施放的灵力花费和最远点选距离。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>成形到接触、亮后收带和空收分别用的世界秒数。</summary>
    internal const float ContactTime = .30f, FoldTime = .27f, EmptyTime = .14f;

    /// <summary>支付前检查点选者是否为附近仍带旧伤的友人。</summary>
    /// <param name="caster">准备施术的人物。</param>
    /// <param name="target">正式入口交来的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && receiver.hasTrait("crippled");

    /// <summary>检查存活、当前友方关系、实际距离和区域许可。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">受术者。</param>
    /// <param name="target">点选时采用的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver?.data != null && receiver != caster && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    internal static Vector3 ReadHeel(Actor recipient, out float scale, out float facing)
    {
        scale = Mathf.Clamp(SpatialActorPose.Height(recipient), .60f, 1.45f);
        facing = recipient.flip ? 1f : -1f;
        if (!recipient.is_visible)
            return SpatialActorPose.Foot(recipient) - Vector3.right * (facing * scale * .12f);

        Vector3 body = recipient.cur_transform_position;
        float shadowY = recipient.current_shadow_position.y;
        return new Vector3(body.x - facing * scale * .12f, shadowY, Mathf.Max(0f, body.y - shadowY));
    }

    internal static bool RemoveInjury(Actor recipient, ActorTrait injury) =>
        injury != null && recipient.removeTrait(injury) && !recipient.hasTrait(injury);
}
