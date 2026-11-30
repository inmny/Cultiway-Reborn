using Cultiway.Content.Skills;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>检查刚走过的一小段，保留最先碰到的真实挡面。</summary>
internal sealed partial class DuskLullCast
{
    /// <summary>比较地块、建筑、实体屏障及本次许可，取最早的停止比例。</summary>
    /// <param name="before">上一拍的影布前缘。</param>
    /// <param name="after">本拍预计抵达的前缘。</param>
    /// <param name="wall">停止是否由真实挡面引起。</param>
    private float FirstStop(in AbilityCapsule before, in AbilityCapsule after, out bool wall) =>
        FirstStop(Map, Source, order, AbilityId, before, after, out wall);

    internal static float FirstStop(MapBox map, Actor caster, in ActiveAbilityTarget order, string ability,
        in AbilityCapsule before, in AbilityCapsule after, out bool wall)
    {
        wall = ConstructedAbilityService.TryClipCrossBlades(before, after, order.AttackKingdom ?? caster.kingdom,
            caster.id, out float nearest, out _);
        Bounds swept = AbilityContactIndex.Swept(before, after);
        Vector3 low = swept.min, high = swept.max;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool solid = tile == null || tile.Type is { block: true } or { wall: true } or { mountains: true } ||
                tile.top_type is { block: true } or { wall: true } || tile.building?.isAlive() == true;
            if (!solid && order.WorldScope?.Allows(ability, tile) != false) continue;

            Vector3 centre = new(column + .5f, row + .5f, before.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(before, after, cell, cell, out float fraction, out _, out _) ||
                fraction > nearest || fraction == nearest && wall) continue;
            nearest = fraction;
            wall = solid;
        }
        return nearest;
    }
}
