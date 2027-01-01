using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Skills.ActiveAbilities;

/// <summary>能力提供方只交出本次瞄准能够确定的足迹和路径。动态追踪与后招留给正式执行。</summary>
internal interface IAbilityAimPreview
{
    void Preview(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, AbilityAimPreview result);
}

/// <summary>附身时由能力按实际生效条件选取目标，瞄准和松手共用。</summary>
internal interface IControlledAbilityAim : IAbilityAimPreview
{
    /// <summary>只读选取，失败时返回给玩家的原因。</summary>
    /// <param name="caster">当前附身者。</param>
    /// <param name="handle">已选能力。</param>
    /// <param name="cursor">鼠标指向的世界位置。</param>
    /// <param name="failure">没有合适目标时的提示。</param>
    ActiveAbilityTarget Aim(ActorExtend caster, ActiveAbilityHandle handle, Vector2 cursor, out string failure);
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
