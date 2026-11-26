using System;
using System.Collections.Generic;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>用原稿的整像素边缘绘制透明画层，直接交给原版相机。</summary>
internal sealed class PixelWorldCanvas : IDisposable
{
    internal const int Width = 224, Height = 128;
    private static readonly Dictionary<string, Color32> Colors = new();
    private readonly PixelRaster raster;
    private readonly Texture2D texture;
    private readonly Sprite sprite;
    private readonly SpriteRenderer renderer;

    /// <summary>同一个画层可连续重画，寿命与施放一致。</summary>
    internal PixelWorldCanvas(Transform parent, string name, string layer, int order,
        int width = Width, int height = Height, float pixelsPerTile = 8f, Material material = null)
    {
        raster = new PixelRaster(width, height);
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
        if (material != null) renderer.sharedMaterial = material;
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
    internal void Clear() => raster.Clear();

    /// <summary>供逐像素画法写入当前画层，顺序与像素画布一致，从底行开始。</summary>
    internal uint[] Pixels => raster.Pixels;

    /// <summary>提交成品像素，保留透明与阶梯边缘。</summary>
    internal void Publish()
    {
        texture.SetPixelData(raster.Pixels, 0);
        texture.Apply(false);
    }

    /// <summary>回收本次实际创建的图片。</summary>
    public void Dispose()
    {
        if (renderer != null)
        {
            renderer.enabled = false;
            UnityEngine.Object.Destroy(renderer.gameObject);
        }
        UnityEngine.Object.Destroy(sprite);
        UnityEngine.Object.Destroy(texture);
    }

    /// <summary>按整数像素填矩形。</summary>
    internal void Box(float x, float y, float width, float height, string color, float alpha = 1f) =>
        raster.Box(x, y, width, height, ColorOf(color, alpha));

    /// <summary>按行涂出透亮的闭合轮廓。</summary>
    internal void Poly(string color, float alpha, params Vector2[] points) =>
        raster.Polygon(ColorOf(color, alpha), points, static point => point.x, static point => point.y);

    /// <summary>在两点间画出有宽度的实边。</summary>
    internal void Bar(Vector2 a, Vector2 b, float half, string color, float alpha = 1f)
    {
        Vector2 side = new Vector2(a.y - b.y, b.x - a.x).normalized * half;
        Poly(color, alpha, a + side, b + side, b - side, a - side);
    }

    /// <summary>按整数像素填椭圆。</summary>
    internal void Disc(Vector2 at, float rx, float ry, string color, float alpha) =>
        raster.Disc(at.x, at.y, rx, ry, ColorOf(color, alpha));

    /// <summary>画师使用原稿的十六进制色板。</summary>
    private static Rgba32 ColorOf(string key, float opacity)
    {
        if (!Colors.TryGetValue(key, out Color32 color))
        {
            ColorUtility.TryParseHtmlString(key, out Color value);
            Colors.Add(key, color = value);
        }

        color.a = (byte)Mathf.RoundToInt(color.a * Mathf.Clamp01(opacity));
        return new Rgba32(color.r, color.g, color.b, color.a);
    }
}
