using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellBrush
{
    /// <summary>只记一拍已确认的触点。不持有原始人物或世界对象。</summary>
    private readonly struct Echo(InkPattern pattern, InkPose pose, Pigment color, float at, float duration, float margin)
    {
        internal readonly InkPattern Pattern = pattern;
        internal readonly InkPose Pose = pose;
        internal readonly Pigment Color = color;
        internal readonly float At = at, Duration = duration, Margin = margin;
    }

    /// <summary>仅有余势的施放才需要这张表。</summary>
    private List<Echo> echoes;

    /// <summary>将本拍的局部坐标交给所属场地，施法源只负责确定出口。</summary>
    internal bool Paint(InkPattern pattern, in InkPose pose, in Pigment color, float margin = .4f, bool decoration = false) =>
        Cast.Batch?.Ink.Add(this, pattern, pose, color, margin, decoration) == true;

    /// <summary>滚动实体统一用已走距离限制成形半径，岩面、地影和尾尘使用同一落脚点。</summary>
    /// <param name="frame">本拍真实位置和朝向。</param>
    /// <param name="distance">已经滚过的路程。</param>
    /// <param name="limit">包含实际规模的半径上限。</param>
    /// <param name="surface">翻动表面的画法。</param>
    internal void RollingRock(in SpellFrame frame, float distance, float limit, InkPattern surface)
    {
        float radius = Mathf.Min(distance, limit);
        if (radius <= .01f) return;
        Vector2 foot = InkPose.Project(frame.Position);
        var pose = new InkPose(foot + Vector2.up * (radius * HeightProjection),
            Vector2.right * radius, Vector2.up * radius, frame.Age,
            distance / radius * (frame.Forward.x < 0 ? -1 : 1), frame.DetailScale, Seed + frame.Seed, frame.Forward);
        if (!Paint(surface, pose, Pigment.Rock, radius + 1f)) return;
        if (Config.shadows_active) Shade.Shadow(frame.Position, radius, radius * .56f);
        Paint(InkPatterns.Wake, new(foot, -frame.Forward, frame.Side, frame.Age, 0, radius, pose.Seed),
            Pigment.Rock, radius + 1f, decoration: true);
    }

    /// <summary>本拍结算时距真实触点的秒数。</summary>
    internal float FeedbackAge;

    /// <summary>按从接触开始的时间播放。跳过画面不影响真实寿命。</summary>
    internal void After(InkPattern pattern, in InkPose pose, in Pigment color, float duration, float margin = 1f, float age = 0)
    {
        if (age < duration) (echoes ??= new()).Add(new(pattern, pose, color, elapsed - age, duration, margin));
    }

    /// <summary>按当前时点还原持续中的余势，过期不补播。</summary>
    private void DrawEchoes()
    {
        if (echoes == null) return;
        for (int i = 0; i < echoes.Count;)
        {
            Echo echo = echoes[i];
            float age = elapsed - echo.At;
            if (age >= echo.Duration)
            {
                echoes.RemoveAt(i);
                continue;
            }
            InkPose pose = echo.Pose;
            Paint(echo.Pattern, new(pose.At, pose.X, pose.Y, pose.Time + age, age / echo.Duration, pose.Scale, pose.Seed, pose.Extrusion),
                echo.Color, echo.Margin);
            i++;
        }
    }

    /// <summary>演武使用自己的画框。其它场地在主线程确认是否可见，再使用本拍固定的镜头。</summary>
    internal bool Visible(SpellInkBatch batch, in InkPose pose, float margin, out float detail)
    {
        detail = 1f;
        if (canvas.IsPreview) return true;
        return root != null && root.gameObject.activeInHierarchy &&
            batch.InView(pose, Cast.Local == null ? Vector2.zero : (Vector2)root.position, margin, out detail);
    }

    /// <summary>已有世界画布共用像素原点，三角形按原顺序写入，避免每个面临时建数组。</summary>
    internal void Apply(InkLines lines)
    {
        if (Cast.Ended) return;
        foreach (var mark in lines.Marks)
        {
            var layer = mark.Rear ? RearSurface : canvas;
            Vector2 a = Pixel(mark.A);
            if (mark.Width == 0)
                layer.Disc(a, mark.B.x * Density, mark.B.y * Density, mark.Color, mark.Alpha);
            else if (mark.Width > 0)
                layer.Bar(a, Pixel(mark.B), mark.Width * Density * .5f, mark.Color, mark.Alpha);
            else layer.Triangle(a, Pixel(mark.B), Pixel(mark.C), mark.Color, mark.Alpha);
        }
        behind?.Surface.Publish();
    }
}
