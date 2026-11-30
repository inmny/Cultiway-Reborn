using System;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>确认真实出水点、可站的干岸和两者之间的阻挡。</summary>
internal sealed partial class FishLeapCast
{
    /// <summary>点选和支付前，核对脚下的原版浅水、距离与完整路线。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选的脚点和任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target)
    {
        return source != null && CanTraverse(source, source.current_position, target, returning: false);
    }

    /// <summary>从划定的脚点检查单段。回水只允许干岸通往相邻浅水。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="start">本段预定或实际起点。</param>
    /// <param name="target">本段终点及任务许可。</param>
    /// <param name="returning">本段是否是干岸下水。</param>
    internal static bool CanTraverse(Actor source, Vector2 start, in ActiveAbilityTarget target, bool returning)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || !CanMove(source) || source.position_height != 0f ||
            source.move_jump_offset.y != 0f || BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) ||
            target.WorldScope?.IsValid() == false) return false;

        Vector2 end = target.Position;
        float distance = (end - start).sqrMagnitude;
        return distance > 0f && distance <= Range * Range &&
            MatchesFooting(TileAt(map, start), !returning) && MatchesFooting(TileAt(map, end), returning) &&
            CanSupport(source, TileAt(map, start), start) &&
            RouteIsOpen(source, map, start, end, target.WorldScope, towardsWater: returning);
    }

    /// <summary>奇数段由岸回水，偶数段从浅水跃向干岸。段号从零开始。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="start">这一段的起点。</param>
    /// <param name="target">这一段的目标。</param>
    /// <param name="index">这一段在配方里的位置。</param>
    private static bool CanTraversePart(Actor source, Vector2 start, ActiveAbilityTarget target, int index) =>
        CanTraverse(source, start, target, (index & 1) != 0);

    /// <summary>检验此脚点是否属于当前阶段要求的浅水或干岸。</summary>
    /// <param name="tile">脚点地块。</param>
    /// <param name="wet">是否需要浅水。</param>
    internal static bool MatchesFooting(WorldTile tile, bool wet) => wet ? IsShallow(tile) : IsDry(tile);

    /// <summary>只有能自主移动、也能回干地站立的人物可以保持这一动作。</summary>
    /// <param name="actor">实际人物。</param>
    internal static bool CanMove(Actor actor) =>
        actor?.data != null && actor.asset != null && actor.isAlive() && !actor.under_forces &&
        !actor.isInAir() && !actor.isInsideSomething() && !actor.is_unconscious && !actor.isImmovable() &&
        !actor.mustAvoidGround() && !actor.asset.is_boat && !actor.stats.hasTag(ActorControlTags.Staggered) &&
        !ConstructedActorImpulse.Owns(actor);

    /// <summary>先逐格检查，再交给已有的位移、模型及屏障入口。每段只允许按该段的方向越过一次水岸边界。</summary>
    /// <param name="actor">实际人物，供检查体高与阵营。</param>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="from">当前已到达的脚点。</param>
    /// <param name="to">准备前往的脚点。</param>
    /// <param name="scope">可选的任务许可。</param>
    /// <param name="leaving">退回时允许离开刚被封住的当前格。</param>
    /// <param name="towardsWater">本段是否从干岸前往浅水。</param>
    internal static bool RouteIsOpen(Actor actor, MapBox map, Vector2 from, Vector2 to,
        ConstructionWorldScope scope, WorldTile leaving = null, bool towardsWater = false)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1, right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1, top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        Vector2 offset = to - from;
        double firstDestination = 1d, lastOrigin = 0d;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            double enter = 0d, leave = 1d;
            if (!ClipAxis(from.x, offset.x, column, ref enter, ref leave) ||
                !ClipAxis(from.y, offset.y, row, ref enter, ref leave)) continue;

            WorldTile tile = map.GetTile(column, row);
            if (leaving != null && tile == leaving) continue;
            bool shallow = IsShallow(tile);
            if ((!shallow && !IsDry(tile)) || scope?.Allows(AbilityId, tile) == false) return false;
            if (leaving != null || leave <= enter ||
                offset.x == 0f && column != right || offset.y == 0f && row != top) continue;

            if (shallow == towardsWater) firstDestination = Math.Min(firstDestination, enter);
            else lastOrigin = Math.Max(lastOrigin, leave);
        }
        if (lastOrigin > firstDestination) return false;

        var terrain = ConstructedAbilityService.BodyTerrain;
        Vector3 start = new(from.x, from.y, terrain?.Sample(from.x, from.y) ?? 0f);
        Vector3 end = new(to.x, to.y, terrain?.Sample(to.x, to.y) ?? 0f);
        float bodyHeight = SpatialActorPose.Height(actor);
        return BodyLocomotion.CanTranslate(start, end, bodyHeight, terrain) &&
            BodyLocomotion.DestinationAllowed?.Invoke(end, bodyHeight) != false &&
            ConstructedAbilityService.GroundMovementAllowed(actor, start, end, bodyHeight);
    }

    /// <summary>格边和格角也计入阻挡；只碰到边角的水和干地不计入进出水次序。</summary>
    /// <param name="start">线段在这一轴的起始坐标。</param>
    /// <param name="delta">这一轴的位移。</param>
    /// <param name="edge">格子的较小边。</param>
    /// <param name="enter">较晚的入格比例。</param>
    /// <param name="leave">较早的出格比例。</param>
    private static bool ClipAxis(double start, double delta, int edge, ref double enter, ref double leave)
    {
        if (delta == 0d) return start >= edge && start <= edge + 1d;
        double near = (edge - start) / delta, far = (edge + 1d - start) / delta;
        enter = Math.Max(enter, Math.Min(near, far));
        leave = Math.Min(leave, Math.Max(near, far));
        return enter <= leave;
    }

    /// <summary>只认实际露在地图表面的原版浅水。</summary>
    /// <param name="tile">正在检查的地块。</param>
    internal static bool IsShallow(WorldTile tile) => tile?.Type == TileLibrary.shallow_waters && !tile.isOnFire();

    /// <summary>真干地能承住人物，排除墙、山和会伤人的地表。</summary>
    /// <param name="tile">正在检查的地块。</param>
    private static bool IsDry(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } && !tile.isOnFire();

    /// <summary>用原版格坐标读取脚点实际所在的地面。</summary>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="point">实际脚点。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>确认原人物能在脚点站住或回到浅水，实体模型也须留出空间。</summary>
    /// <param name="actor">实际人物。</param>
    /// <param name="tile">该脚点眼下所属的地块。</param>
    /// <param name="point">实际脚点。</param>
    internal static bool CanSupport(Actor actor, WorldTile tile, Vector2 point) =>
        (IsDry(tile) || IsShallow(tile)) && BodyLocomotion.DestinationAllowed?.Invoke(
            new Vector3(point.x, point.y, ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f),
            SpatialActorPose.Height(actor)) != false;
}
