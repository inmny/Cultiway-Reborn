using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>放出一片贴地快影，在最早的脚边接触或地面阻挡处收住。</summary>
/// <param name="order">施放倍率、伤害归属和地块许可。</param>
/// <param name="widthScale">贴地前缘的横向倍率。</param>
/// <param name="appearance">巨相的外观和生长速度。</param>
/// <param name="targets">同一阵已经作用到的人物。</param>
internal static class GroundShadeCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GroundShade", "element_root/neg",
        Cost, Range, 0f)
;

    /// <summary>基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.ground_shade";

    /// <summary>灵力消耗和从出手处量到前缘的最大距离。</summary>
    internal const float Cost = 5f, Range = 4.35f;

    /// <summary>前缘碰撞半径与两侧轴段的半长。普通总宽 .88 格，各分支最高都是 .32 格。</summary>
    internal const float EdgeRadius = .16f, EdgeSpan = .28f;

    /// <summary>从受理到推出暗面的世界秒数。</summary>
    internal const float ReleaseAt = .08f;

    /// <summary>滑行速度、成形时点与前缘行程终点。</summary>
    internal const float Speed = 15f;
    private const float FullAt = ReleaseAt + .64f / Speed,
        ReachAt = ReleaseAt + (Range - EdgeRadius) / Speed;

    /// <summary>进入普通减伤及护盾结算的单次基础阴伤。</summary>
    internal const float BaseDamage = 18f;

    internal static float ReleaseForm(float age) => Mathf.InverseLerp(0f, FullAt - ReleaseAt, age);

    internal static float FirstBlock(MapBox map, Func<WorldTile, bool> open, in AbilityCapsule first,
        in AbilityCapsule last, out Vector3 point, out WorldTile blockedTile)
    {
        Bounds swept = AbilityContactIndex.Swept(first, last);
        Vector3 min = swept.min, max = swept.max;
        float nearest = float.PositiveInfinity;
        point = default;
        blockedTile = null;
        int bottom = Mathf.CeilToInt(min.y) - 1, top = Mathf.FloorToInt(max.y);
        int left = Mathf.CeilToInt(min.x) - 1, right = Mathf.FloorToInt(max.x);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (open(tile)) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out Vector3 touch, out _) ||
                fraction >= nearest) continue;

            if (fraction == 0f && first.Radius == 0f && first.A == first.B)
            {
                var interior = new AbilityCapsule(0, centre, centre, 0f, null,
                    halfExtents: new Vector3(.4999f, .4999f, 1f));
                if (!AbilityPairSweep.Find(first, last, interior, interior, out _, out _, out _)) continue;
            }

            AbilityCapsule front = first.At(last, fraction);
            Vector3 face = CellSurface((front.A + front.B) * .5f, column, row);
            face.z = front.A.z;
            nearest = fraction;
            point = Vector3.Distance(face, front.ClosestAxisPoint(face)) <= front.Radius + .00002f
                ? (Vector2)face : CellSurface(touch, column, row);
            blockedTile = tile;
        }
        return nearest;
    }

    /// <summary>取方格上距指定位置最近的地面投影。</summary>
    /// <param name="point">要投到格面的位置。</param>
    /// <param name="column">格子列。</param>
    /// <param name="row">格子行。</param>
    private static Vector2 CellSurface(Vector2 point, int column, int row) =>
        new(Mathf.Clamp(point.x, column, column + 1f), Mathf.Clamp(point.y, row, row + 1f));

    /// <summary>根据原版地块及其覆盖层的实心属性识别墙和山体。</summary>
    /// <param name="tile">当前地块。</param>
    private static bool IsWall(WorldTile tile) =>
        tile?.Type is { wall: true } or { block: true } or { mountains: true } ||
        tile?.top_type is { wall: true } or { block: true };

    /// <summary>液体、空地与实心地块都不能承载伏影。</summary>
    /// <param name="tile">当前地块。</param>
    internal static bool HasGround(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, lava: false } && !IsWall(tile);
}
