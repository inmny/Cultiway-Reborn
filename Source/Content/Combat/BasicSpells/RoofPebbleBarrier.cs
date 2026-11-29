using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>檐砾只读有形挡术的首触点，挡术本身不受伤。</summary>
    /// <param name="from">石头上次的真实位置与厚度。</param>
    /// <param name="to">石头本小段的末态。</param>
    /// <param name="kingdom">实际出手阵营。</param>
    /// <param name="source">出手者编号。</param>
    /// <param name="fraction">接触在该段内的进度。</param>
    /// <param name="point">挡面上实际触点。</param>
    /// <param name="normal">挡面朝向石头的方向。</param>
    internal static bool TryClipRoofPebble(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom, long source,
        out float fraction, out Vector3 point, out Vector3 normal) =>
        FindBarrier(from, to, kingdom, source, null, false, out _, out fraction, out point, out normal);
}
