using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚下沿固定方向滚出一块岩石，只伤害最先实际碰到的敌人。</summary>
/// <param name="order">正式受理给出的攻击归属、倍率和任务许可。</param>
/// <param name="appearance">岩块外观与成形速度，实际碰撞仍取原术的石心。</param>
/// <param name="selected">阵位是否已按正式选敌规则确定瞄准对象。</param>
internal static partial class RollingStoneCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.rolling_stone", "Cultiway.BasicSpell.RollingStone", "element_root/earth",
        6f, Range, 0f)
;

    /// <summary>从出手处量到岩石前缘的最远距离，单位为地块。</summary>
    internal const float Range = 7f;

    /// <summary>岩石半径、滚动速度与单次基础土伤。</summary>
    internal const float Radius = .60f, Speed = 5.6f, BaseDamage = 26f;

    /// <summary>出手、岩块成形、滚动终点与碎屑回收时点，单位为世界秒。</summary>
    internal const float ReleaseAt = .18f, FullAt = ReleaseAt + Radius / Speed,
        ReachAt = ReleaseAt + (Range - Radius) / Speed, DebrisTime = .78f;

    internal static bool FirstBlock(MapBox map, ConstructionWorldScope scope, string ability, Vector2 forward,
        in AbilityCapsule first, in AbilityCapsule last, out float nearest, out Vector3 point, out Vector2 normal)
    {
        nearest = float.PositiveInfinity;
        point = default;
        normal = default;
        int left = Mathf.CeilToInt(Mathf.Min(first.A.x - first.Radius, last.A.x - last.Radius)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(first.A.x + first.Radius, last.A.x + last.Radius));
        int bottom = Mathf.CeilToInt(Mathf.Min(first.A.y - first.Radius, last.A.y - last.Radius)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(first.A.y + first.Radius, last.A.y + last.Radius));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (IsRollingGround(tile) && scope?.Allows(ability, tile) != false) continue;
            float height = Mathf.Max(Radius, Mathf.Max(first.Radius, last.Radius));
            Vector3 centre = new(column + .5f, row + .5f, height);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, height));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) ||
                fraction >= nearest) continue;

            Vector3 stone = Vector3.Lerp(first.A, last.A, fraction);
            Vector2 touch = CellSurface(stone, column, row);
            if (fraction == 0f && LeavingSurface(first, last, touch, column, row)) continue;

            nearest = fraction;
            point = new Vector3(touch.x, touch.y, stone.z);
            normal = (touch - (Vector2)stone).normalized;
            if (normal == Vector2.zero) normal = forward;
        }
        return nearest <= 1f;
    }

    /// <summary>起点已经挨着格边时，允许岩块沿边滚开；继续向格内压入仍立即碎裂。</summary>
    /// <param name="first">起始岩块。</param>
    /// <param name="last">末端岩块。</param>
    /// <param name="touch">最靠近起始中心的格面点。</param>
    /// <param name="column">相碰格的列。</param>
    /// <param name="row">相碰格的行。</param>
    private static bool LeavingSurface(in AbilityCapsule first, in AbilityCapsule last, Vector2 touch, int column, int row)
    {
        const float tolerance = .00001f;
        Vector2 away = (Vector2)first.A - touch;
        if (first.Radius == 0f && away == Vector2.zero)
            return ((Vector2)last.A - CellSurface(last.A, column, row)).magnitude >= last.Radius - tolerance;
        return away.magnitude >= first.Radius - tolerance &&
            Vector2.Dot(away.normalized, last.A - first.A) >= last.Radius - first.Radius - tolerance;
    }

    /// <summary>取方格内最接近岩心的一点，保留对角接触的实际位置。</summary>
    /// <param name="point">岩心的地图位置。</param>
    /// <param name="column">地块列。</param>
    /// <param name="row">地块行。</param>
    private static Vector2 CellSurface(Vector2 point, int column, int row) =>
        new(Mathf.Clamp(point.x, column, column + 1f), Mathf.Clamp(point.y, row, row + 1f));

    /// <summary>检查原版地块是否允许滚石通行。</summary>
    /// <param name="tile">原版地块，地图外为空。</param>
    internal static bool IsRollingGround(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false, lava: false } &&
        tile.top_type?.wall != true;
}
