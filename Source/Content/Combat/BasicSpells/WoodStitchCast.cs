using System;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把叶丝送到一名受伤友方脚边，在接触时恢复一次实际生命。</summary>
internal static class WoodStitchCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WoodStitch", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.wood_stitch";

    /// <summary>受理时消耗的灵力与两人之间的最大地面距离。</summary>
    internal const float Cost = 4f, Range = 3f;

    /// <summary>缺足生命时，一次可恢复的点数。</summary>
    internal const int Heal = 12;

    /// <summary>起手、送丝、开瓣和余丝分别持续的世界秒数。</summary>
    internal const float Windup = .10f, Travel = .24f, PetalTime = .27f, ScatterTime = .16f;

    /// <summary>巨相的两层大瓣铺开和收拢时需要的额外时间。</summary>
    internal const float GrandPetalSlowdown = 2.25f;

    /// <summary>两处折点在整条叶丝路径上的位置。</summary>
    internal const float FirstBendAt = .31f, SecondBendAt = .64f;

    /// <summary>支付前确认点选了可达、存活且受伤的另一名友方。</summary>
    /// <param name="caster">准备施法的人物。</param>
    /// <param name="target">本次点选的人物、阵营和区域。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        CanReach(caster, target) && !((Actor)target.Object).hasMaxHealth();

    /// <summary>叶丝的目标本身必须是另一名可达的友方；是否受伤由治疗规则决定。</summary>
    internal static bool CanReach(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() && caster.hasHealth() &&
        target.Object is Actor receiver && receiver != caster &&
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        receiver.hasHealth() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>在三段原叶丝路径中读取一个给定进度。</summary>
    internal static Vector3 ReadThread(Vector3 hand, Vector3 firstFold, Vector3 secondFold, Vector3 foot, float progress)
    {
        if (progress < FirstBendAt) return Vector3.Lerp(hand, firstFold, progress / FirstBendAt);
        if (progress < SecondBendAt)
            return Vector3.Lerp(firstFold, secondFold, (progress - FirstBendAt) / (SecondBendAt - FirstBendAt));
        return Vector3.Lerp(secondFold, foot, (progress - SecondBendAt) / (1f - SecondBendAt));
    }
}
