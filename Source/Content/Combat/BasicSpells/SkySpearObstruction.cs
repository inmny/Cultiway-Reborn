using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>让举矛用自己的实体刃芯查询原有的敌方屏障。</summary>
public sealed partial class ActionSimulation
{
    /// <summary>用共用三维扫掠读第一面屏障，返回真实拦截点及相对地表高度。</summary>
    /// <param name="before">当前飞行段起点的刃芯。</param>
    /// <param name="after">当前飞行段终点的刃芯。</param>
    /// <param name="kingdom">施放的攻击阵营。</param>
    /// <param name="source">出手者的稳定编号。</param>
    /// <param name="fraction">撞到屏障时已走过的本段比例。</param>
    /// <param name="point">实际挡面位置及高度。</param>
    internal static bool TryClipSkySpear(in AbilityCapsule before, in AbilityCapsule after, Kingdom kingdom,
        long source, out float fraction, out Vector3 point)
    {
        fraction = float.PositiveInfinity;
        point = default;
        if (barriers.Count == 0) return false;
        var start = new AbilityCapsule(0, BarrierWorldPoint(before.A), BarrierWorldPoint(before.B), before.Radius, null);
        var end = new AbilityCapsule(0, BarrierWorldPoint(after.A), BarrierWorldPoint(after.B), after.Radius, null);
        if (!FindBarrier(start, end, kingdom, source, null, false, out _, out fraction, out point, out _)) return false;
        point.z -= CombatTerrain.BodyTerrain?.Sample(point.x, point.y) ?? 0f;
        return true;
    }
}
