using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>让交刃的宽薄刃面使用共用三维屏障入口。</summary>
public sealed partial class ActionSimulation
{
    /// <summary>沿同一片刃面的展开取首个敌方屏障触点，位置换回原版相对高度。</summary>
    /// <param name="from">短刃起始范围。</param>
    /// <param name="to">短刃展开后的范围。</param>
    /// <param name="kingdom">本次绞合的实际攻击阵营。</param>
    /// <param name="source">施术者编号。</param>
    /// <param name="fraction">受阻时已走过的比例。</param>
    /// <param name="point">实际挡面位置及相对地表高度。</param>
    internal static bool TryClipCrossBlades(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom,
        long source, out float fraction, out Vector3 point)
    {
        fraction = float.PositiveInfinity;
        point = default;
        if (barriers.Count == 0) return false;
        var start = from.At(from, 0f, from.A - BarrierWorldPoint(from.A));
        var end = to.At(to, 0f, to.A - BarrierWorldPoint(to.A));
        if (!FindBarrier(start, end, kingdom, source, null, false, out _, out fraction, out point, out _))
            return false;
        point.z -= CombatTerrain.BodyTerrain?.Sample(point.x, point.y) ?? 0f;
        return true;
    }
}
