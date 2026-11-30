using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>风切从出手位置沿固定方向推出一条折刃，每名敌人只会接触一次。</summary>
internal static class WindCutCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.wind_cut", "Cultiway.BasicSpell.WindCut", "skills/purification_wave",
        5f, Range, 0f)
;

    /// <summary>正式入口允许的瞄准距离，也是折刃最前弯折点的最大行程。</summary>
    internal const float Range = 5f;

    /// <summary>锋线离手、充分张开、减速、结束伤害和散尽的时间，单位为世界秒。</summary>
    internal const float ReleaseAt = .11f, OpenAt = .17f, SlowAt = .28f, RecoverAt = .39f, FinishAt = .68f;
    internal const float BaseDamage = 24f;

    /// <summary>三段薄刃的四个姿态。段与段之间直线过渡，供画面和逐帧扫掠共同使用。</summary>
    private static readonly (float Time, float Distance, float Spread, float Depth, float HalfWidth)[] Motion =
    [
        (ReleaseAt, .72f, .46f, .47f, .10f),
        (OpenAt, 1.73f, 1f, .91f, .15f),
        (SlowAt, 3.94f, 1.12f, 1f, .135f),
        (RecoverAt, Range, .84f, .77f, .085f)
    ];

    /// <summary>原折刃的前进距离。</summary>
    internal static float DistanceAt(float at) => ReadMotion(at).Distance;

    /// <summary>从四拍姿态夹出原位移、展开深度与刃厚。</summary>
    private static (float Distance, float Spread, float Depth, float Width) ReadMotion(float at)
    {
        int slot = 1;
        while (slot < Motion.Length - 1 && at > Motion[slot].Time) slot++;
        var before = Motion[slot - 1];
        var after = Motion[slot];
        float fraction = Mathf.InverseLerp(before.Time, after.Time, at);
        return (Mathf.Lerp(before.Distance, after.Distance, fraction), Mathf.Lerp(before.Spread, after.Spread, fraction),
            Mathf.Lerp(before.Depth, after.Depth, fraction), Mathf.Lerp(before.HalfWidth, after.HalfWidth, fraction));
    }

    /// <summary>把原三段折刃放到实际主锋位置，用于画法和扫掠。</summary>
    internal static Edge BuildEdge(Vector3 point, Vector2 forward, Vector3 size, float at)
    {
        var motion = ReadMotion(at);
        Vector2 tip = point;
        Vector2 spread = new Vector2(-forward.y, forward.x) * (size.x * motion.Spread);
        Vector2 depth = forward * (size.y * motion.Depth);
        return new Edge(tip, tip - depth * 1.43f - spread * 1.21f, tip - depth * .61f - spread * .73f,
            tip - depth * .33f + spread * .63f, point.z, size.x * motion.Width);
    }

    /// <summary>一条开放的三段折刃，从细长的后端折到最前方，再转到较短的另一端。</summary>
    /// <param name="tip">最前方的折点。</param>
    /// <param name="tail">落后的长端。</param>
    /// <param name="bend">长端内侧的折点。</param>
    /// <param name="shortEnd">较短的另一端。</param>
    /// <param name="height">共同离地高度。</param>
    /// <param name="halfWidth">中段实际半宽。</param>
    internal readonly struct Edge(Vector2 tip, Vector2 tail, Vector2 bend, Vector2 shortEnd, float height, float halfWidth)
    {
        /// <summary>最前方折点在地面上的位置。</summary>
        internal readonly Vector2 Tip = tip;

        /// <summary>每段的轴线与实际厚度，画面和碰撞都取此值。</summary>
        /// <param name="index">从长端到短端的段序。</param>
        internal AbilityCapsule Segment(int index) => index switch
        {
            0 => new AbilityCapsule(0, Lift(tail), Lift(bend), halfWidth * .56f, null),
            1 => new AbilityCapsule(0, Lift(bend), Lift(Tip), halfWidth, null),
            _ => new AbilityCapsule(0, Lift(Tip), Lift(shortEnd), halfWidth * .68f, null)
        };

        /// <summary>用四个折点和最大的半宽包住整条锋线，先快速排除相隔太远的人物。</summary>
        internal Bounds WorldBounds()
        {
            var bounds = new Bounds(Lift(Tip), Vector3.zero);
            bounds.Encapsulate(Lift(tail));
            bounds.Encapsulate(Lift(bend));
            bounds.Encapsulate(Lift(shortEnd));
            bounds.Expand(halfWidth * 2f);
            return bounds;
        }

        /// <summary>将锋线的地面位置放到它的实际高度。</summary>
        /// <param name="point">刃上点的地面坐标。</param>
        private Vector3 Lift(Vector2 point) => new(point.x, point.y, height);
    }
}
