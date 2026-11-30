using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>汲影触及一个敌人后，等实际扣血确认，再把一团残影送回施术者。</summary>
/// <param name="order">正式入口传来的点选人物和任务范围。</param>
/// <param name="appearance">巨相折影的生长尺寸与时间。</param>
internal static class ShadowSiphonCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ShadowSiphon", "element_root/neg",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>供基础法术栏和实录共用的编号。</summary>
    internal const string AbilityId = "basic.shadow_siphon";

    /// <summary>固定灵力消耗和最大点选距离。</summary>
    internal const float Cost = 5f, Range = 3.8f;

    /// <summary>基础阴伤与单次回血上限。</summary>
    internal const float BaseDamage = 10f;
    internal const int MaxRestore = 6;

    /// <summary>聚影、送影、触点凝结和最后收影的时间，单位为世界秒。</summary>
    internal const float GatherTime = .14f, ReachTime = .13f, CondenseTime = .05f, FadeTime = .16f;

    /// <summary>检查点选对象的敌我、活跃状态、射程及脚下格子的许可。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">点选人物和任务限制。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        request.Object is Actor { data: not null } receiver &&
        SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        request.WorldScope?.IsValid() != false && Allows(World.world, receiver.current_position, request);

    /// <summary>检查真正发生作用的地图格。</summary>
    /// <param name="map">施放所属世界。</param>
    /// <param name="point">目标脚点、触点或回血位置。</param>
    /// <param name="request">正式入口交来的任务限制。</param>
    private static bool Allows(MapBox map, Vector2 point, in ActiveAbilityTarget request) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.Allows(AbilityId, tile) != false;

    internal static Vector3 LaunchPoint(Actor actor, Vector2 axis, float distance) =>
        SpatialActorPose.Foot(actor) + Vector3.forward * .08f + (Vector3)(axis * Mathf.Min(.27f, distance * .25f));

    internal static Vector3 TouchPoint(Actor actor, Vector2 axis, float distance)
    {
        float height = SpatialActorPose.Height(actor);
        return SpatialActorPose.Foot(actor) + Vector3.forward * (height * .30f) -
            (Vector3)(axis * Mathf.Min(height * .24f, distance * .25f));
    }

    internal static Vector3 ReturnPoint(Actor actor) =>
        SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .32f);

    internal static Vector3 ReturnPath(Vector3 start, Vector3 end, Vector2 axis, float progress)
    {
        float travel = progress * (.38f + .62f * progress);
        Vector2 across = new(-axis.y, axis.x);
        return Vector3.Lerp(start, end, travel) + ((Vector3)across * .18f + Vector3.forward * .17f) *
            (4f * travel * (1f - travel));
    }
}
