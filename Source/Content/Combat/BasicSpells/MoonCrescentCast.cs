using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处地面压出一道固定的暗月弯，只在合亮时伤到弯带内的敌人脚边。</summary>
/// <param name="order">正式点选、伤害倍率和世界许可。</param>
/// <param name="scale">实际弯带尺寸。</param>
/// <param name="appearance">空中弯面的尺寸和增长时间。</param>
internal static class MoonCrescentCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.MoonCrescent", "element_root/neg",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.moon_crescent";

    /// <summary>施放消耗、最远点选距离、从受理到合亮的世界秒数。</summary>
    internal const float Cost = 6f, Range = 4f, PulseAt = .30f;

    /// <summary>弯面够到的脚点高度和交给普通结算的单次阴伤。</summary>
    internal const float GroundReach = .20f, BaseDamage = 18f;

    /// <summary>支付前检查点选处是否是近处可到达的实地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式地面点选及许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target.AttackKingdom, target);

    /// <summary>检查点选距离、实地、任务许可及施术者到落点的通路。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">准备定为圆心的位置。</param>
    /// <param name="attackKingdom">本次攻击使用的阵营。</param>
    /// <param name="target">正式点选及许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, Kingdom attackKingdom, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        return map != null && source?.data != null && source.isAlive() && target.Object == null &&
            (point - source.current_position).sqrMagnitude <= Range * Range &&
            target.WorldScope?.IsValid() != false && IsLand(TileAt(map, point), target) &&
            ClearPath(map, source.current_position, point, attackKingdom ?? source.kingdom, source.id, target);
    }

    /// <summary>沿用共用扫掠检查原版实心地块，再检查同一条线上的敌方屏障。</summary>
    /// <param name="map">本次施放所在的世界。</param>
    /// <param name="from">通路起点。</param>
    /// <param name="to">通路终点。</param>
    /// <param name="kingdom">本次攻击的阵营。</param>
    /// <param name="source">施术者编号。</param>
    /// <param name="target">本次施放的任务边界。</param>
    internal static bool ClearPath(MapBox map, Vector2 from, Vector2 to, Kingdom kingdom, long source,
        in ActiveAbilityTarget target)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1, right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1, top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        var start = new AbilityCapsule(0, from, from, 0f, null);
        var end = new AbilityCapsule(0, to, to, 0f, null);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            if (Passes(map.GetTile(column, row), target)) continue;
            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.Find(start, end, wall, wall, out _, out _, out _)) return false;
        }

        return !ConstructedAbilityService.TryClipSweepRay(from, to, kingdom, source, out _);
    }

    /// <summary>原版墙、山和任务禁止的地块会截断弯带外展。</summary>
    /// <param name="tile">通路经过的地图格。</param>
    /// <param name="target">本次施放的任务边界。</param>
    private static bool Passes(WorldTile tile, in ActiveAbilityTarget target) =>
        tile?.Type is { block: false, wall: false, mountains: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) &&
        target.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>弯带只能压在实际地面上。</summary>
    /// <param name="tile">准备承接弯带的地图格。</param>
    /// <param name="target">本次施放的任务边界。</param>
    internal static bool IsLand(WorldTile tile, in ActiveAbilityTarget target) =>
        Passes(tile, target) && tile.Type is { ground: true, liquid: false, lava: false };

    /// <summary>在原版地图上找到准确坐标所落的格子。</summary>
    /// <param name="map">本次施放所在的世界。</param>
    /// <param name="point">待查的地面坐标。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
