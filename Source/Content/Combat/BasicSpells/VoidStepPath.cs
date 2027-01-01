using Cultiway.Core.Visuals.ActorActions;
using System;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>受理和实际换位使用同一条地面路线与现有身体阻挡规则。</summary>
internal static partial class VoidStepCast
{
    /// <summary>支付前核对站姿、点选距离、两个不同的地块及完整地面路线。</summary>
    /// <param name="source">实际施术的人物。</param>
    /// <param name="target">点选位置和可选的任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        source != null && CanTraverse(source, source.current_position, target);

    /// <summary>按给定起点检查点选距离、起落地块和整段路线。</summary>
    /// <param name="source">实际施术的人物。</param>
    /// <param name="from">这一段的出发脚点。</param>
    /// <param name="target">点选位置和可选的任务许可。</param>
    internal static bool CanTraverse(Actor source, Vector2 from, in ActiveAbilityTarget target, string ability = AbilityId)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || !CanStand(source) ||
            ActorActionControl.IsBusy(source.id) || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 end = target.Position;
        return (end - from).sqrMagnitude <= Range * Range && TileAt(map, from) != TileAt(map, end) &&
               RouteIsOpen(source, map, from, end, target.WorldScope, ability);
    }

    /// <summary>沿用短跳和步法的站稳要求，外部受力、高度和硬直仍归原控制。</summary>
    /// <param name="actor">需要核对的原版人物。</param>
    internal static bool CanStand(Actor actor) => CanRelocate(actor,false);

    /// <summary>无落差的自然悬浮可以整体挪移。主动飞行、被抓起和正在承力仍不允许换位。</summary>
    internal static bool CanRelocate(Actor actor,bool allowHover) =>
        actor?.data != null && actor.asset != null && actor.isAlive() && actor.position_height == 0f &&
        !actor.under_forces && (!actor.isInAir() || allowHover && actor.isHovering() &&
        !actor.isFlying() && !actor.isInMagnet()) && !actor.isInsideSomething() && !actor.is_unconscious &&
        !actor.isImmovable() && !actor.mustAvoidGround() && !actor.asset.is_boat &&
        !actor.stats.hasTag(ActorControlTags.Staggered) && !ConstructedActorImpulse.Owns(actor);

    /// <summary>按原版平面坐标取脚点所属的地块。</summary>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="point">实际或选定的脚点。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>检查线段触及的每一格，再交给共同身体、模型和地面屏障检查。</summary>
    /// <param name="actor">实际经过路线的人物。</param>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="from">实际起点。</param>
    /// <param name="to">点选的落点。</param>
    /// <param name="scope">可选的任务许可。</param>
    internal static bool RouteIsOpen(Actor actor, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope,
        string ability = AbilityId)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            double enter = 0d, leave = 1d;
            if (!OverlapsAxis(from.x, to.x, column, ref enter, ref leave) ||
                !OverlapsAxis(from.y, to.y, row, ref enter, ref leave))
                continue;

            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is not { ground: true, block: false, wall: false, mountains: false, liquid: false,
                    lava: false, damage_units: false, walk_multiplier: > 0f } ||
                tile.main_type == TileLibrary.pit_deep_ocean || tile.main_type == TileLibrary.pit_close_ocean ||
                tile.isOnFire() || scope?.Allows(ability, tile) == false)
                return false;
        }

        var terrain = CombatTerrain.BodyTerrain;
        Vector3 start = new(from.x, from.y, terrain?.Sample(from.x, from.y) ?? 0f);
        Vector3 end = new(to.x, to.y, terrain?.Sample(to.x, to.y) ?? 0f);
        float height = SpatialActorPose.Height(actor);
        return BodyLocomotion.CanTranslate(start, end, height, terrain) &&
               BodyLocomotion.DestinationAllowed?.Invoke(end, height) != false &&
               ActionSimulation.GroundMovementAllowed(actor, start, end, height);
    }

    /// <summary>按两轴共同的时间区间判断线段碰格，格角和贴边处也计入阻挡。</summary>
    /// <param name="from">起点在这一轴上的坐标。</param>
    /// <param name="to">终点在这一轴上的坐标。</param>
    /// <param name="edge">地块在这一轴上的较小边。</param>
    /// <param name="enter">进入已查各边界的最晚时点。</param>
    /// <param name="leave">离开已查各边界的最早时点。</param>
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
