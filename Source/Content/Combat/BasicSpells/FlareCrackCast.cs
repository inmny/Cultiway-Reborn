using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处干地翻开一条横向火缝，只在翻到峰值时结算一次。</summary>
/// <param name="order">本次点选的地块许可和伤害倍率。</param>
/// <param name="scale">裂口实际长度和宽度的倍率。</param>
/// <param name="appearance">高焰的增长倍率和时间。</param>
/// <param name="targets">整阵选择单次作用时共用的目标名单。</param>
/// <param name="selected">选敌词条实际锁定的人物编号，普通地点术为零。</param>
internal static class FlareCrackCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlareCrack", "element_root/fire",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>基础法术登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.flare_crack";
    internal const float Cost = 5f, Range = 4.5f;

    /// <summary>暗缝、翻开和收拢各自所需的世界秒数。</summary>
    internal const float WarningTime = .24f, RiseTime = .08f, CloseTime = .18f;

    /// <summary>交给普通减伤和护盾处理的基础火伤。</summary>
    internal const float BaseDamage = 14f;

    /// <summary>支付之前检查点选距离、干地和地块许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次点选。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        source != null && target.Object == null && target.WorldScope?.IsValid() != false &&
        CanPlace(source, target.Position, target);

    /// <summary>判断实际点选位置是否可用。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">实际落点。</param>
    /// <param name="target">本次点选的许可。</param>
    private static bool CanPlace(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        FlareCrackBand.IsDry(World.world, point, target.WorldScope);

    /// <summary>贴地的火唇只遮断实际在干地上的人物。</summary>
    internal static bool Grounded(Actor actor) => !actor.isInAir() && SpatialActorPose.Foot(actor).z <= .0001f &&
        !actor.asset.is_boat && !actor.isAffectedByLiquid();
}
