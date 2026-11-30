using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>跟住点选的敌人，短蓄势后尝试冰封一次，成功时随实际状态显示冰棱。</summary>
/// <param name="order">正式入口给出的点选对象、敌我归属和任务范围。</param>
/// <param name="brittleDuration">主阵位通过冰封后附带的破甲秒数，普通阵位为零。</param>
/// <param name="appearance">阵位自己的冰棱形态及生长时间。</param>
internal static class IceLockCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.IceLock", "skill_modifiers/freeze",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.ice_lock";
    internal const float Cost = 5f, Range = 4.5f;

    /// <summary>蓄势、基础冻结、散霜和碎冰时长，单位为世界秒。</summary>
    internal const float Windup = .18f, FreezeTime = .8f, FadeTime = .10f, ShatterTime = .26f;

    /// <summary>受理和触及都检查同一位敌方人物、距离和任务限制。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">点选人物和本次的任务范围。</param>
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
