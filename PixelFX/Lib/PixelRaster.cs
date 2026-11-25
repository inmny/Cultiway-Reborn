#if PIXELFX_LIBRARY
using System;

namespace PixelFx;

/// <summary>逐帧绘制的像素画布，纵坐标向下，输出为可直接提交的 RGBA 像素。</summary>
public sealed class PixelRaster
{
    private readonly int pixelWidth, pixelHeight;
    private readonly uint[] pixels;
    private float[] edges = new float[128];

    /// <summary>创建可重复清空和上传的像素画布。</summary>
    public PixelRaster(int width, int height)
    {
        pixelWidth = width;
        pixelHeight = height;
        pixels = new uint[width * height];
    }

    /// <summary>当前连续像素底部第一行。上传方在下一次改写前读取。</summary>
    public uint[] Pixels => pixels;

    /// <summary>清空前一次绘制的颜色。</summary>
    public void Clear() => Array.Clear(pixels, 0, pixels.Length);

    /// <summary>按整数像素填一块颜色。</summary>
    public void Box(float x, float y, float width, float height, Rgba32 color)
    {
        int left = (int)Math.Round(x), top = (int)Math.Round(y);
        Rgba32 shade = color;
        int bottom = Math.Min(pixelHeight, top + Math.Max(1, (int)Math.Round(height)));
        int right = left + Math.Max(1, (int)Math.Round(width));
        for (int row = Math.Max(0, top); row < bottom; row++) Span(row, left, right, shade);
    }

    /// <summary>按每行像素中心填绘原稿的闭合轮廓。</summary>
    public void Polygon<T>(Rgba32 color, T[] points, Func<T, float> x, Func<T, float> y)
    {
        if (points.Length < 3) return;
        if (edges.Length < points.Length) Array.Resize(ref edges, points.Length);
        float top = y(points[0]), bottom = top;
        foreach (T point in points)
        {
            top = Math.Min(top, y(point));
            bottom = Math.Max(bottom, y(point));
        }

        for (int row = Math.Max(0, (int)Math.Floor(top)); row < Math.Min(pixelHeight, (int)Math.Ceiling(bottom)); row++)
        {
            int count = 0;
            float scan = row + .5f;
            for (int i = 0, last = points.Length - 1; i < points.Length; last = i++)
            {
                T a = points[last], b = points[i];
                float ay = y(a), by = y(b);
                if ((ay > scan) == (by > scan)) continue;
                float ax = x(a), bx = x(b);
                edges[count++] = ax + (bx - ax) * (scan - ay) / (by - ay);
            }

            Array.Sort(edges, 0, count);
            for (int i = 0; i + 1 < count; i += 2)
                Span(row, (int)Math.Ceiling(edges[i] - .5f), (int)Math.Ceiling(edges[i + 1] - .5f), color);
        }
    }

    /// <summary>在像素画布上以实色边缘画一个椭圆。</summary>
    public void Disc(float x, float y, float rx, float ry, Rgba32 color)
    {
        for (int row = Math.Max(0, (int)Math.Ceiling(y - ry)); row < pixelHeight && row <= y + ry; row++)
        {
            float offset = (row - y) / Math.Max(1f, ry);
            float half = rx * (float)Math.Sqrt(Math.Max(0f, 1f - offset * offset));
            Span(row, (int)Math.Ceiling(x - half), (int)Math.Floor(x + half) + 1, color);
        }
    }

    /// <summary>在一帧里保留重叠半透明像素。</summary>
    private void Span(int y, int left, int right, Rgba32 color)
    {
        if (color.A == 0) return;
        int row = (pixelHeight - 1 - y) * pixelWidth;
        for (int x = Math.Max(0, left); x < Math.Min(pixelWidth, right); x++)
        {
            ref uint pixel = ref pixels[row + x];
            Rgba32 back = new((byte)pixel, (byte)(pixel >> 8), (byte)(pixel >> 16), (byte)(pixel >> 24));
            if (color.A == 255 || back.A == 0)
            {
                pixel = color.Packed;
                continue;
            }

            float front = color.A / 255f;
            float behind = (1f - front) * back.A / 255f;
            float alpha = front + behind;
            pixel = new Rgba32((byte)((front * color.R + behind * back.R) / alpha),
                (byte)((front * color.G + behind * back.G) / alpha),
                (byte)((front * color.B + behind * back.B) / alpha), (byte)(255f * alpha)).Packed;
        }
    }

}
#endif
