using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从身前卷起水带，只用鞭梢打一次指定的敌人。</summary>
internal static class WaterLashCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WaterLash", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术编号、灵力费用、最远脚距及减伤前的水伤。</summary>
    internal const string AbilityId = "basic.water_lash";
    internal const float Cost = 4f, Range = 2.9f, BaseDamage = 18f;

    /// <summary>收带、甩鞭、收梢和水珠消失的世界秒数。</summary>
    internal const float Windup = .16f, Swing = .18f, Recoil = .16f, Fade = .28f;

    /// <summary>墙和高度留到挥鞭时判断，让受理后的空挥也能正常收势。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">指定敌人和可选任务边界。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order) =>
        source?.isAlive() == true && order.Object?.isActor() == true &&
        SkillTargetRelationResolver.IsHostile(source, order.Object, order.AttackKingdom) &&
        InReach(source, order.Object.a, order.WorldScope);

    /// <summary>取原版脚位和体型构成的三维身体边界。</summary>
    /// <param name="target">本次原选敌。</param>
    internal static AbilityCapsule BodyOf(Actor target) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(target), SpatialActorPose.Height(target), Vector3.zero);

    /// <summary>双方脚距要在受理范围内，指定敌人脚下也要落在任务许可内。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">原选敌。</param>
    /// <param name="scope">可选的任务边界。</param>
    private static bool InReach(Actor source, Actor target, ConstructionWorldScope scope) =>
        (target.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        target.current_tile != null && (scope == null || scope.IsValid() && scope.Allows(AbilityId, target.current_tile));
}
