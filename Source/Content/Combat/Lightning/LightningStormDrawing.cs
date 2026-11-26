using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.Lightning;

/// <summary>天鼓的上空云层共用实际落点，两波在同一片云里先放电再聚压。</summary>
internal sealed class LightningStormDrawing : IDisposable
{
    private const float Density = 9f;
    private readonly PixelWorldCanvas sky;
    private readonly IReadOnlyList<LightningPoint> points;
    private readonly Vector2[] outlets;
    private readonly Vector2[] silhouette = new Vector2[24];
    private readonly Vector2 centre, first, second;
    private readonly Vector2Int size;
    private readonly float firstAt;
    private readonly int seed;

    /// <summary>已锁定的第二波时点，缺少第二波时是第一波时点。</summary>
    internal float SecondAt { get; }

    /// <summary>云口取实际雷柱在高处的坐标，画布只覆盖本次上空需要的区域。</summary>
    internal LightningStormDrawing(Transform parent, IReadOnlyList<LightningPoint> points, float height, float windup)
    {
        this.points = points;
        firstAt = SecondAt = windup;
        seed = points[0].Seed;
        outlets = new Vector2[points.Count];
        Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
        Vector2 lowerOutlet = Vector2.positiveInfinity;
        int firstCount = 0, secondCount = 0;
        for (int i = 0; i < points.Count; i++)
        {
            LightningPoint point = points[i];
            Vector2 position = outlets[i] = point.Centre + Vector2.up * (height * .83f);
            low = Vector2.Min(low, position);
            high = Vector2.Max(high, position);
            if (point.At > firstAt)
            {
                second += position;
                if (position.y < lowerOutlet.y) lowerOutlet = position;
                secondCount++;
                SecondAt = point.At;
            }
            else
            {
                first += position;
                firstCount++;
            }
        }

        centre = (low + high) * .5f;
        first = firstCount == 0 ? centre : first / firstCount;
        second = secondCount == 0 ? first : Vector2.Lerp(second / secondCount, lowerOutlet, .48f);
        size = new Vector2Int(CeilToInt((high.x - low.x + 16f) * Density),
            CeilToInt((high.y - low.y + 12f) * Density));
        sky = new PixelWorldCanvas(parent, "天鼓 · 云底", RenderSortingLayerNames.EffectsTop_5, 0, size.x, size.y, Density);
        sky.Place(centre, false);
    }

    /// <summary>第一波照亮云底，间拍冷下去并压向另两个上空出口，第二波放开后整片退去。</summary>
    internal void Draw(float time, float interruptedAt)
    {
        float form = Ease(firstAt - .76f, firstAt - .32f, time);
        if (form <= 0f) return;
        float firstFlash = float.PositiveInfinity, secondFlash = float.PositiveInfinity;
        foreach (LightningPoint point in points)
        {
            if (point.Flashed < 0f || point.GroundFraction <= 0f && point.Shields.Count == 0) continue;
            if (point.At > firstAt) secondFlash = Min(secondFlash, point.Flashed);
            else firstFlash = Min(firstFlash, point.Flashed);
        }

        float opened = Pulse(time - firstFlash, .045f, .16f);
        float released = Pulse(time - secondFlash, .066f, .24f);
        float passing = SecondAt > firstAt ? Ease(firstAt + .085f, SecondAt - .07f, time) : 0f;
        float compress = passing * (1f - Ease(SecondAt, SecondAt + .12f, time));
        float gone = interruptedAt >= 0f ? Ease(interruptedAt, interruptedAt + .17f, time)
            : Ease(SecondAt + .15f, SecondAt + .42f, time);
        float mass = form * (1f - gone);
        sky.Clear();

        // 连成一片的上缘留在高处，底部的亮面和起伏随两波之间的聚压移动。
        Vector2 roll = Vector2.Lerp(first, second, passing);
        Vector2 lid = centre + Vector2.up * (1.55f + released * .38f);
        float reach = size.x * .37f;
        Vector2 top = Pixel(lid);
        Bank(top, reach, 2.18f * Density, "#283049", mass * .89f, seed);
        for (int i = 0; i < 5; i++)
        {
            float spread = reach * .27f;
            Vector2 crest = top + new Vector2((i - 2f) * reach * .37f, -Density * (.63f + PixelMotion.Noise(seed, i + 16) * .9f));
            Bank(crest, spread, Density * (1.2f + PixelMotion.Noise(seed, i + 31) * .8f),
                "#414b66", mass * .79f, seed + i * 13 + 11);
            Bank(crest - new Vector2(spread * .18f, Density * .58f), spread * .65f, Density * .77f,
                "#5a637b", mass * .45f, seed + i * 13 + 12);
        }

        for (int i = 0; i < points.Count; i++)
        {
            LightningPoint point = points[i];
            bool later = point.At > firstAt;
            float pressure = later ? Lerp(.82f, 1.17f, compress) : Lerp(1f, .84f, passing);
            float scatter = later ? released : opened;
            float drift = (PixelMotion.Noise(seed, i + 78) - .5f) * (2f + scatter * 10f);
            Vector2 cloud = Pixel(outlets[i]) + new Vector2(drift, -Density * .48f - scatter * 2.5f);
            float spread = (3.8f + scatter * .65f) * Density * pressure;
            float depth = (1.48f + scatter * .34f) * Density * pressure;
            Vector2 shoulder = Vector2.Lerp(cloud, top, .43f);
            Bank(shoulder, spread * 1.16f, depth * 1.35f, "#39435d", mass * .83f, point.Seed + 14);
            Bank(cloud, spread, depth, "#2c354f", mass * .93f, point.Seed);
            Bank(cloud - new Vector2(spread * .18f, depth * .40f), spread * .79f, depth * .75f,
                "#4a5670", mass * .76f, point.Seed + 8);

            float charge = later ? compress * .91f : Ease(firstAt - .23f, firstAt, time) * (1f - passing) * .32f;
            float flash = point.Flashed < 0f || point.GroundFraction <= 0f && point.Shields.Count == 0 ? 0f
                : Pulse(time - point.Flashed, .05f, .20f);
            Vector2 lip = Pixel(outlets[i]) + new Vector2(0f, depth * .27f - flash * 3f);
            Bank(lip, spread * (.67f + flash * .17f), depth * (.28f + flash * .28f),
                "#7880c6", mass * (.42f * charge + .66f * flash), point.Seed + 17);
            Bank(lip - new Vector2(spread * .12f, depth * .15f), spread * .47f, depth * .29f,
                "#d1dcff", mass * (.44f * charge + .83f * flash), point.Seed + 43);
        }

        float glow = .77f * opened + .52f * compress + .86f * released;
        Vector2 under = Pixel(roll + Vector2.up * .42f);
        Bank(under, reach * Lerp(.57f, .31f, compress), Density * (1f + opened * .49f + released * .5f),
            "#8790d1", mass * glow * .47f, seed + 79);
        Bank(under - Vector2.right * Density * .8f, reach * Lerp(.38f, .19f, compress), Density * .52f,
            "#dbe1ff", mass * glow * .65f, seed + 97);
        sky.Publish();
    }

    /// <summary>三道厚薄不一的封闭轮廓叠出云身，实色段保留像素边缘。</summary>
    private void Bank(Vector2 at, float width, float depth, string color, float opacity, int shapeSeed)
    {
        if (opacity <= .01f) return;
        for (int i = 0; i < silhouette.Length; i++)
        {
            float t = 2f * PI * i / silhouette.Length;
            float bulge = Lerp(.70f, 1.23f, PixelMotion.Noise(shapeSeed, i / 2));
            float edge = Lerp(.89f, 1.14f, PixelMotion.Noise(shapeSeed + 100, i));
            silhouette[i] = at + new Vector2(Cos(t) * width * edge, Sin(t) * depth * bulge * edge);
        }

        sky.Poly(color, opacity, silhouette);
    }

    /// <summary>把上空的世界位置换到本次云层的像素格。</summary>
    private Vector2 Pixel(Vector2 p) => new(size.x * .5f + (p.x - centre.x) * Density, size.y * .5f - (p.y - centre.y) * Density);

    private static float Pulse(float age, float hold, float end) => age < 0f ? 0f : 1f - Ease(hold, end, age);

    private static float Ease(float from, float to, float time)
    {
        float t = InverseLerp(from, to, time);
        return t * t * (3f - 2f * t);
    }

    public void Dispose() => sky.Dispose();
}
