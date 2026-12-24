using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>用共用的三维屏障查询挡下同一块木芽。</summary>
public sealed partial class ActionSimulation
{
    /// <summary>沿芽身扫过的短段找第一面敌方屏障，返回真实触点及离地高度。</summary>
    /// <param name="from">短段开始时的芽身。</param>
    /// <param name="to">短段结束时的芽身。</param>
    /// <param name="kingdom">木芽的攻击阵营。</param>
    /// <param name="source">施术者的稳定编号。</param>
    /// <param name="fraction">触到屏障时走过的小段比例。</param>
    /// <param name="point">实际挡面位置。</param>
    /// <param name="normal">芽身指向挡面的方向。</param>
    internal static bool TryClipCurvedTwig(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom,
        long source, out float fraction, out Vector3 point, out Vector3 normal)
    {
        fraction = float.PositiveInfinity;
        point = normal = default;
        if (barriers.Count == 0) return false;
        AbilityCapsule start = from.At(from, 0f, from.A - BarrierWorldPoint(from.A));
        AbilityCapsule end = to.At(to, 0f, to.A - BarrierWorldPoint(to.A));
        if (!FindBarrier(start, end, kingdom, source, null, false, out _, out fraction, out point, out Vector3 outward))
            return false;
        point.z -= CombatTerrain.BodyTerrain?.Sample(point.x, point.y) ?? 0f;
        normal = -outward;
        return true;
    }
}
