using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>将离地画面按世界坐标分块，只重画进入镜头的部分。</summary>
internal sealed class PixelWorldSections(Transform root, string name, string layer, int order) : IDisposable
{
    private const int Side = 128, PreferredDensity = 8;
    private readonly List<PixelWorldCanvas> canvases = new();
    private readonly Dictionary<Vector2Int, Section> visible = new();
    private Rect view;
    private int used, previous;
    private float density, span;

    /// <summary>拉远后让细纹渐隐，仍沿同一套世界坐标取样。</summary>
    internal float Detail { get; private set; }

    internal void Begin(Camera camera)
    {
        visible.Clear();
        used = 0;
        float halfHeight = camera.orthographicSize;
        float halfWidth = halfHeight * camera.aspect;
        Vector2 centre = camera.transform.position;
        float screenDensity = camera.pixelHeight / (2f * halfHeight);
        Detail = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 17f, screenDensity));
        float step = Mathf.Max(1f, Mathf.Pow(2f, Mathf.Floor(Mathf.Log(PreferredDensity / screenDensity, 2f))));
        density = PreferredDensity / step;
        span = Side / density;
        view = Rect.MinMaxRect(centre.x - halfWidth, centre.y - halfHeight, centre.x + halfWidth, centre.y + halfHeight);
    }

    /// <summary>一块可见画布可接收多段相邻的形体，画布边缘沿同一张世界像素网对齐。</summary>
    internal void Paint(Rect area, Action<Section> paint)
    {
        if (!area.Overlaps(view)) return;
        int left = Mathf.FloorToInt(Mathf.Max(view.xMin, area.xMin) / span);
        int right = Mathf.CeilToInt(Mathf.Min(view.xMax, area.xMax) / span);
        int bottom = Mathf.FloorToInt(Mathf.Max(view.yMin, area.yMin) / span);
        int top = Mathf.CeilToInt(Mathf.Min(view.yMax, area.yMax) / span);
        for (int row = bottom; row < top; row++)
        for (int column = left; column < right; column++)
        {
            var key = new Vector2Int(column, row);
            if (!visible.TryGetValue(key, out Section section))
            {
                if (used == canvases.Count)
                    canvases.Add(new PixelWorldCanvas(root, name, layer, order, Side, Side, PreferredDensity));
                PixelWorldCanvas canvas = canvases[used++];
                Vector2 corner = (Vector2)key * span;
                canvas.Place(corner + Vector2.one * (span * .5f), false);
                canvas.SetWorldScale(PreferredDensity / density);
                canvas.Clear();
                section = new Section(canvas, new Rect(corner, Vector2.one * span), density);
                visible.Add(key, section);
            }
            paint(section);
        }
    }

    /// <summary>等相邻轮廓拼好后，再以同一套世界坐标描出表面纹理。</summary>
    internal void Shade(Action<Section> paint)
    {
        foreach (Section section in visible.Values) paint(section);
    }

    internal void Publish()
    {
        for (int index = 0; index < used; index++) canvases[index].Publish();
        for (int index = used; index < previous; index++) canvases[index].Hide();
        previous = used;
    }

    public void Dispose()
    {
        foreach (PixelWorldCanvas canvas in canvases) canvas.Dispose();
    }

    /// <summary>把世界位置换成这一小块画布里的像素位置。</summary>
    internal readonly struct Section(PixelWorldCanvas canvas, Rect world, float density)
    {
        internal readonly PixelWorldCanvas Canvas = canvas;
        internal readonly Rect World = world;
        internal readonly float Density = density;
        internal const int Pixels = Side;

        internal Vector2 Pixel(Vector2 point) =>
            new((point.x - World.xMin) * Density, (World.yMax - point.y) * Density);
    }
}
