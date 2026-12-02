using Cultiway.Core.Visuals.ActorActions;
using System;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;
using SkillManager = Cultiway.Core.Skills.SkillRuntime;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>选点与实际掠行共用同一条直线路径的地面限制。</summary>
internal static partial class WindStepCast
{
    /// <summary>在受理和支付前检查地面目标、站姿、距离和完整路径。</summary>
    /// <param name="source">将要迈步的原人物。</param>
    /// <param name="target">正式点选传入的地面坐标及任务许可。</param>
    /// <param name="abilityId">正式登记的法术编号，供任务核对地块许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target, string abilityId)
        => source != null && CanTraverse(source, source.current_position, target, abilityId);

    /// <summary>编排时从上一段的预定终点检查下一段，执行时仍从人物的真实脚下核对。</summary>
    internal static bool CanTraverse(Actor source, Vector2 start, in ActiveAbilityTarget target, string abilityId)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || !CanStand(source) ||
            ActorActionControl.IsBusy(source.id) || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 end = target.Position;
        float distance = (end - start).sqrMagnitude;
        return distance > 0f && distance <= Range * Range &&
            PathIsOpen(source, map, start, end, target.WorldScope, abilityId);
    }

    /// <summary>只由正常站在地上的人物主动迈步；外部受力或离地会交还控制。</summary>
    /// <param name="actor">需要检查的原人物。</param>
    private static bool CanStand(Actor actor) =>
        actor?.data != null && actor.isAlive() && !actor.under_forces && !actor.isInAir() &&
        actor.position_height == 0f && !actor.is_inside_building && !actor.is_inside_boat &&
        !actor.is_unconscious && !actor.isImmovable() && !actor.stats.hasTag(ActorControlTags.Staggered) &&
        !actor.mustAvoidGround() && !actor.asset.is_boat;

    /// <summary>检查线段碰到的每一格，包括斜穿格角时两侧的地块，然后检查实际屏障。</summary>
    /// <param name="source">本次实际移动的人物。</param>
    /// <param name="map">本次施放所属的地图。</param>
    /// <param name="from">已经确认的实际起点。</param>
    /// <param name="to">本次想要抵达的位置。</param>
    /// <param name="scope">本次任务的地块许可，手动点选可以为空。</param>
    /// <param name="abilityId">正式法术编号。</param>
    private static bool PathIsOpen(Actor source, MapBox map, Vector2 from, Vector2 to,
        ConstructionWorldScope scope, string abilityId)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1;
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            double enter = 0d, leave = 1d;
            if (!OverlapsAxis(from.x, to.x, column, ref enter, ref leave) ||
                !OverlapsAxis(from.y, to.y, row, ref enter, ref leave))
                continue;

            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is not { ground: true, block: false, wall: false, liquid: false, lava: false, damage_units: false } type ||
                type.walk_multiplier <= 0f || tile.isOnFire() || scope?.Allows(abilityId, tile) == false)
                return false;
        }

        if (BodyLocomotion.ObstacleAllowed is { } allows)
        {
            Vector3 start = from, end = to;
            start.z = ConstructedAbilityService.NativeBodyGround(start);
            end.z = ConstructedAbilityService.NativeBodyGround(end);
            if (!allows(start, end, SpatialActorPose.Height(source))) return false;
        }

        var barriers = SkillManager.Barriers;
        return barriers?.HasGroundBarriers != true || barriers.RestrictGroundActor(source, from, to).Equals(to);
    }

    /// <summary>把线段在这一轴上落入格子的时间并入已知区间，边与角也计入。</summary>
    /// <param name="from">起点在这一轴上的坐标。</param>
    /// <param name="to">终点在这一轴上的坐标。</param>
    /// <param name="edge">地块在这一轴上的较小边坐标。</param>
    /// <param name="enter">线段进入各已查边界的最晚时间。</param>
    /// <param name="leave">线段离开各已查边界的最早时间。</param>
    private static bool OverlapsAxis(double from, double to, int edge, ref double enter, ref double leave)
    {
        if (from == to) return from >= edge && from <= edge + 1d;
        double first = (edge - from) / (to - from);
        double second = (edge + 1d - from) / (to - from);
        enter = Math.Max(enter, Math.Min(first, second));
        leave = Math.Min(leave, Math.Max(first, second));
        return enter <= leave;
    }
}
