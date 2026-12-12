using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Skills.ActiveAbilities;

/// <summary>能力提供方只交出本次瞄准能够确定的足迹和路径。动态追踪与后招留给正式执行。</summary>
internal interface IAbilityAimPreview
{
    void Preview(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, AbilityAimPreview result);
}

/// <summary>一次瞄准共用的地块和地面投影线段。叠放阵位只绘制一次。</summary>
internal sealed class AbilityAimPreview
{
    internal readonly HashSet<Vector2Int> Cells = new();
    internal readonly List<(Vector2 From, Vector2 To, bool Blocked)> Segments = new();
    internal bool ExactArea;

    internal void Clear()
    {
        Cells.Clear();
        Segments.Clear();
        ExactArea = false;
    }

    /// <summary>用短十字标记实际落点或截断点。</summary>
    internal void Mark(Vector2 centre, bool blocked)
    {
        const float size = .24f;
        Segments.Add((centre - Vector2.right * size, centre + Vector2.right * size, blocked));
        Segments.Add((centre - Vector2.up * size, centre + Vector2.up * size, blocked));
    }
}
