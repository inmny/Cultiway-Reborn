using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将一条暖火压到指定友方的胸肩，摘下受理时确认的一份虚弱。</summary>
internal static partial class UnbindVigorCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.UnbindVigor", "element_root/fire",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>基础法术登记和实录共用的编号。</summary>
    internal const string AbilityId = "basic.unbind_vigor";

    /// <summary>灵力消耗和以地块计的点选上限。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>聚片、送片、贴压、折开和空收的世界秒数。</summary>
    internal const float GatherTime = .10f, TravelTime = .19f, PressTime = .11f, PeelTime = .32f, EmptyTime = .14f;

    /// <summary>仅受理三点六格内确实虚弱的另一名活友方。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">共用入口取得的目标。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) &&
        CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.Weaken, out _);

    /// <summary>核对敌我、距离及原世界范围许可。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">受术者。</param>
    /// <param name="target">点选时采用的阵营和区域许可。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver != caster && receiver.data != null &&
        !receiver.isRekt() && receiver.isAlive() && receiver.current_tile is { } tile &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>只查原链接；状态自然到期、被替换或从头计时后立即空收。</summary>
    internal sealed class HeldWeakness(Entity entity)
    {
        private readonly StatusComponent original = entity.GetComponent<StatusComponent>();
        private readonly float duration = entity.GetComponent<AliveTimeLimit>().value;
        private float lastAge = entity.GetComponent<AliveTimer>().value;

        internal bool StillActive(Actor actor)
        {
            if (entity.IsNull || entity.Tags.Has<TagRecycle>() ||
                !actor.GetExtend().E.TryGetRelation<StatusRelation, Entity>(entity, out _)) return false;
            StatusComponent current = entity.GetComponent<StatusComponent>();
            float age = entity.GetComponent<AliveTimer>().value;
            if (current.Type != StatusEffects.Weaken || current.Source != original.Source ||
                current.SourceActorId != original.SourceActorId ||
                entity.GetComponent<AliveTimeLimit>().value != duration || age < lastAge || age >= duration) return false;
            lastAge = age;
            return true;
        }

        internal bool Clear(Actor actor) => StillActive(actor) && CombatStatusEffects.DetachSharedStatus(actor, entity);
    }

    internal readonly struct StripPose(Vector3 foot, Vector3 chest, Vector3 shoulder, Vector2 outward,
        float height, float side)
    {
        internal readonly Vector3 Foot = foot, Chest = chest, Shoulder = shoulder;
        internal readonly Vector2 Outward = outward;
        internal readonly float Height = height, Side = side;
    }

    internal static StripPose ReadPose(Actor recipient, Vector2 incoming, float side = 0f)
    {
        float bodyHeight = SpatialActorPose.Height(recipient);
        AnimationFrameData frame = recipient.getAnimationFrameData();
        Vector2 head = frame?.show_head == true ? (Vector2)recipient.current_scale * frame.pos_head :
            Vector2.up * (bodyHeight * .83f);
        if (recipient.flip) head.x = -head.x;
        Quaternion turn = Quaternion.Euler(0f, 0f, recipient.current_rotation.z);
        Vector2 across = turn * Vector3.right;
        if (side == 0f) side = Vector2.Dot(across, incoming) > 0f ? -1f : 1f;
        Vector2 outward = across * side;
        Vector2 center = turn * (head * .57f);
        Vector2 high = (Vector2)(turn * (head * .78f)) + outward * (bodyHeight * .22f);
        Vector2 motion = recipient.shake_offset + recipient.move_jump_offset;
        Vector3 foot = SpatialActorPose.Foot(recipient) + new Vector3(motion.x, 0f, motion.y);
        return new StripPose(foot, foot + new Vector3(center.x, 0f, center.y),
            foot + new Vector3(high.x, 0f, high.y), outward, bodyHeight, side);
    }

    internal static Vector3 ReadHand(Actor actor, Vector2 incoming, float reach) =>
        SpatialActorPose.Hand(actor, incoming, Mathf.Min(SpatialActorPose.Height(actor) * .26f, reach * .4f));

    internal static Vector3 StripPoint(Vector3 start, Vector3 chest, float travel) =>
        Vector3.Lerp(start, chest, PixelMotion.EaseOut(travel)) + Vector3.forward * (.62f * travel * (1f - travel));
}
