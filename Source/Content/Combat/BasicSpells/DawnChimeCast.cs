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

/// <summary>将一枚声羽送向近处睡着的友人，触及后以原版方式叫醒。</summary>
internal static class DawnChimeCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DawnChime", "skills/purification_wave",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>施放和实录使用的编号。</summary>
    internal const string AbilityId = "basic.dawn_chime";

    /// <summary>一次施放的灵力消耗和最大地面距离。</summary>
    internal const float Cost = 3f, Range = 4f;

    /// <summary>聚风、送达、成功收尾和空收的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .32f, WakeTime = .25f, EmptyTime = .13f;
    /// <summary>巨羽唤醒后的羽拱逐片落下所需的世界秒数。</summary>
    internal const float GrandWakeTime = .66f;

    /// <summary>支付前检查点选的是近处仍在睡眠的活友人。</summary>
    /// <param name="caster">准备施术的人物。</param>
    /// <param name="target">选中的对象、阵营和任务区域。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && ReadSleep(receiver) != null;

    /// <summary>检查两名人物的存活、关系、距离和任务边界。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">本次指定的受术者。</param>
    /// <param name="target">这次施放的阵营和任务区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() && receiver != caster &&
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>从原版状态表读取当前仍生效的睡眠，跳过已结束但尚待移除的条目。</summary>
    /// <param name="receiver">已经通过身份和存活检查的人物。</param>
    internal static Status ReadSleep(Actor receiver) =>
        receiver.getStatusesDict().TryGetValue("sleeping", out Status sleep) &&
        sleep.sim_object == receiver && !sleep.is_finished && sleep.getRemainingTime() > 0d ? sleep : null;

    internal static StatusReceipt Wake(Actor actor, Status sleep)
    {
        actor.stopSleeping();
        bool removed = !actor.getStatusesDict().TryGetValue("sleeping", out Status current) ||
            current == sleep && current.is_finished;
        return removed ? new StatusReceipt(actor, default, "sleeping", 0f, 1) : default;
    }
}
