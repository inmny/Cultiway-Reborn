using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>按实际格子的墙高扫过炭块，水只在落点查材质。</summary>
internal static class HoppingCoalContact
{
    /// <summary>供碰撞与画面共用的原版地表高度。</summary>
    /// <param name="point">地面投影的位置。</param>
    internal static float GroundAt(Vector2 point) =>
        ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>判断当前格面能否接住炭块或给敌人落脚。</summary>
    /// <param name="map">本次所在的世界。</param>
    /// <param name="point">炭块或人物的实际脚点。</param>
    /// <param name="scope">允许作用的地图范围。</param>
    /// <param name="ability">地图许可所识别的当前招式编号。</param>
    internal static bool IsDry(MapBox map, Vector2 point, ConstructionWorldScope scope, string ability = HoppingCoalCast.AbilityId) =>
        WallSparkContact.TileAt(map, point) is { Type: { ground: true, liquid: false, lava: false } } tile &&
        !IsWall(tile) && scope?.Allows(ability, tile) != false;

    /// <summary>找到落点附近最近的干地敌人，同距离时先取编号较小的人物。</summary>
    /// <param name="map">本次所在的世界。</param>
    /// <param name="point">已确认的实际落点。</param>
    /// <param name="radius">地面作用半径。</param>
    /// <param name="enemies">施放所属的敌我关系。</param>
    /// <param name="scope">允许作用的地图范围。</param>
    /// <param name="targets">旧阵法中可选的已受伤名单。</param>
    /// <param name="ability">地图许可所识别的当前招式编号。</param>
    internal static Actor ClosestEnemy(MapBox map, Vector3 point, float radius, CombatTargeting.CastEnemies enemies,
        ConstructionWorldScope scope, SpellPatternTargets targets = null, string ability = HoppingCoalCast.AbilityId)
    {
        Actor victim = null;
        float nearest = float.PositiveInfinity;
        foreach (Actor actor in CombatTargeting.EnemiesAround(point, radius, enemies))
        {
            if (targets?.CanAffect(actor.id) == false) continue;
            Vector2 foot = actor.current_position;
            float distance = (foot - (Vector2)point).sqrMagnitude;
            if (distance > nearest || distance == nearest && actor.id >= victim.id ||
                !WallSparkContact.IsGrounded(map, actor) || !IsDry(map, foot, scope, ability) ||
                FirstBlock(map, point, new Vector3(foot.x, foot.y, GroundAt(foot)),
                    0f, scope, out _, out _, out _, out _, ability)) continue;
            victim = actor;
            nearest = distance;
        }
        return victim;
    }

    /// <summary>复用已有的投射物与立体格盒扫掠，只返回最早的挡面。</summary>
    /// <param name="map">当前世界。</param>
    /// <param name="from">本段开始的炭心位置。</param>
    /// <param name="to">本段预计到达的位置。</param>
    /// <param name="radius">炭块半径，地面的短线检查用零。</param>
    /// <param name="scope">允许作用的地图范围。</param>
    /// <param name="fraction">碰到挡面时走过的比例。</param>
    /// <param name="point">实际挡面的位置。</param>
    /// <param name="normal">从挡面向外的方向。</param>
    /// <param name="obstacle">拦住炭块的原版格子。</param>
    /// <param name="ability">地图许可所识别的当前招式编号。</param>
    internal static bool FirstBlock(MapBox map, Vector3 from, Vector3 to, float radius, ConstructionWorldScope scope,
        out float fraction, out Vector3 point, out Vector3 normal, out WorldTile obstacle,
        string ability = HoppingCoalCast.AbilityId)
    {
        var first = new AbilityCapsule(0, from, from, radius, null);
        var last = new AbilityCapsule(0, to, to, radius, null);
        Bounds area = AbilityContactIndex.Swept(first, last);
        Vector3 low = area.min, high = area.max;
        fraction = float.PositiveInfinity;
        point = normal = default;
        obstacle = null;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool allowed = tile != null && scope?.Allows(ability, tile) != false;
            if (allowed && !IsWall(tile)) continue;

            Vector2 cell = new(column + .5f, row + .5f);
            float bottom = low.z - 1f, top = high.z + 1f;
            if (allowed)
            {
                Vector2? heights = tile.top_type?.wall == true ? ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                bottom = heights?.x ?? GroundAt(cell);
                top = heights?.y ?? bottom + Mathf.Max(tile.Type.block_height, tile.top_type?.block_height ?? 0f);
                if (top < low.z || bottom > high.z) continue;
            }

            Vector3 middle = new(cell.x, cell.y, (bottom + top) * .5f);
            var box = new AbilityCapsule(0, middle, middle, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (top - bottom) * .5f));
            if (!AbilityPairSweep.Find(first, last, box, box, out float hit, out _, out Vector3 toward) ||
                hit >= fraction) continue;

            float gap = AbilityBoxContact.Distance(first, last, box, box, hit, out Vector3 axis, out Vector3 surface);
            if (hit == 0f && gap >= -BodySurfaceSweep.Tolerance && Vector3.Dot(to - from, toward) < 0f) continue;
            fraction = hit;
            point = surface;
            normal = axis == surface ? -toward : (axis - surface).normalized;
            obstacle = tile;
        }
        return fraction <= 1f;
    }

    /// <summary>原版实心挡格。只在确认挡路后才使用它的实际高度。</summary>
    /// <param name="tile">要检查的原版格。</param>
    private static bool IsWall(WorldTile tile) =>
        tile.Type is { block: true } or { wall: true } or { mountains: true } ||
        tile.top_type is { block: true } or { wall: true };
}
