using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从出手的脚边沿地面推出一根木枝，只让向前伸出的枝尖触敌。</summary>
/// <param name="order">正式施放的方向、伤害倍率和地块许可。</param>
/// <param name="spread">阵位投入的展枝程度。</param>
/// <param name="appearance">本次枝相的增长设置。</param>
internal static class ThornPierceCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThornPierce", "element_root/wood",
        Cost, Range, 0f)
;

    /// <summary>基础法术编号。</summary>
    internal const string AbilityId = "basic.thorn_pierce";

    /// <summary>灵力费用、从脚点量起的距离和每人减伤前的木伤。</summary>
    internal const float Cost = 5f, Range = 3.4f, BaseDamage = 18f;

    /// <summary>枝根离脚的距离、枝身半宽和枝芯高于出手脚底的高度。</summary>
    internal const float RootAt = .12f, HalfWidth = .25f, Lift = .18f;

    /// <summary>短木楔最宽处的半宽。</summary>
    internal const float WedgeHalfWidth = .69f;

    /// <summary>裂皮起势、枝尖伸出、定住和断后散尽的世界秒数。</summary>
    internal const float Windup = .075f, Grow = .14f, Hold = .075f, Scatter = .24f;

    /// <summary>枝尖实芯半宽和最多可触及的人数。</summary>
    internal const float PointHalfWidth = .075f;
    internal const int MaxHits = 2;

    internal static bool FirstBlock(MapBox map, in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom,
        long caster, Func<WorldTile, bool> open, out float first, out Vector3 point)
    {
        Vector3 low = Vector3.Min(Vector3.Min(from.A, from.B), Vector3.Min(to.A, to.B));
        Vector3 high = Vector3.Max(Vector3.Max(from.A, from.B), Vector3.Max(to.A, to.B));
        var groundFrom = from.At(from, 0f, Vector3.forward * from.A.z);
        var groundTo = to.At(to, 0f, Vector3.forward * to.A.z);
        first = float.PositiveInfinity;
        point = (to.A + to.B) * .5f;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int col = Mathf.CeilToInt(low.x) - 1; col <= Mathf.FloorToInt(high.x); col++)
        {
            if (open(map.GetTile(col, row))) continue;
            Vector3 centre = new(col + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(groundFrom, groundTo, cell, cell, out float fraction, out Vector3 meet, out _) ||
                fraction >= first) continue;
            first = fraction;
            point = new Vector3(Mathf.Clamp(meet.x, col, col + 1f), Mathf.Clamp(meet.y, row, row + 1f), from.A.z);
        }

        if (ConstructedAbilityService.TryClipSkySpear(from, to, kingdom, caster,
                out float barrierAt, out Vector3 barrierPoint) && barrierAt < first)
        {
            first = barrierAt;
            point = barrierPoint;
        }

        return first <= 1f;
    }

    internal static bool SupportsGrowth(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false, lava: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) && tile.building?.isAlive() != true;
}
