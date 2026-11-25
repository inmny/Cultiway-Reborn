#if PIXELFX_LIBRARY
using System;
using System.Numerics;

namespace PixelFx.Cultiway;

/// <summary>原版像素战技的压身、送势和二维轮廓采样。</summary>
public static class MartialBodyArt
{
    /// <summary>依据已确认的动作时钟取样，不影响实际动作和接触。</summary>
    /// <param name="age">动作已过世界秒数。</param><param name="release">出手时刻。</param>
    /// <param name="until">作用结束时刻。</param><param name="duration">全身动作时长。</param>
    public static Vector2 Strike(float age, float release, float until, float duration)
    {
        float change = Math.Min(.045f, release * .32f);
        float windup = release - change;
        float peak = release + Math.Min(.035f, (until - release) * .45f);
        if (age < windup) return Vector2.Lerp(Vector2.Zero, new Vector2(-.22f, -.14f), Ease(age, 0f, windup));
        if (age < peak) return Vector2.Lerp(new Vector2(-.22f, -.14f), new Vector2(.24f, .19f), Ease(age, windup, peak));
        float recoil = Math.Min(duration, Math.Max(peak + .06f, until));
        if (age < recoil) return Vector2.Lerp(new Vector2(.24f, .19f), new Vector2(.03f, -.065f), Ease(age, peak, recoil));
        return Vector2.Lerp(new Vector2(.03f, -.065f), Vector2.Zero, Ease(age, recoil, duration));
    }

    /// <summary>被抬起时蜷身，接近翻平时展开身体边缘，抓点附近由宿主固定。</summary>
    /// <param name="turn">从直立到翻平的程度。</param>
    public static Vector2 Tumble(float turn) => new(.14f * turn, -.25f * turn);

    /// <summary>把同一行的像素就近采样进变形后的二维轮廓。</summary>
    /// <param name="image">实际人物或物品图片。</param><param name="canvas">原版像素画布。</param>
    /// <param name="x">原图行起点。</param><param name="y">原图行号。</param><param name="width">原图行宽。</param>
    /// <param name="lowerLeft">左下角。</param><param name="lowerRight">右下角。</param>
    /// <param name="upperLeft">左上角。</param><param name="upperRight">右上角。</param>
    public static void Strip(PixelImage image, PixelSurface canvas, int x, int y, int width,
        Vector2 lowerLeft, Vector2 lowerRight, Vector2 upperLeft, Vector2 upperRight)
    {
        Triangle(lowerLeft, lowerRight, upperLeft, 0, width, 0);
        Triangle(upperRight, upperLeft, lowerRight, width, 0, width);

        void Triangle(Vector2 a, Vector2 b, Vector2 c, int u0, int u1, int u2)
        {
            Vector2 ab = b - a, ac = c - a;
            float area = Cross(ab, ac);
            if (Math.Abs(area) < .0001f) return;
            int left = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X))));
            int right = Math.Min(canvas.Width, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
            int bottom = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y))));
            int top = Math.Min(canvas.Height, (int)Math.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
            for (int py = bottom; py < top; py++)
            for (int px = left; px < right; px++)
            {
                Vector2 point = new Vector2(px + .5f, py + .5f) - a;
                float u = Cross(point, ac) / area, v = Cross(ab, point) / area;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                int sample = Math.Max(0, Math.Min(width - 1, (int)(u0 + (u1 - u0) * u + (u2 - u0) * v)));
                Rgba32 color = image.Get(x + sample, y);
                if (color.A != 0) canvas.Set(px, py, color);
            }
        }
    }

    /// <summary>两条像素平面向量的带方向面积。</summary>
    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    /// <summary>相邻关键姿态之间缓入缓出。</summary>
    private static float Ease(float age, float start, float end)
    {
        float time = PixelMotion.Clamp01((age - start) / Math.Max(.0001f, end - start));
        return time * time * (3f - 2f * time);
    }
}
#endif
