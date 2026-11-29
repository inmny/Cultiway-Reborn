using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>分霜只查询敌方已站稳的屏障表面，冰片碎裂时墙体仍沿原来的规则运行。</summary>
    /// <param name="from">冰片的前一位置和实际厚度。</param>
    /// <param name="to">冰片的后一位置和实际厚度。</param>
    /// <param name="kingdom">施术时的攻击归属。</param>
    /// <param name="actorId">施术人的稳定编号。</param>
    /// <param name="fraction">屏障接触发生在这段飞行中的比例。</param>
    /// <param name="point">接触位置，转换回原版相对地表的高度。</param>
    internal static bool FindSplitFrostBarrier(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom, long actorId,
        out float fraction, out Vector3 point)
    {
        var first = new AbilityCapsule(0, BarrierWorldPoint(from.A), BarrierWorldPoint(from.B), from.Radius, null);
        var last = new AbilityCapsule(0, BarrierWorldPoint(to.A), BarrierWorldPoint(to.B), to.Radius, null);
        if (!FindBarrier(first, last, kingdom, actorId, null, false, out _, out fraction, out point, out _)) return false;
        point.z -= BarrierWorldPoint(new Vector3(point.x, point.y, 0f)).z;
        return true;
    }
}
