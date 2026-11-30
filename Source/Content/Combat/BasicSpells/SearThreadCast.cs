using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>贴地送出一线热丝，在第一处实际接触收住。</summary>
/// <param name="order">正式施放确认的阵营和地块许可。</param>
/// <param name="widthScale">热头的横向倍率，铺开的热头推进更慢。</param>
/// <param name="appearance">实际引燃后，热丝回卷余形的大小和成长时间。</param>
internal static class SearThreadCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SearThread", "element_root/fire",
        Cost, Range, 0f)
;

    /// <summary>登记编号、灵力费用与脚边量起的最大距离。</summary>
    internal const string AbilityId = "basic.sear_thread";
    internal const float Cost = 4f, Range = 3.8f;

    /// <summary>起势、走完全程和碎片散尽的世界秒数。</summary>
    internal const float Windup = .13f, Travel = .25f, Recovery = .24f;

    /// <summary>共享短燃烧的原始时长与每秒火伤量。</summary>
    internal const float BurnDuration = 2.4f, BurnPerSecond = 3f;

    /// <summary>热丝离地的高度及亮头最大半宽。</summary>
    internal const float Lift = .23f, HalfWidth = .15f;

    internal static float FindGroundBlock(MapBox map, Predicate<WorldTile> open, in AbilityCapsule from,
        in AbilityCapsule to, Vector2 forward, out Vector3 point, out Vector2 away, out bool isWall)
    {
        Bounds bounds = AbilityContactIndex.Swept(from, to);
        Vector3 min = bounds.min, max = bounds.max;
        float first = float.PositiveInfinity;
        point = default;
        away = -forward;
        isWall = false;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (open(tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, Lift);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out _, out _) ||
                at >= first) continue;

            AbilityBoxContact.Distance(from, to, cell, cell, at, out _, out point);
            first = at;
            isWall = tile?.Type is { wall: true } or { block: true } or { mountains: true } ||
                tile?.top_type is { wall: true } or { block: true };
            Vector2 offset = point - centre;
            Vector2 edge = new(Mathf.Abs(offset.x) >= .4999f ? Mathf.Sign(offset.x) : 0f,
                Mathf.Abs(offset.y) >= .4999f ? Mathf.Sign(offset.y) : 0f);
            away = edge.sqrMagnitude > 0f ? edge.normalized : -forward;
        }
        return first;
    }

    internal static bool IsOpen(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false, lava: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) && tile.building?.isAlive() != true;

    internal static AbilityCapsule Front(Vector3 point, Vector2 forward, float halfWidth)
    {
        Vector2 across = new(-forward.y, forward.x);
        Vector3 side = across * halfWidth;
        return new AbilityCapsule(0, point - side, point + side, 0f, null);
    }
}
