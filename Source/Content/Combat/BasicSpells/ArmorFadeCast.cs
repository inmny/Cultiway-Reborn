using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从被选中的敌人脚边折起薄影，只在真实接触时施加一次破甲。</summary>
/// <param name="order">正式入口传来的点选人物和任务边界。</param>
internal static class ArmorFadeCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ArmorFade", "stats/IronArmor",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.armor_fade";
    internal const float Cost = 5f, Range = 5f;

    /// <summary>起折、触及、基础状态时长和收影时长，单位为世界秒。</summary>
    internal const float LiftAt = .07f, ContactAt = .22f, Duration = 1f, RetractTime = .14f;

    /// <summary>受理和触及时采用同一套敌我、射程与任务范围检查。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">指定人物与本次任务范围。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request)
    {
        if (request.Object is not Actor { data: not null } receiver ||
            !SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) ||
            !((receiver.current_position - source.current_position).sqrMagnitude <= Range * Range))
            return false;

        Vector2 point = receiver.current_position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && (request.WorldScope is not { } scope ||
            scope.IsValid() && scope.Allows(AbilityId, tile));
    }
}
