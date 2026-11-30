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

/// <summary>把两片短钢送到指定友方脚边，解除此刻仍有效的破甲。</summary>
internal static partial class MendArmorCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.MendArmor", "element_root/iron",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>正式施放和实录共用的编号。</summary>
    internal const string AbilityId = "basic.mend_armor";

    /// <summary>消耗的灵力和允许点选的最远格数。</summary>
    internal const float Cost = 3f, Range = 3f;

    /// <summary>起片、送出、合缝后收势和空收各用的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .24f, FinishTime = .29f, EmptyTime = .16f;

    /// <summary>在支付前确认点选的是可达且仍有有效破甲的友方。</summary>
    /// <param name="caster">准备施法的人物。</param>
    /// <param name="target">点选的对象、阵营与作用区域。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && StatusEffects.ArmorBreak != null &&
        CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.ArmorBreak, out _);

    /// <summary>受理和抵达时使用同一套敌我、距离和任务区域约束。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="receiver">指定的受术者。</param>
    /// <param name="target">本次施放的阵营和区域约束。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        receiver?.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    internal static int ClearArmorBreak(Actor actor)
    {
        int removed = 0;
        while (CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.ArmorBreak, out var status) &&
               CombatStatusEffects.DetachSharedStatus(actor, status)) removed++;
        return removed;
    }
}
