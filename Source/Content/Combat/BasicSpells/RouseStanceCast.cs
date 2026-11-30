using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>给近处友方送一声贴耳轻响，只结束受理时附着的那一次原版昏眩。</summary>
internal static class RouseStanceCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RouseStance", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>统一登记及实录使用的法术编号。</summary>
    internal const string AbilityId = "basic.rouse_stance";

    /// <summary>一次受理的灵力花费及最远点选距离。</summary>
    internal const float Cost = 4f, Range = 3.7f;

    /// <summary>起势、送片、成功收光和提前空收的世界秒数。</summary>
    internal const float GatherTime = .14f, TravelTime = .21f, FoldTime = .36f, EmptyTime = .13f;

    /// <summary>主位触耳后稍顿，再将薄片落在友军前方的地面。</summary>
    internal const float DropStart = .08f, DropEnd = .30f;

    /// <summary>只受理近处接地且此刻仍有原版昏眩的友方。</summary>
    /// <param name="caster">实际准备施放的人物。</param>
    /// <param name="target">共用入口的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && FindStun(receiver) != null;

    /// <summary>检查此刻的敌友、脚下位置和任务许可。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">被点选的友方。</param>
    /// <param name="target">受理时的阵营和允许区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver != caster && OnGround(receiver) &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, receiver.current_tile));

    /// <summary>常规接地人物可用原版身体挂点，交给原版处理特殊运动。</summary>
    /// <param name="receiver">本次准备读取身位的人物。</param>
    private static bool OnGround(Actor receiver) =>
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        receiver.current_tile is { } tile && !tile.Type.liquid && !receiver.isInAir() && !receiver.isFlying() &&
        !receiver.isInsideSomething() && !receiver.is_in_magnet && !receiver.under_forces;

    /// <summary>仿照醒雷只读取尚未结束的原版昏眩条目。</summary>
    /// <param name="receiver">已核对身份的受术者。</param>
    internal static Status FindStun(Actor receiver)
    {
        StatusAsset asset = WorldboxGame.StatusEffects.Stunned;
        return asset != null && receiver.getStatusesDict().TryGetValue(asset.id, out Status active) &&
            active.asset == asset && active.sim_object == receiver && !active.is_finished &&
            active.getRemainingTime() > 0d ? active : null;
    }

    /// <summary>将原版当前整身帧的头部挂点绕脚点旋转，取耳边或肩侧的投影。</summary>
    /// <param name="actor">要读取身位的实际人物。</param>
    /// <param name="level">在脚点到头部之间取点的位置。</param>
    /// <param name="side">靠来路的一侧。</param>
    /// <param name="height">原版人物站立高度。</param>
    internal static Vector3 BodyPoint(Actor actor, float level, float side, float height)
    {
        AnimationFrameData frame = actor.getAnimationFrameData();
        Vector3 head = frame == null ? Vector3.up * (height * .83f) :
            new Vector3(frame.pos_head.x * actor.current_scale.x, frame.pos_head.y * actor.current_scale.y, 0f);
        Vector3 offset = Quaternion.Euler(actor.target_angle) * (head * level);
        Vector2 shake = actor.shake_offset + actor.move_jump_offset;
        return SpatialActorPose.Foot(actor) +
            new Vector3(offset.x + shake.x + side * height * .12f, 0f, offset.y + shake.y);
    }
}
