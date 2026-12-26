using System.Collections.Generic;
using System;
using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CrawlingBoltCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>地表负责真实宽度和地格裁切，游弧跟随同一段已扫过的路线。</summary>
internal sealed class CrawlingBoltDrawing : IDisposable
{
    /// <summary>每格十二像素，画布能容纳完整路线和脚边的小亮点。</summary>
    private const float Density = WorldSpellBrush.Density;
    private readonly int canvasSize;

    /// <summary>放大时让已走过的电路多留几拍。</summary>
    /// <param name="scale">本拍的尺寸倍率。</param>
    internal static float Trail(float scale) => TrailLife + .52f * InkPatterns.Expansion(scale);

    /// <summary>地面画布及其左下世界坐标。真实接触闪光也留在这一层。</summary>
    private readonly PixelWorldCanvas canvas;
    private Vector2 canvasMin;
    private readonly List<Vector2> strokeData = new();
    private Rect strokeBounds;
    private readonly Func<Vector2, bool> open;
    private readonly int seed;

    /// <summary>沿用原版地表画层的顺序，由人物和地形遮住其背后的线光。</summary>
    internal CrawlingBoltDrawing(Transform root, Func<Vector2, bool> open, int seed, float reachScale)
    {
        this.open = open;
        this.seed = seed;
        canvasSize = CeilToInt(CrawlingBoltCast.Range * Max(1f, reachScale) * Density * .5f + 16) * 2;
        canvas = new PixelWorldCanvas(root, "流雷 · 贴地折线", RenderSortingLayerNames.Objects_4,
            -108, canvasSize, canvasSize, Density);
    }

    /// <summary>把画布贴在原版地图像素格上，避免前沿移动时整张画布跟着抖。</summary>
    /// <param name="centre">画布的世界中心。</param>
    private void PlaceDrawing(Vector2 centre)
    {
        centre = new Vector2(Round(centre.x * Density), Round(centre.y * Density)) / Density;
        canvasMin = centre - Vector2.one * (canvasSize * .5f / Density);
        canvas.Place(centre, false);
    }

    /// <summary>只重画已经走过的折段，从压亮的新线过渡到断开的旧折点。</summary>
    internal void Draw(WorldSpellBrush brush, CrawlingBoltPath path, Vector2 origin, Vector2 forward, float time, float headAt,
        bool released, IReadOnlyList<(Vector3 Point, Vector2 Direction, float At, bool Hurt)> flashes,
        float scale, float height)
    {
        float trailLife = Trail(scale);
        float flashLife = .092f + .14f * InkPatterns.Expansion(scale);
        canvas.Clear();
        strokeData.Clear();
        if (!released)
        {
            origin += Vector2.up * height;
            PlaceDrawing(origin);
            float charge = Mathf.Clamp01(time / ReleaseAt);
            PaintStroke(origin - forward * (.20f - .12f * charge), origin,
                .035f, .055f + .035f * charge, -1, time, time, 0f, 0f);
        }
        else
        {
            PlaceDrawing(path.Centre);
            for (int index = 0; index < CrawlingBoltPath.Segments; index++)
            {
                float knotStart = path.KnotTime(index), knotEnd = path.KnotTime(index + 1);
                float from = Max(knotStart, time - trailLife);
                float to = Min(knotEnd, headAt);
                if (to <= from) continue;
                var first = path.Sample(index, from);
                var last = path.Sample(index, to);
                PaintStroke(first.Point, last.Point, first.Width, last.Width, index, from, to, knotStart, knotEnd);
                brush.Paint(InkPatterns.Discharge, new(first.Point, last.Point - first.Point, default,
                    time, Clamp01((time - to) / trailLife), scale, seed + index, behind: true), Pigment.Arc, 1.8f);
            }
            foreach (var flash in flashes)
            {
                float age = time - flash.At;
                if (age < 0f || age >= flashLife) continue;
                float length = Lerp(.09f, .16f, age / flashLife);
                Vector2 point = flash.Point, side = new(-flash.Direction.y, flash.Direction.x);
                Vector2 chip = point - flash.Direction * length + side * (.055f + .04f * age / flashLife);
                PaintStroke(chip, point, .044f, .088f, flash.Hurt ? -2 : -3, flash.At, flash.At, 0f, 0f);
            }
        }
        if (strokeData.Count > 0)
        {
            if (height <= .035f) canvas.CutTiles(canvasMin + Vector2.one * (canvasSize * .5f / Density), open);
            canvas.SpellInk(PixelSpellInk.CrawlingBolt, strokeBounds, new Vector4(canvasSize, time, seed, ReleaseAt),
                new Vector4(trailLife, flashLife), data: strokeData);
        }
        canvas.Publish();
    }

    /// <summary>逐像素铺开两端圆、沿路变宽的色带，光外缘使用与扫掠相同的半宽。</summary>
    /// <param name="first">要画的这一小段起点。</param>
    /// <param name="last">当前已经扫到的末端。</param>
    /// <param name="startWidth">起点的作用半宽。</param>
    /// <param name="endWidth">末端的作用半宽。</param>
    /// <param name="index">折段编号，负数表示脚边起势或命中闪光。</param>
    /// <param name="from">前沿到达起点的时点。</param>
    /// <param name="to">前沿到达末端的时点。</param>
    private void PaintStroke(Vector2 first, Vector2 last, float startWidth, float endWidth, int index, float from, float to,
        float knotStart, float knotEnd)
    {
        Vector2 start = (first - canvasMin) * Density, end = (last - canvasMin) * Density;
        float padding = Max(startWidth, endWidth) * Density;
        int left = Max(0, FloorToInt(Min(start.x, end.x) - padding));
        int right = Min(canvasSize - 1, FloorToInt(Max(start.x, end.x) + padding));
        int bottom = Max(0, FloorToInt(Min(start.y, end.y) - padding));
        int top = Min(canvasSize - 1, FloorToInt(Max(start.y, end.y) + padding));
        Vector2 delta = end - start;
        float length = delta.magnitude;
        Vector2 direction = length > .0001f ? delta / length : Vector2.right;
        float slope = (endWidth - startWidth) * Density / Max(length, .0001f);
        float shift = slope / Sqrt(Max(.0001f, 1f - slope * slope));
        var bounds = Rect.MinMaxRect(left, canvasSize - 1 - top, right + 1, canvasSize - bottom);
        strokeBounds = strokeData.Count == 0 ? bounds : Rect.MinMaxRect(
            Min(strokeBounds.xMin, bounds.xMin), Min(strokeBounds.yMin, bounds.yMin),
            Max(strokeBounds.xMax, bounds.xMax), Max(strokeBounds.yMax, bounds.yMax));
        strokeData.Add(start);
        strokeData.Add(direction);
        strokeData.Add(new Vector2(length, shift));
        strokeData.Add(new Vector2(startWidth * Density, endWidth * Density));
        strokeData.Add(new Vector2(from, to));
        strokeData.Add(new Vector2(knotStart, knotEnd));
        strokeData.Add(new Vector2(index, 0f));
    }

    public void Dispose() => canvas.Dispose();
}
