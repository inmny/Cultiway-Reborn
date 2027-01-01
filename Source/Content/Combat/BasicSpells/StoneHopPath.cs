using Cultiway.Core.Visuals.ActorActions;
using System;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>受理与实际飞行使用同一套地块、模型和动态屏障检查。</summary>
internal static partial class StoneHopCast
{
    /// <summary>供共用施放入口在支付前检查站姿、点选距离与整段路线。</summary>
    /// <param name="source">要离地的原版人物。</param>
    /// <param name="target">点选的地图坐标与任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        source != null && CanTraverse(source, source.current_position, target,Range,false,AbilityId);

    /// <summary>腾越可以途经水面，仍需从实地起步、在实地落脚。授权按这次出手的原术核对。</summary>
    internal static bool CanCross(Actor source,in ActiveAbilityTarget target,float reach,string permission) =>
        source!=null && CanTraverse(source,source.current_position,target,reach,true,permission);

    /// <summary>从给定脚点核对整段跳跃；路线预查可使用前一段计划的落点。</summary>
    /// <param name="source">要离地的原版人物。</param>
    /// <param name="from">这一段的起跳脚点。</param>
    /// <param name="target">点选的地图坐标与任务许可。</param>
    private static bool CanTraverse(Actor source, Vector2 from, in ActiveAbilityTarget target,
        float reach,bool water,string permission)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || !CanHop(source) || source.position_height != 0f ||
            ActorActionControl.IsBusy(source.id) || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 end = target.Position;
        float distance = (end - from).sqrMagnitude;
        return distance >= MinRange * MinRange && distance <= reach * reach &&
            (!water || TileAllows(TileAt(map,from),target.WorldScope,permission) &&
                LandingAllowed(source,map,end,target.WorldScope,permission)) &&
            RouteIsOpen(source, map, from, end, target.WorldScope, water, permission);
    }

    /// <summary>能自行起脚的人物在空中同样需要保持自由，离地高度由施放单独核验。</summary>
    /// <param name="actor">实际施术者。</param>
    internal static bool CanHop(Actor actor) =>
        actor?.data != null && actor.asset != null && actor.isAlive() && !actor.under_forces &&
        !actor.isInAir() && !actor.isInsideSomething() && !actor.is_unconscious && !actor.isImmovable() &&
        !actor.mustAvoidGround() && !actor.asset.is_boat && !actor.stats.hasTag(ActorControlTags.Staggered) &&
        !ConstructedActorImpulse.Owns(actor);

    /// <summary>先查扫过的每个地块，再沿地面检查模型和拦人屏障。</summary>
    /// <param name="actor">真实人物，供检查体高与阵营。</param>
    /// <param name="map">本次所属地图。</param>
    /// <param name="from">已经确认的脚点。</param>
    /// <param name="to">本小段或点选的终点。</param>
    /// <param name="scope">任务允许经过的地块，普通手动点选可以为空。</param>
    internal static bool RouteIsOpen(Actor actor, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope,
        bool water=false,string permission=AbilityId)
    {
        int left = Mathf.FloorToInt(Mathf.Min(from.x, to.x));
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = Mathf.FloorToInt(Mathf.Min(from.y, to.y));
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        Vector2 delta = to - from;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            double enter = 0d, leave = 1d;
            if (ClipAxis(from.x, delta.x, column, ref enter, ref leave) &&
                ClipAxis(from.y, delta.y, row, ref enter, ref leave) &&
                !TileAllows(map.GetTile(column, row), scope, permission,water))
                return false;
        }

        var terrain = CombatTerrain.BodyTerrain;
        Vector3 start = new(from.x, from.y, terrain?.Sample(from.x, from.y) ?? 0f);
        Vector3 end = new(to.x, to.y, terrain?.Sample(to.x, to.y) ?? 0f);
        float bodyHeight = SpatialActorPose.Height(actor);
        return BodyLocomotion.CanTranslate(start, end, bodyHeight, terrain) &&
            BodyLocomotion.DestinationAllowed?.Invoke(end, bodyHeight) != false &&
            ActionSimulation.GroundMovementAllowed(actor, start, end, bodyHeight);
    }

    /// <summary>斜穿格角时两侧地块也参与检查，防止从两个障碍的缝中穿过。</summary>
    /// <param name="start">这一轴的起点。</param>
    /// <param name="delta">这一轴的位移。</param>
    /// <param name="cell">地块在这一轴的较小边。</param>
    /// <param name="enter">进入地块两轴范围的最晚比例。</param>
    /// <param name="leave">离开地块两轴范围的最早比例。</param>
    private static bool ClipAxis(double start, double delta, int cell, ref double enter, ref double leave)
    {
        if (delta == 0d) return start >= cell && start <= cell + 1d;
        double near = (cell - start) / delta, far = (cell + 1d - start) / delta;
        enter = Math.Max(enter, Math.Min(near, far));
        leave = Math.Min(leave, Math.Max(near, far));
        return enter <= leave;
    }

    /// <summary>只许经过可走的平地，并遵守本次任务的地块许可。</summary>
    /// <param name="tile">线段触及的地块。</param>
    /// <param name="scope">可选的任务许可。</param>
    private static bool TileAllows(WorldTile tile, ConstructionWorldScope scope,string permission,bool water=false) =>
        tile?.Type is {block:false,wall:false,mountains:false,lava:false,damage_units:false} ground &&
        (ground is {ground:true,liquid:false,walk_multiplier:>0f} || water && ground.liquid) &&
        !tile.isOnFire() && scope?.Allows(permission,tile)!=false;

    /// <summary>按原版地图坐标取出人物脚下的地块。</summary>
    /// <param name="map">本次所属地图。</param>
    /// <param name="point">人物脚点的地图坐标。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>确认这一个地面位置仍容得下原人物。</summary>
    /// <param name="actor">实际要落下的人物。</param>
    /// <param name="map">本次所属地图。</param>
    /// <param name="point">实际要落地的点。</param>
    /// <param name="scope">可选的任务许可。</param>
    internal static bool LandingAllowed(Actor actor, MapBox map, Vector2 point, ConstructionWorldScope scope,
        string permission=AbilityId) =>
        TileAllows(TileAt(map, point), scope,permission) && BodyLocomotion.DestinationAllowed?.Invoke(
            new Vector3(point.x, point.y, CombatTerrain.BodyTerrain?.Sample(point.x, point.y) ?? 0f),
            SpatialActorPose.Height(actor)) != false;
}
