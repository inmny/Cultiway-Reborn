using Cultiway.Core.Visuals.ActorActions;
using System;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿用跃岩对地块、实际模型和屏障的检查，另确定脚点经过的连续浅水。</summary>
internal static partial class WaveStrideCast
{
    /// <summary>支付前预查干岸、距离、连续浅水和整段阻挡。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选的地图坐标和任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        CanStart(source) && CanTraverse(source, source.current_position, target);

    /// <summary>确认施术者能取得站姿，并且没有正在接管脚点的外力。</summary>
    /// <param name="actor">实际施术者。</param>
    internal static bool CanStart(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor) &&
        !ActorActionControl.IsBusy(actor.id);

    /// <summary>从指定起点检查一段完整渡水。编排预查用计划起点，临开时用真实脚点。</summary>
    /// <param name="actor">实际施术者，供检查体高和阵营。</param>
    /// <param name="from">这一段的干岸起点。</param>
    /// <param name="target">这一段的干岸终点和任务许可。</param>
    private static bool CanTraverse(Actor actor, Vector2 from, in ActiveAbilityTarget target) =>
        target.Object == null && CanTraverse(actor, World.world, from, target.Position, target.WorldScope, AbilityId);

    /// <summary>核对实际使用的阵位、距离、连续浅水和整段阻挡。</summary>
    /// <param name="actor">实际施术者。</param>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="from">干岸起点。</param>
    /// <param name="to">干岸终点。</param>
    /// <param name="scope">可选的任务许可。</param>
    /// <param name="abilityId">核对地块许可用的法术编号。</param>
    internal static bool CanTraverse(Actor actor, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope,
        string abilityId)
    {
        if (map == null || scope?.IsValid() == false) return false;
        float distance = (to - from).magnitude;
        return distance >= MinRange - .0001f && distance <= Range + .0001f &&
            CrossingIsOpen(actor, map, from, to, scope, abilityId);
    }

    /// <summary>滑行中的站姿条件允许本招的微小高度，外来的限制立即中断。</summary>
    /// <param name="actor">本次实际人物。</param>
    internal static bool CanGlide(Actor actor) =>
        !actor.under_forces && !actor.isInAir() && !actor.isInsideSomething() && !actor.is_unconscious &&
        !actor.isImmovable() && !actor.mustAvoidGround() && !actor.stats.hasTag(ActorControlTags.Staggered) &&
        !ConstructedActorImpulse.Owns(actor);

    /// <summary>两端必须能踩上干地，中间必须实际跨入一段连续的浅水。</summary>
    /// <param name="actor">本次实际人物。</param>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="from">干岸起点。</param>
    /// <param name="to">点选的干岸终点。</param>
    /// <param name="scope">可选的任务许可。</param>
    /// <param name="abilityId">核对地块许可用的法术编号。</param>
    internal static bool CrossingIsOpen(Actor actor, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope,
        string abilityId = AbilityId) =>
        Dry(TileAt(map, from)) && Dry(TileAt(map, to)) &&
        PathIsOpen(actor, map, from, to, scope, out var water, abilityId) && water.Leave > water.Enter;

    /// <summary>人物还在水中时，只允许沿畅通的原路退到最后一个干岸脚点。</summary>
    /// <param name="actor">实际施术者。</param>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="from">已经确认的脚点。</param>
    /// <param name="bank">最后一次确认的干岸脚点。</param>
    /// <param name="scope">可选的任务许可。</param>
    /// <param name="abilityId">核对地块许可用的法术编号。</param>
    internal static bool CanReturnToBank(Actor actor, MapBox map, Vector2 from, Vector2 bank,
        ConstructionWorldScope scope, string abilityId = AbilityId) =>
        !Dry(TileAt(map, from)) && Dry(TileAt(map, bank)) &&
        PathIsOpen(actor, map, from, bank, scope, out _, abilityId);

    /// <summary>扫过实际地块，再检查模型和屏障。只碰到格角的水不计入浅水距离。</summary>
    /// <param name="actor">实际人物，供检查体高和阵营。</param>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="from">已经确认的脚点。</param>
    /// <param name="to">要检查的终点。</param>
    /// <param name="scope">可选的任务许可。</param>
    /// <param name="water">浅水在线段上的进入与离开比例。</param>
    /// <param name="abilityId">核对地块许可用的法术编号。</param>
    internal static bool PathIsOpen(Actor actor, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope,
        out (float Enter, float Leave) water, string abilityId = AbilityId)
    {
        water = (1f, 0f);
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1, right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1, top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        Vector2 offset = to - from;
        double firstWater = 1d, lastWater = 0d, waterLength = 0d;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            double enter = 0d, leave = 1d;
            if (!ClipAxis(from.x, offset.x, column, ref enter, ref leave) ||
                !ClipAxis(from.y, offset.y, row, ref enter, ref leave)) continue;

            WorldTile tile = map.GetTile(column, row);
            bool shallow = tile?.Type == TileLibrary.shallow_waters;
            if ((!shallow && !Dry(tile)) || tile?.isOnFire() != false || scope?.Allows(abilityId, tile) == false)
                return false;
            if (!shallow || leave <= enter ||
                offset.x == 0f && column != right || offset.y == 0f && row != top) continue;

            firstWater = Math.Min(firstWater, enter);
            lastWater = Math.Max(lastWater, leave);
            waterLength += leave - enter;
        }

        if (waterLength > 0d && offset != Vector2.zero)
        {
            if (lastWater - firstWater - waterLength > .000001d) return false;
            water = ((float)firstWater, (float)lastWater);
        }

        var terrain = ConstructedAbilityService.BodyTerrain;
        Vector3 start = new(from.x, from.y, terrain?.Sample(from.x, from.y) ?? 0f);
        Vector3 end = new(to.x, to.y, terrain?.Sample(to.x, to.y) ?? 0f);
        float bodyHeight = SpatialActorPose.Height(actor);
        return BodyLocomotion.CanTranslate(start, end, bodyHeight, terrain) &&
            BodyLocomotion.DestinationAllowed?.Invoke(end, bodyHeight) != false &&
            ConstructedAbilityService.GroundMovementAllowed(actor, start, end, bodyHeight);
    }

    /// <summary>更新线段经过该格的比例，边与角都参与挡路检查。</summary>
    /// <param name="start">在这条坐标轴上的起点。</param>
    /// <param name="delta">在这条坐标轴上的位移。</param>
    /// <param name="edge">该格的较小边坐标。</param>
    /// <param name="enter">两轴中较晚的进入比例。</param>
    /// <param name="leave">两轴中较早的离开比例。</param>
    private static bool ClipAxis(double start, double delta, int edge, ref double enter, ref double leave)
    {
        if (delta == 0d) return start >= edge && start <= edge + 1d;
        double near = (edge - start) / delta, far = (edge + 1d - start) / delta;
        enter = Math.Max(enter, Math.Min(near, far));
        leave = Math.Min(leave, Math.Max(near, far));
        return enter <= leave;
    }

    /// <summary>干岸允许站立，排除墙、积水和会伤人的地面。</summary>
    /// <param name="tile">脚下或路径接触的有效地块。</param>
    internal static bool Dry(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } && !tile.isOnFire();

    /// <summary>按原版地图格取脚点所在地块。</summary>
    /// <param name="map">施放所属的地图。</param>
    /// <param name="point">世界坐标中的脚点。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
