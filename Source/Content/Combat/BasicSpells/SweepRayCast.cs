using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>固定脚下和瞄准方向，从身体一侧扫出一记低位阳光刃。</summary>
/// <param name="order">正式入口受理的目标、倍率与任务边界。</param>
/// <param name="spread">开扇程度，超过一时以短刃换取更宽的扫角。</param>
/// <param name="appearance">阵位赐予光刃的外观和成形时长。</param>
internal static partial class SweepRayCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SweepRay", "element_root/pos",
        Cost, Range, 0f)
;

    /// <summary>正式编号、灵力消耗和从脚下算起的最远触点。</summary>
    internal const string AbilityId = "basic.sweep_ray";
    internal const float Cost = 6f, Range = 4.6f;

    /// <summary>转角、光刃根部距离、刃缘半宽与基础阳伤。</summary>
    internal const float HalfAngle = 17.5f, StartAt = .68f, EdgeRadius = .115f, BaseDamage = 20f;

    /// <summary>出刃、扫完及收光结束的世界秒数。</summary>
    internal const float ReleaseAt = .18f, RecoverAt = .35f, FinishAt = .54f;
    internal const float GrandRecover = .64f, GrandFinish = .94f;

    /// <summary>一帧跨过较长的弧时，按这段时长重取沿刃遮挡；段内连续计算接触。</summary>
    internal const float OcclusionStep = .012f;

    /// <summary>接触的真实人物、位置、刃向和时点。</summary>
    /// <param name="target">被扫到的人物编号，墙或屏障为零。</param>
    /// <param name="point">实际接触点。</param>
    /// <param name="direction">接触时的刃向。</param>
    /// <param name="time">实际触及的时点。</param>
    internal readonly struct Contact(long target, Vector3 point, Vector2 direction, float time)
    {
        /// <summary>接触者编号、实际位置、刃向和时点。</summary>
        internal readonly long Target = target;
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Direction = direction;
        internal readonly float Time = time;
    }

    /// <summary>某一时刻的光刃方向和裁短后的终点距离。</summary>
    /// <param name="direction">这一拍的刃向。</param>
    /// <param name="reach">脚下到刃尖的距离。</param>
    internal readonly struct Edge(Vector2 direction, float reach, float width = EdgeRadius)
    {
        /// <summary>刃向及从脚下算起的实际长度。</summary>
        internal readonly Vector2 Direction = direction;
        internal readonly float Reach = reach;
        /// <summary>光刃在本次实际扫掠中的半宽。</summary>
        internal readonly float Width = width;
    }

    internal static bool TryContact(long id, in AbilityCapsule body, float at, Vector3 pivot, Edge edge,
        float sweepReach, MapBox map, Func<WorldTile, bool> allowed, Func<Vector3, Vector2, float, float> clip,
        out Contact contact)
    {
        contact = default;
        if (edge.Reach <= StartAt) return false;
        AbilityCapsule blade = Boundary(pivot, edge);
        if (!AbilityPairSweep.Find(blade, blade, body, body, out _, out Vector3 point, out _)) return false;
        if (((Vector2)(point - pivot)).sqrMagnitude > sweepReach * sweepReach || !allowed(TileAt(map, point)) ||
            !allowed(TileAt(map, body.A))) return false;

        Vector2 toward = (Vector2)(body.A - pivot);
        float distance = toward.magnitude;
        if (distance > 0f && clip(pivot, toward / distance, distance) < distance) return false;
        contact = new Contact(id, point, edge.Direction, at);
        return true;
    }
}
