using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一枚金属半环沿固定起手点绕出一圈，出回两程共用命中名单。</summary>
/// <param name="order">正式受理的目标、倍率和任务边界。</param>
/// <param name="curveScale">回旋路线的侧向宽度倍率。</param>
/// <param name="appearance">铜轮长成巨相的大小与时长。</param>
internal static partial class ReturningDiscCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ReturningDisc", "element_root/iron",
        Cost, Range, 0f)
;

    /// <summary>登记使用的法术编号、灵力和瞄准距离。</summary>
    internal const string AbilityId = "basic.returning_disc";
    internal const float Cost = 6f, Range = 5f;

    /// <summary>半环的接触半径、掌前距离、弯道侧向幅度与单次基础伤害。</summary>
    internal const float RimRadius = .44f, HandLead = .36f, CurveWidth = 1.65f, BaseDamage = 16f;

    /// <summary>离手、姿态回正、飞行、折返和抵达的世界秒数。</summary>
    internal const float ReleaseAt = .17f, RecoverAt = .34f, FlightTime = 1.10f,
        TurnAt = ReleaseAt + FlightTime * .5f, ReturnAt = ReleaseAt + FlightTime;

    /// <summary>弧线分段的最长时间，以及轮缘抵达后的收拢时间。</summary>
    internal const float SweepStep = .025f, CloseTime = .14f;

    /// <summary>在实际触点播放的短闪和碎屑。屏障和地形会将碎屑偏向碰撞面外。</summary>
    /// <param name="point">离地的接触点。</param>
    /// <param name="direction">碎屑主要飞离的方向。</param>
    /// <param name="time">碰撞发生的世界秒数。</param>
    /// <param name="blocked">半环是否在此处被拦下。</param>
    internal readonly struct Spark(Vector3 point, Vector2 direction, float time, bool blocked)
    {
        /// <summary>实际触点和飞屑方向。</summary>
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Direction = direction;

        /// <summary>接触时点及是否被拦下。</summary>
        internal readonly float Time = time;
        internal readonly bool Blocked = blocked;
    }

    internal static Vector3 CentreAt(Vector3 origin, Vector2 forward, float curveScale, float progress)
    {
        float angle = progress * Mathf.PI;
        float stretch = progress < 1f ? Mathf.Sin(angle) : 0f;
        float along = HandLead + (Range - RimRadius - HandLead) * stretch;
        float cross = CurveWidth * curveScale * stretch * Mathf.Sin(angle * 2f);
        float height = .63f + (.69f - .92f * progress) * progress;
        return origin + (Vector3)(forward * along + new Vector2(-forward.y, forward.x) * cross) + Vector3.forward * height;
    }

    internal static float FirstWall(in AbilityCapsule first, in AbilityCapsule last, MapBox map, Func<WorldTile, bool> allows,
        out Vector3 point, out Vector2 away)
    {
        float nearest = float.PositiveInfinity;
        point = default;
        away = default;
        int left = Mathf.CeilToInt(Mathf.Min(first.A.x, last.A.x) - RimRadius) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(first.A.x, last.A.x) + RimRadius);
        int bottom = Mathf.CeilToInt(Mathf.Min(first.A.y, last.A.y) - RimRadius) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(first.A.y, last.A.y) + RimRadius);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (allows(tile) && !tile.Type.block && !tile.Type.wall && tile.top_type?.wall != true) continue;
            Vector3 centre = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, RimRadius));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) || fraction >= nearest)
                continue;

            Vector3 wheel = Vector3.Lerp(first.A, last.A, fraction);
            Vector3 surface = new(Mathf.Clamp(wheel.x, column, column + 1f), Mathf.Clamp(wheel.y, row, row + 1f), wheel.z);
            Vector2 outward = wheel - surface;
            if (fraction == 0f && outward.sqrMagnitude >= RimRadius * RimRadius - .00001f &&
                Vector2.Dot(outward, last.A - first.A) >= 0f) continue;
            nearest = fraction;
            point = surface;
            away = outward.normalized;
        }
        return nearest;
    }
}
