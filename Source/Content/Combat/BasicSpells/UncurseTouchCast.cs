using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处友人的前胸合上一片暖光，只结束本次点选确认的原版诅咒。</summary>
internal static class UncurseTouchCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.UncurseTouch", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>能力登记和游戏实录使用的编号。</summary>
    internal const string AbilityId = "basic.uncurse_touch";

    /// <summary>一次施放的灵力花费与最远点选距离。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>原版持续诅咒在状态库里的编号。</summary>
    internal const string CurseId = "cursed";

    /// <summary>碰合、分开与空收所用的世界秒数。</summary>
    internal const float ContactTime = .23f, PeelTime = .24f, EmptyTime = .12f;

    /// <summary>支付前检查附近友人身上是否确有尚未结束的原版诅咒。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">正式入口接到的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && FindCurse(receiver) != null;

    /// <summary>检查双方存活、实际距离、友方关系和点选区域。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">点选的另一名人物。</param>
    /// <param name="target">施放所用的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver != caster &&
        receiver.data != null && receiver.isAlive() && !receiver.isRekt() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>从原版状态表读取真正仍在生效的持续诅咒。</summary>
    /// <param name="receiver">已确认身份的受术者。</param>
    internal static Status FindCurse(Actor receiver) =>
        receiver.getStatusesDict().TryGetValue(CurseId, out Status curse) &&
        curse.asset == AssetManager.status.get(CurseId) && !curse.is_finished && curse.getRemainingTime() > 0d
            ? curse : null;

    /// <summary>从当前画出的身体原点和头部挂点取胸口高度，前沿随人物朝向翻转。</summary>
    internal static bool ClearCurse(Actor actor, Status curse)
    {
        actor.finishStatusEffect(CurseId);
        return curse.is_finished;
    }

    internal static Vector3 ChestAt(Actor recipient, out float scale, out float facing)
    {
        float height = SpatialActorPose.Height(recipient);
        scale = Mathf.Clamp(height, .52f, 1.45f);
        facing = recipient.flip ? 1f : -1f;
        if (recipient.is_visible && recipient.getAnimationFrameData() != null)
        {
            Vector3 body = recipient.cur_transform_position;
            Vector3 head = recipient.getHeadOffsetPositionForFunRendering();
            float groundY = recipient.current_shadow_position.y;
            return new Vector3(Mathf.Lerp(body.x, head.x, .52f) + facing * height * .17f,
                groundY, Mathf.Lerp(body.y, head.y, .57f) - groundY);
        }

        return SpatialActorPose.Foot(recipient) +
            new Vector3(facing * height * .17f, 0f, height * .49f);
    }
}
