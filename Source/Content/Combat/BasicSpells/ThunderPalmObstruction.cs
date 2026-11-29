using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>把雷掌的短掌路交给共用的实体屏障查询。</summary>
public sealed partial class ConstructedAbilityService
{
    /// <summary>按掌路的实际高度查询敌方屏障，查询本身不消耗屏障。</summary>
    /// <param name="from">掌路起点及相对地面的高度。</param>
    /// <param name="to">实际接触点及相对地面的高度。</param>
    /// <param name="kingdom">本掌的实际攻击阵营。</param>
    /// <param name="source">出掌人物的稳定编号。</param>
    internal static bool ThunderPalmObstructed(Vector3 from, Vector3 to, Kingdom kingdom, long source)
    {
        if (barriers.Count == 0) return false;
        Vector3 start = BarrierWorldPoint(from), end = BarrierWorldPoint(to);
        return FindBarrier(new AbilityCapsule(0, start, start, 0f, null), new AbilityCapsule(0, end, end, 0f, null),
            kingdom, source, null, false, out _, out _, out _, out _);
    }
}
