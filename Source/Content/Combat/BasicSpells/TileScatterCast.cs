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

/// <summary>一记短送腕抛出三枚陶瓦，只有实际触地的一拍可以溅伤脚边的敌人。</summary>
/// <param name="order">正式受理交来的伤害比例和地图许可。</param>
/// <param name="spreadScale">三枚瓦的落点排列。</param>
/// <param name="appearance">巨瓦的体积和生长节奏。</param>
internal static partial class TileScatterCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.TileScatter", "element_root/earth",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
;

    /// <summary>登记编号、灵力费用和点选距离。</summary>
    internal const string AbilityId = "basic.tile_scatter";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>单瓦溅圈半径、瓦心离地支撑距离和普通土伤。</summary>
    internal const float Radius = .68f;
    internal const float TileRadius = .18f, BaseDamage = 16f;

    /// <summary>飞行查挡的步长、碎片寿命和身体回正时点，均为世界秒数。</summary>
    internal const float SweepStep = .02f, DebrisTime = .30f, RecoverAt = .44f, FirstThrow = .13f;

    internal static Flight[] CreateVolley(float spreadScale) =>
    [
        new(FirstThrow, .23f, 1.75f, Mathf.LerpUnclamped(-.28f, -1.35f, spreadScale - 1f), .29f),
        new(.225f, .285f, Mathf.Lerp(2.65f, 1.75f, spreadScale - 1f), 0f, .43f),
        new(.32f, .35f, Mathf.Lerp(3.65f, 1.75f, spreadScale - 1f),
            Mathf.LerpUnclamped(.38f, 1.35f, spreadScale - 1f), .62f)
    ];

    internal static Vector3 HandAt(Actor source, Vector2 forward, Flight[] flights, float at, int index, AbilityHeightField terrain)
    {
        Vector3 foot = SpatialActorPose.Foot(source);
        Vector3 hand = SpatialActorPose.Hand(source, forward, .18f);
        if (source.getAnimationFrameData() is { } frame)
        {
            hand = foot;
            hand.x += frame.pos_item.x * Mathf.Abs(source.current_scale.x) * (FacesRight(source, forward) ? 1f : -1f);
            hand.z += frame.pos_item.y * Mathf.Abs(source.current_scale.y);
        }

        Vector2 side = new(-forward.y, forward.x);
        hand += TileScatterDrawing.Drive(at, forward, flights) * .78f + (Vector3)(side * ((index - 1) * .045f));
        hand.z = (terrain?.Sample(foot.x, foot.y) ?? 0f) + Mathf.Max(TileRadius + .08f, hand.z);
        return hand;
    }

    /// <summary>横向分量足以区分朝向时，人物和持物挂点使用同一翻转。</summary>
    internal static bool FacesRight(Actor source, Vector2 forward) =>
        Mathf.Abs(forward.x) > .01f ? forward.x > 0f : source.flip;

    /// <summary>一枚瓦片的固定节拍和离手后独立推进的短弧。</summary>
    /// <param name="releaseAt">从受理算起的离手时点。</param>
    /// <param name="duration">开放地面上预计的飞行秒数。</param>
    /// <param name="distance">落点距施术者向前的地块距离。</param>
    /// <param name="spread">落点相对瞄准线的横向偏移。</param>
    /// <param name="lift">弧线额外抬升的高度。</param>
    internal sealed class Flight(float releaseAt, float duration, float distance, float spread, float lift)
    {
        /// <summary>离手时点和飞行时长。</summary>
        internal readonly float ReleaseAt = releaseAt, Duration = duration;

        /// <summary>落点的前向及横向距离。</summary>
        internal readonly float Distance = distance, Spread = spread, Lift = lift;
        internal Func<float, Vector3> Route;

        /// <summary>实际离手点和计划落点。</summary>
        internal Vector3 Start, End;

        /// <summary>离手后的实际水平来向。</summary>
        internal Vector2 Direction;

        /// <summary>飞行结束的首次实际触点。</summary>
        internal Impact Hit;

        /// <summary>是否已经离开持物挂点。</summary>
        internal bool Released;

        /// <summary>冻结本枚瓦片真实出手的两端和来向。</summary>
        /// <param name="start">离手的世界坐标。</param>
        /// <param name="end">计划落点的世界坐标。</param>
        internal void Release(Vector3 start, Vector3 end)
        {
            Start = start;
            End = end;
            Direction = ((Vector2)(end - start)).normalized;
            Released = true;
        }

        /// <summary>沿短弧取瓦心。下方地表变低时，在同一水平落点继续下坠。</summary>
        /// <param name="at">从受理经过的世界秒数。</param>
        internal Vector3 At(float at) => Route?.Invoke(at) ?? FlightAt(Start, End, (at - ReleaseAt) / Duration, Lift);
    }

    internal static Vector3 FlightAt(Vector3 start, Vector3 end, float progress, float lift)
    {
        Vector3 point = Vector3.Lerp(start, end, progress);
        point.z = Mathf.LerpUnclamped(start.z, end.z, progress) + 4f * lift * progress * (1f - progress);
        return point;
    }
}
