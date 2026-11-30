using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送出一颗明珠，碰到指定友方修士时为对方补充灵力。</summary>
/// <param name="order">公共入口已校验的目标和本次任务范围。</param>
/// <param name="paymentCost">配方在实际恢复后应支付的灵力，普通施放已预付。</param>
/// <param name="flightFraction">轻珠的飞行时长比例，普通施放使用原有时长。</param>
/// <param name="appearance">只决定画面的规模和成形时间。</param>
internal static class SpiritPearlCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SpiritPearl", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareTarget = (caster, target) => target.isActor() && target.a != caster && SkillTargetRelationResolver.IsFriendly(caster, target),
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>供公共入口和实录使用的法术编号。</summary>
    internal const string AbilityId = "basic.spirit_pearl";

    /// <summary>公共入口使用的固定消耗、选人距离和每颗珠的恢复上限。</summary>
    internal const float Cost = 5f, Range = 5f, Recovery = 3f;

    /// <summary>飞行速度、补正速度、短弧高度和珠体半径。</summary>
    internal const float Speed = 10f, SteeringSpeed = 8f, ArcHeight = .48f, PearlRadius = .27f;
    internal const float BrightAfter = .25f, FadeAfter = .15f;

    /// <summary>供公共入口在支付前确认点选的是射程内、仍缺灵力的另一位友方修士。</summary>
    /// <param name="source">当前施术者。</param>
    /// <param name="request">包含人物、阵营及任务范围的正式目标。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && !source.isRekt() && request.Object is Actor target &&
        CanReach(source, target, source.current_position, request) && HasRoom(target);

    /// <summary>检查受术者、友方关系、脚点距离与当前的空间许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">需要检查的受术者。</param>
    /// <param name="from">选人或离手时的脚点。</param>
    /// <param name="request">本次施放的阵营和任务范围。</param>
    internal static bool CanReach(Actor source, Actor target, Vector2 from, in ActiveAbilityTarget request) =>
        target?.data != null && target != source && !target.isRekt() &&
        SkillTargetRelationResolver.IsFriendly(source, target, request.AttackKingdom) &&
        (target.current_position - from).sqrMagnitude <= Range * Range &&
        request.WorldScope?.IsValid() != false && Allows(World.world, target.current_position, request);

    /// <summary>从资源服务读取上限，判断人物是否具有还可恢复的灵力。</summary>
    /// <param name="target">已经确认有效的受术者。</param>
    private static bool HasRoom(Actor target)
    {
        var actor = target.GetExtend();
        return actor.HasCultisys<Xian>() && actor.GetCultisys<Xian>().wakan < WakanResourceService.ResolveMaximum(actor);
    }

    /// <summary>查实际地面坐标对应的地图格和许可。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">当前受术者脚点或实际触点的地面坐标。</param>
    /// <param name="request">本次施放的任务范围。</param>
    private static bool Allows(MapBox map, Vector2 point, in ActiveAbilityTarget request) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.Allows(AbilityId, tile) != false;
}
