using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选敌人的原脚位横插木框，只在合拢时尝试束缚该敌人。</summary>
/// <param name="order">点选对象、敌我归属和本次施放的地块许可。</param>
/// <param name="widthScale">沿地图东西方向的拉长比例，南北方向按反比收窄。</param>
/// <param name="appearance">木笼枝冠的放大及生长速度。</param>
/// <param name="primary">是否为带宽冠的主位。</param>
internal static class BoughCageCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BoughCage", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>基础法术登记编号、灵力费用和选人距离。</summary>
    internal const string AbilityId = "basic.bough_cage";
    internal const float Cost = 4f, Range = 4f;

    /// <summary>原锁区在世界横向和纵向的半宽，提示与命中共用。</summary>
    internal const float HalfWidth = .68f, HalfDepth = .43f;

    /// <summary>开始插枝、完全合拢、束缚和撤枝的世界秒数。</summary>
    internal const float SlideAt = .12f, CloseAt = .32f, HoldFor = .90f, OpenFor = .22f;

    /// <summary>只接收射程内、脚踩实地且在任务许可内的敌方人物。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">正式入口提供的点选对象和范围许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        World.world is { } map && source?.data != null && request.Object is Actor receiver &&
        IsGrounded(map, receiver) && SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        (request.WorldScope is not { } scope || scope.IsValid() &&
            scope.Allows(AbilityId, TileAt(map, receiver.current_position)));

    internal static bool Holding(Actor target, Entity bound)
    {
        if (bound.IsNull || bound.Tags.Has<TagRecycle>() || target?.data == null || !target.isAlive() ||
            bound.GetComponent<AliveTimer>().value >= bound.GetComponent<AliveTimeLimit>().value) return false;

        foreach (var relation in target.GetExtend().E.GetRelations<StatusRelation>())
            if (relation.status == bound) return true;
        return false;
    }

    internal static bool IsBlocked(MapBox map, Actor caster, in ActiveAbilityTarget order, Vector2 from, Vector2 to)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        var before = new AbilityCapsule(0, from, from, 0f, null);
        var after = new AbilityCapsule(0, to, to, 0f, null);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false, mountains: false } &&
                tile.top_type is not ({ wall: true } or { block: true }) &&
                order.WorldScope?.Allows(AbilityId, tile) != false) continue;

            Vector3 center = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, center, center, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.Find(before, after, cell, cell, out _, out _, out _)) return true;
        }

        return ConstructedAbilityService.TryClipSweepRay(from, to, order.AttackKingdom ?? caster.kingdom,
            caster.id, out _);
    }

    /// <summary>只选取站在实地上的人物，并避开已经回收的对象。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="actor">准备选取或接触的人物。</param>
    private static bool IsGrounded(MapBox map, Actor actor) =>
        actor.data != null && !actor.isRekt() && actor.isAlive() && actor.asset?.is_boat == false &&
        !actor.isInAir() && !actor.isFlying() && actor.position_height <= .001f &&
        !actor.isInsideSomething() && !actor.isAffectedByLiquid() &&
        TileAt(map, actor.current_position)?.Type is { ground: true, liquid: false, block: false, wall: false };

    /// <summary>取得实际脚位所在地图格。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="point">世界平面坐标。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
