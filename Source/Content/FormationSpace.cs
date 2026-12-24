using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>事件双方必须同处一个空间。无场景仅表示两者都在主图。</summary>
internal static class FormationSpace
{
    /// <summary>同步核实驻留身份并取得所在坐标系内的两处脚点。</summary>
    internal static bool Together(Actor actor, Actor target, out SubWorldRuntime space,
        out Vector3 from, out Vector3 to)
    {
        space = null;
        from = to = default;
        if (actor?.data == null || target?.data == null) return false;
        var worlds = ModClass.I.SubWorldManager;
        if (worlds?.IsAway(actor) == true)
            return worlds.Locate(actor, out space, out from) && worlds.Locate(target, out var other, out to) &&
                   space == other;
        if (worlds?.IsAway(target) == true) return false;
        from = actor.current_position;
        to = target.current_position;
        return true;
    }

    /// <summary>接触方向随双方所在场地变化。</summary>
    internal static Vector2 Direction(Actor actor, Actor target) =>
        Together(actor, target, out _, out var from, out var to) ? ((Vector2)(to - from)).normalized : Vector2.zero;
}
