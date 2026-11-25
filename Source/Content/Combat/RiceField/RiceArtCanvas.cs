using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.Combat.RiceField;

/// <summary>用原稿的整像素边缘绘制透明画层，直接交给原版相机。</summary>
internal sealed class RiceArtCanvas : IDisposable
{
    internal const int Width = 224, Height = 128;
    private static readonly Dictionary<string, Color32> Colors = new();
    private readonly Color32[] pixels;
    private readonly int pixelWidth, pixelHeight;
    private readonly float[] edges = new float[128];
    private readonly Texture2D texture;
    private readonly Sprite sprite;
    private readonly SpriteRenderer renderer;

    /// <summary>同一个画层可连续重画，寿命与施放一致。</summary>
    internal RiceArtCanvas(Transform parent, string name, string layer, int order,
        int width = Width, int height = Height, float pixelsPerTile = 8f)
    {
        pixelWidth = width;
        pixelHeight = height;
        pixels = new Color32[width * height];
        texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), pixelsPerTile,
            0, SpriteMeshType.FullRect);
        var node = new GameObject(name);
        node.transform.SetParent(parent, false);
        renderer = node.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerName = layer;
        renderer.sortingOrder = order;
    }

    /// <summary>将画布中心固定在本次实际施放的地图位置。</summary>
    internal void Place(Vector2 center, bool mirror)
    {
        renderer.transform.position = new Vector3(center.x, center.y, 0f);
        renderer.flipX = mirror;
    }

    /// <summary>开启新一帧的透明画布。</summary>
    internal void Clear() => Array.Clear(pixels, 0, pixels.Length);

    /// <summary>提交成品像素，保留透明与阶梯边缘。</summary>
    internal void Publish()
    {
        texture.SetPixels32(pixels);
        texture.Apply(false);
    }

    /// <summary>回收本次实际创建的图片。</summary>
    public void Dispose()
    {
        UnityEngine.Object.Destroy(sprite);
        UnityEngine.Object.Destroy(texture);
    }

    /// <summary>按整数像素填一块颜色。</summary>
    internal void Box(float x, float y, float width, float height, string color, float alpha = 1f)
    {
        int left = Mathf.RoundToInt(x), top = Mathf.RoundToInt(y);
        Color32 shade = ColorOf(color, alpha);
        int bottom = Mathf.Min(pixelHeight, top + Mathf.Max(1, Mathf.RoundToInt(height)));
        int right = left + Mathf.Max(1, Mathf.RoundToInt(width));
        for (int row = Mathf.Max(0, top); row < bottom; row++) Span(row, left, right, shade);
    }

    /// <summary>按每行像素中心填绘原稿的闭合轮廓。</summary>
    internal void Poly(string color, float alpha, params Vector2[] points)
    {
        float top = points[0].y, bottom = top;
        foreach (Vector2 point in points)
        {
            top = Mathf.Min(top, point.y);
            bottom = Mathf.Max(bottom, point.y);
        }

        Color32 shade = ColorOf(color, alpha);
        for (int y = Mathf.Max(0, Mathf.FloorToInt(top)); y < Mathf.Min(pixelHeight, Mathf.CeilToInt(bottom)); y++)
        {
            int count = 0;
            float scan = y + .5f;
            for (int i = 0, last = points.Length - 1; i < points.Length; last = i++)
            {
                Vector2 a = points[last], b = points[i];
                if ((a.y > scan) == (b.y > scan)) continue;
                edges[count++] = a.x + (b.x - a.x) * (scan - a.y) / (b.y - a.y);
            }

            Array.Sort(edges, 0, count);
            for (int i = 0; i + 1 < count; i += 2)
                Span(y, Mathf.CeilToInt(edges[i] - .5f), Mathf.CeilToInt(edges[i + 1] - .5f), shade);
        }
    }

    /// <summary>用闭合楔面连接两点，宽度随实际来势变化。</summary>
    internal void Bar(Vector2 a, Vector2 b, float half, string color, float alpha = 1f)
    {
        Vector2 normal = new Vector2(a.y - b.y, b.x - a.x).normalized * half;
        Poly(color, alpha, a + normal, b + normal, b - normal, a - normal);
    }

    /// <summary>层叠的整像素椭圆用于脚下投影和瞬时亮芯。</summary>
    internal void Disc(Vector2 at, float rx, float ry, string color, float alpha)
    {
        Color32 shade = ColorOf(color, alpha);
        for (int y = Mathf.Max(0, Mathf.CeilToInt(at.y - ry)); y < pixelHeight && y <= at.y + ry; y++)
        {
            float offset = (y - at.y) / Mathf.Max(1f, ry);
            float half = rx * Mathf.Sqrt(Mathf.Max(0f, 1f - offset * offset));
            Span(y, Mathf.CeilToInt(at.x - half), Mathf.FloorToInt(at.x + half) + 1, shade);
        }
    }

    /// <summary>在一帧里保留重叠半透明像素。</summary>
    private void Span(int y, int left, int right, Color32 color)
    {
        if (color.a == 0) return;
        int row = (pixelHeight - 1 - y) * pixelWidth;
        for (int x = Mathf.Max(0, left); x < Mathf.Min(pixelWidth, right); x++)
        {
            ref Color32 back = ref pixels[row + x];
            if (color.a == 255 || back.a == 0)
            {
                back = color;
                continue;
            }

            float front = color.a / 255f;
            float behind = (1f - front) * back.a / 255f;
            float alpha = front + behind;
            back = new Color32((byte)((front * color.r + behind * back.r) / alpha),
                (byte)((front * color.g + behind * back.g) / alpha),
                (byte)((front * color.b + behind * back.b) / alpha), (byte)(255f * alpha));
        }
    }

    /// <summary>画师使用原稿的十六进制色板。</summary>
    private static Color32 ColorOf(string key, float opacity)
    {
        if (!Colors.TryGetValue(key, out Color32 color))
        {
            ColorUtility.TryParseHtmlString(key, out Color value);
            Colors.Add(key, color = value);
        }

        color.a = (byte)Mathf.RoundToInt(color.a * Mathf.Clamp01(opacity));
        return color;
    }
}
