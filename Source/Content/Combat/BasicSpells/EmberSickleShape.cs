using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>同一片弯火的中脊和边沿，供画面与三维接触共用。</summary>
internal static class EmberSickleShape
{
    /// <summary>从身侧暗尾到另一端的翘尖，依次给出横向、弧度、卷高与半厚。</summary>
    private static readonly (float Side, float Bend, float Lift, float HalfWidth)[] Ribs =
    [
        (-1f, -.45f, .25f, .022f),
        (-.73f, -.24f, .10f, .145f),
        (-.36f, .04f, .025f, .268f),
        (.06f, .21f, .045f, .310f),
        (.43f, .15f, .14f, .242f),
        (.77f, -.075f, .28f, .115f),
        (1f, -.35f, .37f, .018f)
    ];

    /// <summary>相邻两根脊之间的凸形轮廓，按真实宽窄相接。</summary>
    private static readonly Vector2[][] Outlines = CreateOutlines();

    /// <summary>出手和最后一个仍能接触的姿态。</summary>
    internal const float ReleaseAt = .105f, ReachAt = .295f;

    /// <summary>推进过程的折点。每段之间的实物顶点沿直线移动。</summary>
    internal static readonly FlamePose[] Motion =
    [
        new(ReleaseAt, .27f, .25f, .45f, .28f, -.21f),
        new(.163f, .67f, .55f, .90f, .75f, -.07f),
        new(.232f, 1.20f, .71f, 1f, 1f, .09f),
        new(ReachAt, 1.69f, .67f, .70f, .80f, .18f)
    ];

    /// <summary>某一拍的前移、张宽、实体厚度、卷高和侧偏。</summary>
    /// <param name="time">该拍在施放内的秒数。</param>
    /// <param name="lead">向前送出的距离。</param>
    /// <param name="span">横向张开的宽度系数。</param>
    /// <param name="swell">火腹的厚度系数。</param>
    /// <param name="roll">翘尖卷起的高度系数。</param>
    /// <param name="drift">弧面整体的侧向偏移。</param>
    internal readonly struct FlamePose(float time, float lead, float span, float swell, float roll, float drift)
    {
        internal readonly float Time = time, Lead = lead, Span = span, Swell = swell, Roll = roll, Drift = drift;

        /// <summary>扩开平面的前送、弧宽和厚度，同时保留近地的接触边。</summary>
        /// <param name="scale">阵位实际形体的倍率。</param>
        internal FlamePose Spread(float scale) => new(Time,
            Lead * scale * Mathf.Lerp(1f, 1.42f, (Lead - .27f) * (scale - 1f)),
            Span * scale * Mathf.Lerp(1f, 3.65f, scale - 1f), Swell * scale, Roll, Drift * scale);

        /// <summary>在已知的两拍之间按进度取同一个实际形体。</summary>
        /// <param name="last">末拍的位置和形体。</param>
        /// <param name="part">在两拍之间的进度。</param>
        internal FlamePose At(FlamePose last, float part) => new(Mathf.Lerp(Time, last.Time, part),
            Mathf.Lerp(Lead, last.Lead, part), Mathf.Lerp(Span, last.Span, part), Mathf.Lerp(Swell, last.Swell, part),
            Mathf.Lerp(Roll, last.Roll, part), Mathf.Lerp(Drift, last.Drift, part));
    }

    /// <summary>脊数与相邻实体段数。</summary>
    internal static int RibCount => Ribs.Length;

    /// <summary>在已知的两个相邻姿态间取样。</summary>
    /// <param name="segment">较晚的姿态编号。</param>
    /// <param name="at">施放后的世界秒数。</param>
    internal static FlamePose Sample(int segment, float at)
    {
        FlamePose first = Motion[segment - 1], last = Motion[segment];
        return first.At(last, Mathf.InverseLerp(first.Time, last.Time, at));
    }

    /// <summary>按弧面的真实地表坐标和离地高度取一根脊的位置。</summary>
    /// <param name="index">从暗尾到翘尖的脊编号。</param>
    /// <param name="pose">当前火弧姿态。</param>
    /// <param name="root">出手世界点及起火高度。</param>
    /// <param name="forward">前送方向。</param>
    /// <param name="side">弧面展开方向。</param>
    /// <param name="rim">从内侧负一至迎风正一。</param>
    /// <param name="face">从底面负一至上面正一。</param>
    internal static Vector3 Point(int index, FlamePose pose, Vector3 root, Vector2 forward, Vector2 side,
        float rim = 0f, float face = 0f)
    {
        var rib = Ribs[index];
        return root + (Vector3)(forward * (pose.Lead + rib.Bend * pose.Span + rim * rib.HalfWidth * pose.Swell) +
            side * (rib.Side * pose.Span + pose.Drift)) + Vector3.forward * (rib.Lift * pose.Roll + face * Depth(pose));
    }

    /// <summary>用与绘制相同的两根脊围出一段有高度的实体。</summary>
    /// <param name="index">较早的一根脊。</param>
    /// <param name="pose">当前火弧姿态。</param>
    /// <param name="root">出手世界点及起火高度。</param>
    /// <param name="forward">前送方向。</param>
    /// <param name="side">弧面展开方向。</param>
    internal static AbilityCapsule Boundary(int index, FlamePose pose, Vector3 root, Vector2 forward, Vector2 side)
    {
        Vector3 start = Point(index, pose, root, forward, side), end = Point(index + 1, pose, root, forward, side);
        Vector3 center = (start + end) * .5f;
        Matrix4x4 frame = Matrix4x4.identity;
        frame.SetColumn(0, (Vector3)forward * pose.Swell);
        frame.SetColumn(1, Vector3.forward * Depth(pose));
        frame.SetColumn(2, (end - start) * .5f);
        frame.SetColumn(3, new Vector4(center.x, center.y, center.z, 1f));
        return new AbilityCapsule(0, center, center, 0f, null, prism: new AbilityPrism(Outlines[index], frame));
    }

    /// <summary>口部压扁时，上下表面也向中间收拢。</summary>
    /// <param name="pose">当前火弧姿态。</param>
    private static float Depth(FlamePose pose) => .14f * pose.Swell;

    /// <summary>为相邻脊建立朝向一致的实体轮廓。</summary>
    private static Vector2[][] CreateOutlines()
    {
        var outlines = new Vector2[Ribs.Length - 1][];
        for (int index = 0; index < outlines.Length; index++)
        {
            float start = Ribs[index].HalfWidth, end = Ribs[index + 1].HalfWidth;
            outlines[index] = [new(-start, -1f), new(start, -1f), new(end, 1f), new(-end, 1f)];
        }
        return outlines;
    }
}
