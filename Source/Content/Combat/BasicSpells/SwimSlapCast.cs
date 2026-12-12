using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从近处浅水翻起一片短浪，只推开点中的游泳敌人。</summary>
/// <param name="order">正式点选、阵营及本次地块许可。</param>
/// <param name="path">原版浅水路线。</param>
/// <param name="origin">短浪实际取水的起点。</param>
/// <param name="forward">从施术者指向点中人物的方向。</param>
/// <param name="reach">短浪前缘能走的最远距离。</param>
/// <param name="returning">主浪触身后回卷，把人物拉向近岸。</param>
/// <param name="appearance">本次水幕的外观增长。</param>
internal static class SwimSlapCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SwimSlap", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>正式登记使用的编号、灵力消耗及最大点选距离。</summary>
    internal const string AbilityId = "basic.swim_slap";
    internal const float Cost = 4f, Range = 3f;

    /// <summary>起浪、推进、短推和收沫按原版世界时间计算。</summary>
    internal const float Gather = .13f, CrestWidth = .34f;
    internal const float Speed = 4.6f, SlideTime = .12f, Fade = .32f;

    /// <summary>浪缘厚度、取水长度、完整推距及可确认位移，单位为格。</summary>
    private const float LipRadius = .065f;
    internal const float Approach = 1.22f, PushDistance = .5f;
    internal const float MinStep = .004f;

    /// <summary>支付前拒绝不在近处浅水游泳的对象和没有取水线的方向。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">点选的对象和任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        TryApproach(source, target, target.AttackKingdom, out _, out _, out _, out _);

    /// <summary>沿点选方向在游泳者身前取一段连通的水，允许从近处干岸施法。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">正式点选和任务许可。</param>
    /// <param name="kingdom">本次使用的攻击阵营。</param>
    /// <param name="route">实际的水面检查。</param>
    /// <param name="start">前缘起点。</param>
    /// <param name="direction">从施术者指向目标的方向。</param>
    /// <param name="length">短浪可以走的距离。</param>
    internal static bool TryApproach(Actor source, in ActiveAbilityTarget order, Kingdom kingdom,
        out SwimSlapPath route, out Vector2 start, out Vector2 direction, out float length)
    {
        route = null;
        start = direction = default;
        length = 0f;
        MapBox map = World.world;
        if (map == null || source?.data == null || order.Object is not Actor target ||
            order.WorldScope?.IsValid() == false || !IsSwimming(target) ||
            !SkillTargetRelationResolver.IsHostile(source, target, kingdom)) return false;

        Vector2 foot = target.current_position, offset = foot - source.current_position;
        float distance = offset.magnitude;
        if (distance < MinStep || distance > Range) return false;

        route = new SwimSlapPath(map, order.WorldScope);
        if (!route.AllowsWater(foot)) return false;
        direction = offset / distance;
        start = route.Limit(foot, foot - direction * Mathf.Min(distance, Approach));
        length = Vector2.Distance(start, foot) + .32f;
        return route.Limit(source.current_position, start, waterOnly: false).Equals(start);
    }

    /// <summary>使用原版的游泳判定，并排除水面上的船、乘客和正在跳起的人物。</summary>
    /// <param name="actor">实际被点中的人物。</param>
    internal static bool IsSwimming(Actor actor) => actor?.data != null && actor.isAlive() &&
        !actor.asset.is_boat && !actor.isInsideSomething() && actor.position_height == 0f &&
        actor.move_jump_offset.y == 0f && actor.isAffectedByLiquid() && SwimSlapPath.IsShallow(actor.current_tile);

    /// <summary>取原版游泳帧的头部高度，水花贴其下方的身体侧缘。</summary>
    /// <param name="actor">仍处于原版游泳姿态的人物。</param>
    internal static float SwimHeight(Actor actor) => Mathf.Clamp(
        (actor.getHeadOffsetPositionForFunRendering().y - actor.cur_transform_position.y) * .42f, .09f, .24f);

    internal static AbilityCapsule Lip(Vector2 at, Vector2 forward, float height, float width = 1f)
    {
        Vector2 centre = at - forward * LipRadius;
        Vector2 side = new Vector2(-forward.y, forward.x) * (CrestWidth * width - LipRadius);
        return new AbilityCapsule(0, new Vector3(centre.x - side.x, centre.y - side.y, height),
            new Vector3(centre.x + side.x, centre.y + side.y, height), LipRadius, null);
    }

    /// <summary>取得游泳人物在水线附近的侧缘。</summary>
    /// <param name="at">该拍的原版人物平面中心。</param>
    /// <param name="height">游泳身位的水线高度。</param>
    /// <param name="radius">从原版人物比例取得的侧缘半径。</param>
    internal static AbilityCapsule Body(Vector2 at, float height, float radius)
    {
        Vector3 centre = new(at.x, at.y, height);
        return new AbilityCapsule(0, centre, centre, radius, null);
    }

    internal static bool CanPush(Actor actor) => !actor.under_forces && !ConstructedActorImpulse.Owns(actor) &&
        !actor.isImmovable() && actor.asset.can_be_moved_by_powers && !ActorActionControl.IsBusy(actor.id);

    internal static float RequestedPush(Actor source, Actor actor) =>
        PushDistance * Mathf.Clamp01(actor.GetExtend().ForceResponseScale(source));
}
