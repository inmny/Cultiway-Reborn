using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>低位送出一片风刃，触及点选友方的脚才解除受理时选中的一份束缚。</summary>
/// <param name="order">已通过受理检查的点选请求。</param>
/// <param name="recipient">点选的活友方人物。</param>
/// <param name="binding">受理时已经生效的那份束缚。</param>
/// <param name="helpRetreat">解缚成功后是否提供短时疾行。</param>
/// <param name="appearance">薄叶巨相的外观与生长速度。</param>
internal static class LooseBoughCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LooseBough", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>共用施放表与观察记录使用的能力编号。</summary>
    internal const string AbilityId = "basic.loose_bough";

    /// <summary>一次施放的灵力消耗和点选距离。</summary>
    internal const float Cost = 3f, Range = 4f;

    /// <summary>聚叶、飞行、成功余势和空收的世界秒数。</summary>
    internal const float GatherTime = .13f, TravelTime = .28f, OpenTime = .37f, EmptyTime = .14f;

    /// <summary>刃尖须进入实际脚点附近的这段距离。</summary>
    internal const float FootReach = .12f;

    /// <summary>供共用入口在支付前核对点选对象、关系、射程和有效束缚。</summary>
    /// <param name="source">准备施法的人物。</param>
    /// <param name="target">点选对象以及本次作用区域。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TrySelect(source, target, out _);

    /// <summary>只选取可触及且仍持有有效束缚的人物。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">本次点选请求。</param>
    /// <param name="active">实际选中的束缚。</param>
    internal static bool TrySelect(Actor source, in ActiveAbilityTarget target, out Entity active)
    {
        active = default;
        return target.Object is Actor receiver && CanReach(source, receiver, target) &&
            StatusEffects.Bound != null && CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.Bound, out active);
    }

    /// <summary>检查当前关系、距离和脚下地面是否仍允许低位接触。</summary>
    /// <param name="source">本次施术者。</param>
    /// <param name="receiver">实际受术者。</param>
    /// <param name="target">本次使用的阵营和区域许可。</param>
    internal static bool CanReach(Actor source, Actor receiver, in ActiveAbilityTarget target) =>
        source?.data != null && !source.isRekt() && source.isAlive() &&
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(source, receiver, target.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        !receiver.isInAir() && !receiver.isFlying() && receiver.position_height <= .03f &&
        !receiver.isInsideSomething() && !receiver.isAffectedByLiquid() && receiver.asset?.is_boat == false &&
        receiver.current_tile is { Type: { ground: true, liquid: false, block: false, wall: false } } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    internal static Vector3 LeafAt(Vector3 origin, Vector3 aim, Vector2 forward, float progress)
    {
        float arch = 4f * progress * (1f - progress);
        Vector3 lateral = new(-forward.y, forward.x, 0f);
        return Vector3.Lerp(origin, aim, progress) + (lateral * .24f + Vector3.forward * .17f) * arch;
    }

    /// <summary>通过共享状态入口移除仍在受术者身上的原束缚，并标记回收。</summary>
    internal static int RemoveBinding(Actor recipient, Entity binding)
    {
        if (binding.IsNull || binding.Tags.Has<TagRecycle>() ||
            binding.GetComponent<StatusComponent>().Type != StatusEffects.Bound ||
            binding.TryGetComponent(out AliveTimeLimit limit) && binding.GetComponent<AliveTimer>().value >= limit.value)
            return 0;

        var receiver = recipient.GetExtend();
        foreach (var relation in receiver.E.GetRelations<StatusRelation>())
        {
            if (relation.status != binding) continue;
            receiver.RemoveSharedStatus(binding);
            if (binding.GetIncomingLinks<StatusRelation>().Count == 0)
                ModClass.I.CommandBuffer.AddTag<TagRecycle>(binding.Id);
            return 1;
        }
        return 0;
    }
}
