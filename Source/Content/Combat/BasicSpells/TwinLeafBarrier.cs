using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ActionSimulation
{
    /// <summary>用共用屏障查询找到木叶的实际阻挡面，木叶在这次接触后停止。</summary>
    /// <param name="before">木叶在本段的起始形状。</param>
    /// <param name="after">木叶在本段的末端形状。</param>
    /// <param name="kingdom">该枚木叶的攻击阵营。</param>
    /// <param name="source">施术者的稳定编号。</param>
    /// <param name="fraction">触及挡面时的段内比例。</param>
    /// <param name="point">实际挡面位置与离地高度。</param>
    internal static bool TryClipTwinLeaf(in AbilityCapsule before, in AbilityCapsule after, Kingdom kingdom,
        long source, out float fraction, out Vector3 point)
    {
        fraction = float.PositiveInfinity;
        point = default;
        if (barriers.Count == 0) return false;
        var start = before.At(before, 0f, before.A - BarrierWorldPoint(before.A));
        var end = after.At(after, 0f, after.A - BarrierWorldPoint(after.A));
        if (!FindBarrier(start, end, kingdom, source, null, false, out _, out fraction, out point, out _))
            return false;
        point.z -= CombatTerrain.BodyTerrain?.Sample(point.x, point.y) ?? 0f;
        return true;
    }
}
