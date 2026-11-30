using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选处铺开一次浅潮，水头走到友方脚下时清除普通中毒。</summary>
/// <param name="order">正式点选及本次任务许可。</param>
/// <param name="appearance">水浪高度、细节和长成时间。</param>
/// <param name="radiusScale">阵位真实通水半径的倍率。</param>
/// <param name="breath">主位清毒成功后最多回复的体力点数。</param>
/// <param name="targets">选择整阵单次结算时，共用的已清毒人物记录。</param>
internal static class WashCircleCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WashCircle", "element_root/water",
        Cost, Range, Radius,
ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>基础法术和实录共用的编号。</summary>
    internal const string AbilityId = "basic.wash_circle";

    /// <summary>建议灵力费用、点选距离和水面半径，距离以地块计。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = 1.2f;

    /// <summary>水头铺到外沿、通过脚点和当地水痕退尽各用的世界秒数。</summary>
    internal const float SpreadTime = .34f, FaceTime = .074f, DrainTime = .26f;

    /// <summary>供正式登记在支付前核对地面点选，空场也可施放。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">未吸附到格心的点选及任务许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>点选须落在近处可通水的实地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">点选的原版地图坐标。</param>
    /// <param name="target">本次点选及任务许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        target.Object == null && CanSpreadAt(source, point, target);

    internal static bool CanSpreadAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && Passes(TileAt(World.world, point), target);

    /// <summary>水头向外减速，水舌错时伸展，在实际设定的半径处收住。</summary>
    /// <param name="radial">到点选中心的距离占半径的比例。</param>
    /// <param name="angle">以本次出水方向为基准的角度。</param>
    /// <param name="spread">水头走到外沿所用的世界秒数。</param>
    internal static float Arrival(float radial, float angle, float spread)
    {
        float swell = Mathf.Sin(angle * 3f + radial * 2f) + .45f * Mathf.Cos(angle * 5f - radial * 3f);
        return spread * radial * (.65f + .35f * radial) + .125f * radial * (1f - radial) * swell;
    }

    /// <summary>读出圆面周围的墙、非地面和任务禁区，供脚点与画面共用。</summary>
    internal static bool FootReachesWater(Actor actor, Vector3 foot) =>
        actor.isAlive() && !actor.asset.is_boat && !actor.isInsideSomething() && !actor.isInAir() && !actor.isInMagnet() &&
        Mathf.Max(0f, foot.z) + Mathf.Max(0f, actor.move_jump_offset.y) <= .12f;

    internal static int ClearPoison(Actor actor)
    {
        if (!CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Poison, out _)) return 0;
        int removed = CombatStatusEffects.RemoveStatus(actor, StatusEffects.Poison);
        return CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Poison, out _) ? 0 : removed;
    }

    internal static void ReadClosedGround(MapBox map, Vector2 centre, float radius, in ActiveAbilityTarget order,
        List<Vector2Int> closedCells)
    {
        closedCells.Clear();
        int left = Mathf.FloorToInt(centre.x - radius), right = Mathf.FloorToInt(centre.x + radius);
        int bottom = Mathf.FloorToInt(centre.y - radius), top = Mathf.FloorToInt(centre.y + radius);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
            if (!Passes(map.GetTile(column, row), order))
                closedCells.Add(new Vector2Int(column, row));
    }

    internal static bool CanFlow(Vector2 centre, Vector2 point, List<Vector2Int> closedCells, Kingdom kingdom, long source)
    {
        Vector2 offset = point - centre;
        if (offset.sqrMagnitude > 0f)
        {
            foreach (Vector2Int cell in closedCells)
            {
                float enter = 0f, leave = 1f;
                if (ClipAxis(centre.x, offset.x, cell.x, ref enter, ref leave) &&
                    ClipAxis(centre.y, offset.y, cell.y, ref enter, ref leave) && leave > 0f)
                    return false;
            }
        }
        return !ConstructedAbilityService.TryClipSweepRay(centre, point, kingdom, source, out _);
    }

    /// <summary>并入这条线段在地格一轴内所占的区间。</summary>
    /// <param name="start">本轴的水面起点。</param>
    /// <param name="offset">本轴到待核对位置的偏移。</param>
    /// <param name="cell">地格在本轴的较小坐标。</param>
    /// <param name="enter">两轴已知的最晚进入比例。</param>
    /// <param name="leave">两轴已知的最早离开比例。</param>
    private static bool ClipAxis(float start, float offset, int cell, ref float enter, ref float leave)
    {
        if (offset == 0f) return start >= cell && start <= cell + 1f;
        float first = (cell - start) / offset, last = (cell + 1f - start) / offset;
        enter = Mathf.Max(enter, Mathf.Min(first, last));
        leave = Mathf.Min(leave, Mathf.Max(first, last));
        return enter <= leave;
    }

    /// <summary>按原版地图坐标取实际地块。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">准确的地面位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>只让这次浅潮通过连续、开放且许可的实地。</summary>
    /// <param name="tile">水底实际经过的地块。</param>
    /// <param name="target">本次任务许可。</param>
    private static bool Passes(WorldTile tile, in ActiveAbilityTarget target) =>
        tile?.main_type is { ground: true, liquid: false, block: false, wall: false, mountains: false } &&
        tile.Type is { block: false, wall: false, liquid: false } &&
        tile.top_type is not ({ block: true } or { wall: true }) &&
        target.WorldScope?.Allows(AbilityId, tile) != false;
}
