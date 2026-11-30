using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>贴低送风，到友方的实际脚边只解除仍然生效的减速。</summary>
internal static partial class LoosenWindCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LoosenWind", "skills/purification_wave",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>公共施放表和实录使用的编号。</summary>
    internal const string AbilityId = "basic.loosen_wind";

    /// <summary>一次受理消耗的灵力与可选目标的最大地面距离。</summary>
    internal const float Cost = 3f, Range = 3.25f;

    /// <summary>起风、飞行、解缓收势与空收各用的世界秒数。</summary>
    internal const float GatherTime = .10f, TravelTime = .24f, LoosenTime = .43f, EmptyTime = .13f,
        GrandRecovery = .86f;

    /// <summary>支付前确认点选了可达且仍在受减速的友方。</summary>
    /// <param name="caster">准备施法的人物。</param>
    /// <param name="target">点选的对象、阵营和作用区域。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && StatusEffects.Slow != null &&
        CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.Slow, out _);

    /// <summary>按当前阵营、地面距离和任务边界确认能否触到指定人物。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">本次指定的人物。</param>
    /// <param name="target">本次使用的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    internal static float FootScale(Actor actor) => Mathf.Clamp(SpatialActorPose.Height(actor) * .70f, .68f, 1.10f);

    internal static int RemoveSlow(Actor actor)
    {
        var receiver = actor.GetExtend();
        int count = 0;
        while (CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Slow, out var slow))
        {
            receiver.RemoveSharedStatus(slow);
            ModClass.I.CommandBuffer.AddTag<TagRecycle>(slow.Id);
            count++;
        }
        return count;
    }
}
