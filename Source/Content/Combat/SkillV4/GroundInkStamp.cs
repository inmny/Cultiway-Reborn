using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>地格裁切和独立余痕使用自己的地面画布。复用场地笔法，按画布实际密度投影。</summary>
internal sealed class GroundInkStamp
{
    /// <summary>所属地面层独占，写完一处就回用。只在主线程接触画布。</summary>
    private readonly InkLines lines = new();

    /// <summary>在局部原点取样，再将整笔压入已设好裁剪范围的地面层。</summary>
    /// <param name="canvas">所属地面层。</param>
    /// <param name="pixel">画布内的实际脚点。</param>
    /// <param name="density">每地格像素数。</param>
    /// <param name="pattern">材质画法。</param>
    /// <param name="pose">以脚点为原点的数值姿态。</param>
    /// <param name="color">真实材质色阶。</param>
    /// <param name="alpha">整笔退光程度。</param>
    /// <param name="detail">密集地表优先裁掉细节。</param>
    internal void Draw(PixelWorldCanvas canvas, Vector2 pixel, float density, InkPattern pattern,
        in InkPose pose, in Pigment color, float alpha, float detail)
    {
        if (alpha <= .01f) return;
        lines.Marks.Clear();
        lines.Detail = detail;
        pattern(lines, pose, color);
        Vector2 Pixel(Vector2 delta) => pixel + new Vector2(delta.x, -delta.y) * density;
        foreach (var mark in lines.Marks)
        {
            float opacity = mark.Alpha * alpha;
            if (mark.Width == 0)
                canvas.Disc(Pixel(mark.A), mark.B.x * density, mark.B.y * density, mark.Color, opacity);
            else if (mark.Width > 0)
                canvas.Bar(Pixel(mark.A), Pixel(mark.B), mark.Width * density * .5f, mark.Color, opacity);
            else canvas.Triangle(Pixel(mark.A), Pixel(mark.B), Pixel(mark.C), mark.Color, opacity);
        }
    }
}
