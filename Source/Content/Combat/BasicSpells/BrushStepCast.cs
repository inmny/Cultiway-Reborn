using Cultiway.Core.Combat;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>扫一片浅风到友方的脚侧，结束受理时的那次原版减速。</summary>
internal static partial class BrushStepCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BrushStep", "skills/purification_wave",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>公共施法表使用的法术编号。</summary>
    internal const string AbilityId = "basic.brush_step";

    /// <summary>受理花费和最远点选距离。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>原版状态库中实际降低走路速度的状态编号。</summary>
    private const string NativeSlowId = "slowness";

    /// <summary>出手、触脚以及成功和空收的世界秒数。</summary>
    internal const float ReleaseTime = .075f, ContactTime = .32f, FinishTime = .28f, EmptyTime = .14f;

    /// <summary>支付前检查受术者确实接地且有有效的原版减速。</summary>
    /// <param name="caster">准备施术的人物。</param>
    /// <param name="target">正式点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && ReadSlowness(receiver) != null;

    /// <summary>检查接地、敌我、当前距离与区域许可。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="receiver">受术者。</param>
    /// <param name="target">本次点选的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver != caster && receiver.data != null && receiver.isAlive() &&
        receiver.current_tile is { } tile && !tile.is_liquid && !receiver.asset.is_boat &&
        receiver.position_height <= 0f && !receiver.isInAir() && !receiver.isInsideSomething() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>读取仍在生效的原版减速，已标记结束或到期的状态不受理。</summary>
    /// <param name="actor">当前受术者。</param>
    internal static Status ReadSlowness(Actor actor) =>
        actor.getStatusesDict().TryGetValue(NativeSlowId, out var slow) && !slow.is_finished &&
        slow.getRemainingTime() > 0 ? slow : null;

    internal static StatusReceipt ClearSlowness(Actor actor, Status expected, long id)
    {
        if (expected == null || expected.id != id || ReadSlowness(actor) != expected) return default;
        return CombatStatusEffects.RemoveVanillaResult(actor, NativeSlowId);
    }
}
