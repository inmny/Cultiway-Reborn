using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>岩削擦过点选的山缘，只把原版裸山降成下一档丘地。</summary>
/// <param name="site">受理时确认的原版山格。</param>
/// <param name="scope">发起任务提供的世界许可。</param>
/// <param name="needsHillEdge">本阵位是否必须沿朝向施术者的丘地切入。</param>
/// <param name="appearance">本阵位岩削的外观及生长时长。</param>
internal static class PlaneSlopeCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.PlaneSlope", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术登记和改地许可使用的编号。</summary>
    internal const string AbilityId = "basic.plane_slope";

    /// <summary>灵力代价及从施术者到格心的距离上限。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>出手、触山和触山后收尽的世界秒数。</summary>
    internal const float ReleaseTime = .15f, ContactTime = .36f, SettleTime = .44f;

    /// <summary>支付前确认点选、距离、山格和改地许可。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">正式施放入口收到的点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectTile(source, target) != null;

    /// <summary>按点选格心量距离，保留确切的原版地图格。</summary>
    /// <param name="source">用于量距离的人物。</param>
    /// <param name="target">地图点选及改地许可。</param>
    private static WorldTile SelectTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2Int cell = Vector2Int.FloorToInt(target.Position);
        Vector2 centre = (Vector2)cell + Actor.sprite_offset;
        if ((centre - source.current_position).sqrMagnitude > Range * Range) return null;

        WorldTile tile = World.world?.GetTile(cell.x, cell.y);
        return CanLower(tile, target.WorldScope) ? tile : null;
    }

    /// <summary>原版降地会先解冻或清掉表层。这里只接受一次能把裸山变成丘地的状态。</summary>
    /// <param name="tile">要检查的原版地图格。</param>
    /// <param name="scope">本次任务当前的改地许可。</param>
    internal static bool CanLower(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && tile.main_type == TileLibrary.mountains && tile.Type == TileLibrary.mountains &&
        tile.top_type == null && tile.Type.decrease_to == TileLibrary.hills &&
        !tile.isFrozen() && !tile.hasBuilding() &&
        MapAction.checkTileDamageGaiaCovenant(tile, pDamage: true) &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false && !OccupiedNow(tile);

    /// <summary>原版格内名单定时刷新。直接核对原版人物当前所在格及脚下位置。</summary>
    /// <param name="tile">要确认没人占用的山格。</param>
    private static bool OccupiedNow(WorldTile tile)
    {
        foreach (Actor actor in World.world.units.dict.Values)
        {
            Vector2 point = actor.current_position;
            if ((actor.current_tile == tile ||
                 point.x >= tile.x && point.x < tile.x + 1f && point.y >= tile.y && point.y < tile.y + 1f) &&
                actor.isAlive()) return true;
        }
        return false;
    }

    internal static (Vector2Int Edge, Vector2 Touch, Vector2 Along, Vector2 Outward, Vector2 Direction) ReadFace(
        MapBox map, WorldTile mountain, Vector2 source, bool needsHillEdge)
    {
        Vector2 centre = (Vector2)mountain.pos + Actor.sprite_offset;
        Vector2 towardSource = (source - centre).normalized;
        float best = float.NegativeInfinity;
        Vector2Int edge = default;
        for (int side = 0; side < 4; side++)
        {
            Vector2Int step = side switch
            {
                0 => Vector2Int.down,
                1 => Vector2Int.left,
                2 => Vector2Int.right,
                _ => Vector2Int.up
            };
            WorldTile neighbor = map.GetTile(mountain.x + step.x, mountain.y + step.y);
            float score = Vector2.Dot(towardSource, (Vector2)step);
            if (!needsHillEdge && neighbor != null && neighbor.Type.height_min < mountain.Type.height_min) score += .65f;
            if (score <= best) continue;
            best = score;
            edge = step;
        }

        Vector2 outward = edge;
        Vector2 along = new(-outward.y, outward.x);
        if (Vector2.Dot(along, towardSource) > .02f) along = -along;
        Vector2 direction = (along - outward * .65f).normalized;
        Vector2 contact = centre + outward * .5f + along * .17f;
        return (edge, contact, along, outward, direction);
    }
}
