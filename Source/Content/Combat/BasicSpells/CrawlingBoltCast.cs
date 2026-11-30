using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>往点选方向推出一道贴地折雷，只有前沿经过时会接触敌人。</summary>
/// <param name="order">本次施放的倍率、伤害归属和地块许可。</param>
/// <param name="reachScale">地面折雷行程与半宽的倍率。</param>
/// <param name="appearance">折雷竖脊的大小与生长时长。</param>
/// <param name="sharedTargets">启用整阵去重时，各拍共用的受击记录。</param>
internal static partial class CrawlingBoltCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CrawlingBolt", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
;

    /// <summary>供基础法术登记的编号、灵力消耗和最大前缘距离。</summary>
    internal const string AbilityId = "basic.crawling_bolt";
    internal const float Cost = 6f, Range = 6f;

    /// <summary>出手时点、分段走完后的最晚余光寿命和单次基础雷伤。</summary>
    internal const float ReleaseAt = .09f, TrailLife = .19f, BaseDamage = 16f;

    /// <summary>贴地前沿最宽处的半径，单位为地块。</summary>
    internal const float HalfWidth = .22f;

    /// <summary>把贴地前沿交给已有连续扫掠。圆芯落在离地一个半径处，底缘贴着地面。</summary>
    /// <param name="point">前沿实际经过的地图位置。</param>
    /// <param name="width">前沿的半宽。</param>
    internal static AbilityCapsule Front(Vector2 point, float width)
    {
        Vector3 centre = new(point.x, point.y, width);
        return new AbilityCapsule(0, centre, centre, width, null);
    }
}

internal sealed class CrawlingBoltPath
{
    private static readonly (float At, float Ahead, float Across, float Width)[] Knots =
    [
        (0f, 0f, 0f, 0f),
        (.042f, .68f, .05f, .15f),
        (.088f, 1.38f, -.26f, CrawlingBoltCast.HalfWidth),
        (.136f, 2.07f, .31f, .15f),
        (.174f, 2.64f, -.29f, CrawlingBoltCast.HalfWidth),
        (.216f, 3.35f, -.11f, .14f),
        (.252f, 4.08f, .30f, .20f),
        (.306f, 4.83f, -.27f, .15f),
        (.360f, CrawlingBoltCast.Range - CrawlingBoltCast.HalfWidth, 0f, CrawlingBoltCast.HalfWidth)
    ];

    private readonly Vector2[] points = new Vector2[Knots.Length];
    private float width;
    private float length;
    internal static int Segments => Knots.Length - 1;
    internal Vector2 Centre { get; private set; }
    internal Vector2 End => points[^1];
    internal float EndAt => KnotTime(Segments);

    internal void Set(Vector2 origin, Vector2 forward, int seed, float width, float length)
    {
        this.width = width;
        this.length = length;
        Centre = origin + forward * (CrawlingBoltCast.Range * .5f * length);
        Vector2 side = new(-forward.y, forward.x);
        float handedness = (seed & 1) == 0 ? 1f : -1f;
        for (int index = 0; index < points.Length; index++)
        {
            var knot = Knots[index];
            float bend = knot.Across * handedness * Mathf.Lerp(.84f, 1.12f, PixelMotion.Noise(seed, index));
            points[index] = origin + forward * (knot.Ahead * length) + side * (bend * width);
        }
    }

    internal float KnotTime(int index) => CrawlingBoltCast.ReleaseAt + Knots[index].At * length;

    internal (Vector2 Point, float Width) Sample(int index, float at)
    {
        float part = Mathf.InverseLerp(KnotTime(index), KnotTime(index + 1), at);
        return (Vector2.Lerp(points[index], points[index + 1], part),
            Mathf.Lerp(Knots[index].Width, Knots[index + 1].Width, part) * width);
    }
}
