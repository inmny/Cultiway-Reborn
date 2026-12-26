using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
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
    internal bool Paint(InkPattern pattern, in InkPose pose, in Pigment color, float margin = .4f) =>
        Cast.Batch?.Ink.Add(this, pattern, pose, color, margin) == true;

    /// <summary>按从接触开始的时间播放。跳过画面不影响真实寿命。</summary>
    internal void After(InkPattern pattern, in InkPose pose, in Pigment color, float duration, float margin = 1f) =>
        (echoes ??= new()).Add(new(pattern, pose, color, elapsed, duration, margin));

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

    /// <summary>以本地坐标和实际两轴裁剪。独立预览使用自己的窗口，不查主图镜头。</summary>
    internal bool Visible(in InkPose pose, float margin, out float detail)
    {
        detail = 1f;
        if (canvas.IsPreview) return true;
        if (root == null || !root.gameObject.activeInHierarchy) return false;
        Camera camera = World.world.camera;
        if (camera == null) return false;
        Vector2 centre = (Vector2)camera.transform.position - (Cast.Local == null ? Vector2.zero : (Vector2)root.position);
        float half = camera.orthographicSize;
        float density = camera.pixelHeight / (2 * half);
        detail = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, 18, density));
        return Mathf.Abs(pose.At.x - centre.x) <= half * camera.aspect + Mathf.Abs(pose.X.x) + Mathf.Abs(pose.Y.x) + Mathf.Abs(pose.Extrusion.x) + margin &&
               Mathf.Abs(pose.At.y - centre.y) <= half + Mathf.Abs(pose.X.y) + Mathf.Abs(pose.Y.y) + Mathf.Abs(pose.Extrusion.y) + margin;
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
