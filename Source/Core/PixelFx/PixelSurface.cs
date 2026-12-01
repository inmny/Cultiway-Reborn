using System;
using System.Collections.Generic;
using System.Numerics;

namespace PixelFx;

/// <summary>像素使用非预乘的颜色，透明像素由宿主跳过。</summary>
public readonly struct Rgba32
{
    /// <summary>红、绿、蓝与不透明度。</summary>
    public readonly byte R, G, B, A;

    /// <summary>创建一个像素颜色。</summary>
    public Rgba32(byte r, byte g, byte b, byte a = 255)
    {
        R = r;
        G = g;
        B = b;
        A = a;
    }

    /// <summary>从暗部向亮部过渡，适用于离散色阶。</summary>
    public static Rgba32 Mix(Rgba32 a, Rgba32 b, float amount)
    {
        float t = PixelMotion.Clamp01(amount);
        byte Channel(byte x, byte y) => (byte)(x + (y - x) * t + .5f);
        return new Rgba32(Channel(a.R, b.R), Channel(a.G, b.G), Channel(a.B, b.B), Channel(a.A, b.A));
    }

    /// <summary>更换透明度，原色保留。</summary>
    public Rgba32 WithAlpha(byte alpha) => new(R, G, B, alpha);

    /// <summary>用于同色像素合并。</summary>
    public uint Packed => (uint)R | (uint)G << 8 | (uint)B << 16 | (uint)A << 24;
}

/// <summary>整数像素区域，原点位于画布左下。</summary>
public readonly struct PixelRect
{
    /// <summary>左下坐标与大小。</summary>
    public readonly int X, Y, Width, Height;

    /// <summary>创建像素区域。</summary>
    public PixelRect(int x, int y, int width, int height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }
}

/// <summary>可以逐像素写入的画布，与游戏和绘制设备无关。</summary>
public sealed class PixelSurface
{
    /// <summary>底层像素按行存放。</summary>
    private readonly Rgba32[] pixels;

    /// <summary>画布像素宽度。</summary>
    public int Width { get; }

    /// <summary>画布像素高度。</summary>
    public int Height { get; }

    /// <summary>创建一块空白画布。</summary>
    public PixelSurface(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        pixels = new Rgba32[checked(width * height)];
    }

    /// <summary>清除上一帧的像素。</summary>
    public void Clear() => Array.Clear(pixels, 0, pixels.Length);

    /// <summary>写入画布内的一点，画布之外直接裁切。</summary>
    public void Set(int x, int y, Rgba32 color)
    {
        if ((uint)x < Width && (uint)y < Height) pixels[y * Width + x] = color;
    }

    /// <summary>读回画布内一格，可直接上传当前画面而无需复制画布。</summary>
    /// <param name="x">左起像素位置。</param><param name="y">下起像素位置。</param>
    public Rgba32 Get(int x, int y) => pixels[y * Width + x];

    /// <summary>整块使用一种颜色。</summary>
    public void Fill(PixelRect bounds, Rgba32 color)
    {
        int left = Math.Max(0, bounds.X), right = Math.Min(Width, bounds.X + bounds.Width);
        int top = Math.Min(Height, bounds.Y + bounds.Height);
        for (int y = Math.Max(0, bounds.Y); y < top; y++)
        for (int x = left; x < right; x++)
            pixels[y * Width + x] = color;
    }

    /// <summary>由作者的函数逐像素生成颜色。返回空值可保留底层。</summary>
    public void Shade(PixelRect bounds, Func<int, int, Rgba32?> sample)
    {
        int left = Math.Max(0, bounds.X), right = Math.Min(Width, bounds.X + bounds.Width);
        int top = Math.Min(Height, bounds.Y + bounds.Height);
        for (int y = Math.Max(0, bounds.Y); y < top; y++)
        for (int x = left; x < right; x++)
        {
            Rgba32? color = sample(x, y);
            if (color.HasValue) pixels[y * Width + x] = color.Value;
        }
    }

    /// <summary>按像素中心填充闭合轮廓，保留清晰的阶梯边缘。</summary>
    public void Polygon(Rgba32 color, params Vector2[] points)
    {
        if (points.Length < 3) return;
        float bottom = points[0].Y, top = bottom;
        foreach (Vector2 point in points)
        {
            bottom = Math.Min(bottom, point.Y);
            top = Math.Max(top, point.Y);
        }

        var edges = new float[points.Length];
        for (int y = Math.Max(0, (int)Math.Floor(bottom)); y < Math.Min(Height, (int)Math.Ceiling(top)); y++)
        {
            int count = 0;
            float line = y + .5f;
            for (int i = 0, last = points.Length - 1; i < points.Length; last = i++)
            {
                Vector2 a = points[last], b = points[i];
                if ((a.Y > line) == (b.Y > line)) continue;
                edges[count++] = PixelMotion.Lerp(a.X, b.X, (line - a.Y) / (b.Y - a.Y));
            }

            Array.Sort(edges, 0, count);
            for (int i = 0; i + 1 < count; i += 2)
            {
                int left = (int)Math.Ceiling(edges[i] - .5f);
                int right = (int)Math.Ceiling(edges[i + 1] - .5f);
                Fill(new PixelRect(left, y, right - left, 1), color);
            }
        }
    }

    /// <summary>把这次的画面固定下来，之后修改画布不会影响它。</summary>
    public PixelImage Capture() => new(Width, Height, pixels);
}

/// <summary>可由多个显示入口共读的一张像素图。</summary>
public sealed class PixelImage
{
    /// <summary>已固定的像素。</summary>
    private readonly uint[] pixels;

    /// <summary>图像像素宽度。</summary>
    public int Width { get; }

    /// <summary>图像像素高度。</summary>
    public int Height { get; }

    /// <summary>把素材颜色固定成显卡需要的格式。</summary>
    internal PixelImage(int width, int height, Rgba32[] pixels)
    {
        Width = width;
        Height = height;
        this.pixels = new uint[pixels.Length];
        for (int i = 0; i < pixels.Length; i++) this.pixels[i] = pixels[i].Packed;
    }

    /// <summary>读取图像内一点。</summary>
    public Rgba32 Get(int x, int y)
    {
        uint pixel = pixels[y * Width + x];
        return new Rgba32((byte)pixel, (byte)(pixel >> 8), (byte)(pixel >> 16), (byte)(pixel >> 24));
    }

    /// <summary>将素材的原始颜色交给共用着色器。</summary>
    internal void CopyPackedPixels(List<uint> output) => output.AddRange(pixels);
}
