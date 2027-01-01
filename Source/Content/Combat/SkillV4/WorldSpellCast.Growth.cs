using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast
{
    /// <summary>沿实际的伸长方向扫过整个截面。越界、水地、房屋与本场的墙都会截断贴地生长。</summary>
    internal bool SweepDryGround(in AbilityCapsule from,in AbilityCapsule to,out float first,out Vector3 point)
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
            if (DryFoot(new Vector2(col+.5f,row+.5f),true)) continue;
            Vector3 centre = new(col + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(groundFrom, groundTo, cell, cell, out float fraction, out Vector3 meet, out _) ||
                fraction >= first) continue;
            first = fraction;
            point = new Vector3(Mathf.Clamp(meet.x, col, col + 1f), Mathf.Clamp(meet.y, row, row + 1f), from.A.z);
        }

        if (Local == null && ActionSimulation.TryClipSkySpear(from, to, AttackKingdom ?? Caster.kingdom, Caster.id,
                out float barrierAt, out Vector3 barrierPoint) && barrierAt < first)
        {
            first = barrierAt;
            point = barrierPoint;
        }

        return first <= 1f;
    }
}
