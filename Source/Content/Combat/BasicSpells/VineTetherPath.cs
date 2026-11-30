using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用原有地面通行条件，求这一次拉动实际可以走的短段。</summary>
internal sealed partial class VineTetherCast
{
    /// <summary>先检查整段，受阻时在同一方向上求最后可通行的位置。</summary>
    /// <param name="requested">未遇阻时的拉距。</param>
    private float PullDistance(float requested) => PullDistance(target, Map, pullStart, inward, requested, order.WorldScope);

    internal static float PullDistance(Actor target, MapBox map, Vector2 from, Vector2 inward, float requested,
        ConstructionWorldScope scope)
    {
        if (PathIsOpen(target, map, from, from + inward * requested, scope)) return requested;
        float open = 0f, closed = requested;
        for (int check = 0; check < 7; check++)
        {
            float middle = (open + closed) * .5f;
            if (PathIsOpen(target, map, from, from + inward * middle, scope)) open = middle;
            else closed = middle;
        }
        return Mathf.Max(0f, open - StopGap);
    }

    /// <summary>逐格核对原版地面，再用共用入口核对真实模型和拦人的屏障。</summary>
    /// <param name="to">被拉人物脚下的候选终点。</param>
    private static bool PathIsOpen(Actor target, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            double enter = 0d, leave = 1d;
            if (ClipAxis(from.x, to.x, column, ref enter, ref leave) &&
                ClipAxis(from.y, to.y, row, ref enter, ref leave) && leave > 0d &&
                !TileAllows(map.GetTile(column, row), scope)) return false;
        }

        var terrain = ConstructedAbilityService.BodyTerrain;
        Vector3 start = new(from.x, from.y, terrain?.Sample(from.x, from.y) ?? 0f);
        Vector3 end = new(to.x, to.y, terrain?.Sample(to.x, to.y) ?? 0f);
        float height = SpatialActorPose.Height(target);
        return BodyLocomotion.CanTranslate(start, end, height, terrain) &&
            BodyLocomotion.DestinationAllowed?.Invoke(end, height) != false &&
            ConstructedAbilityService.GroundMovementAllowed(target, start, end, height);
    }

    /// <summary>把线段在一个轴上落进该格的部分并入已有范围，斜碰格角也算。</summary>
    /// <param name="from">本轴起点。</param>
    /// <param name="to">本轴终点。</param>
    /// <param name="cell">该格在本轴上的较小边。</param>
    /// <param name="enter">两轴已知的最晚进入比例。</param>
    /// <param name="leave">两轴已知的最早离开比例。</param>
    private static bool ClipAxis(double from, double to, int cell, ref double enter, ref double leave)
    {
        if (from == to) return from >= cell && from <= cell + 1d;
        double near = (cell - from) / (to - from), far = (cell + 1d - from) / (to - from);
        enter = Math.Max(enter, Math.Min(near, far));
        leave = Math.Min(leave, Math.Max(near, far));
        return enter <= leave;
    }

    /// <summary>只让贴地拉动经过当前可行走且有任务许可的地块。</summary>
    /// <param name="tile">人物脚下或短路线触到的地块。</param>
    /// <param name="scope">本次任务的地块许可，普通施放可以为空。</param>
    private static bool TileAllows(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } &&
        !tile.isOnFire() && scope?.Allows(AbilityId, tile) != false;

    /// <summary>按地图格子边界取得真实脚点。</summary>
    /// <param name="map">本次所属地图。</param>
    /// <param name="point">人物脚下的位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
