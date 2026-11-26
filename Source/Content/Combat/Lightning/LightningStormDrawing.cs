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
    /// <summary>只计算一次的云体厚度和云层高低，放电时照亮其中一部分。</summary>
    private readonly float[] density;
    private readonly float[] relief;
    private readonly float[] outletsLight;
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
        density = new float[size.x * size.y];
        relief = new float[density.Length];
        outletsLight = new float[points.Count];
        BakeCloud();
    }

    /// <summary>以连续厚度生成云层。较大的起伏勾出剪影，较小的变化让透光边缘断开。</summary>
    private void BakeCloud()
    {
        Vector2 top = new(0f, 1.85f);
        float reach = size.x / Density * .42f;
        for (int y = 0; y < size.y; y++)
        for (int x = 0; x < size.x; x++)
        {
            Vector2 p = new((x + .5f - size.x * .5f) / Density, (size.y * .5f - y - .5f) / Density);
            float billow = Noise(p.x * .45f, p.y * .47f, seed);
            float folds = Noise(p.x * 1.06f + billow, p.y * 1.10f, seed + 71);
            float fringe = Noise(p.x * 3.2f, p.y * 2.78f, seed + 11);
            Vector2 warp = p + new Vector2((billow - .5f) * 3f, (folds - .5f) * 1.4f);
            float mainX = (warp.x - top.x) / reach, mainY = (warp.y - top.y) / 3.42f;
            float margin = 1f - Sqrt(mainX * mainX + mainY * mainY);

            // 云底从上层下垂到开口，开口之间仍从同一片云身取厚度。
            foreach (Vector2 outlet in outlets)
            {
                Vector2 tip = outlet - centre + Vector2.up * .35f;
                Vector2 shoulder = new(tip.x * .68f, top.y);
                float fromTip = Clamp01(Vector2.Dot(warp - tip, shoulder - tip) / Max(.001f, (shoulder - tip).sqrMagnitude));
                Vector2 offset = warp - Vector2.Lerp(tip, shoulder, fromTip);
                float coneX = offset.x / Lerp(2.22f, 3.52f, fromTip);
                float coneY = offset.y / Lerp(1.05f, 2.24f, fromTip);
                margin = Max(margin, .81f - Sqrt(coneX * coneX + coneY * coneY));
            }

            int index = y * size.x + x;
            float roughness = (billow - .5f) * .36f + (folds - .5f) * .27f + (fringe - .5f) * .11f;
            density[index] = Ease(.018f, .50f, margin + roughness);
            relief[index] = .40f * billow + .40f * folds + .20f * fringe;
        }
    }

    /// <summary>首波从云内照出厚薄，间拍内光压向第二波出口，最后随云身淡去。</summary>
    internal void Draw(float time, float interruptedAt)
    {
        float form = Ease(firstAt - .76f, firstAt - .32f, time);
        if (form <= 0f) return;
        float firstFlash = float.PositiveInfinity, secondFlash = float.PositiveInfinity;
        float dy = time - firstAt;
        float passing = SecondAt > firstAt ? Ease(firstAt + .082f, SecondAt - .068f, time) : 0f;
        float pressure = passing * (1f - Ease(SecondAt, SecondAt + .095f, time));
        for (int i = 0; i < points.Count; i++)
        {
            LightningPoint point = points[i];
            bool secondWave = point.At > firstAt;
            bool connected = point.Flashed >= 0f && (point.GroundFraction > 0f || point.Shields.Count != 0);
            if (connected)
            {
                if (secondWave) secondFlash = Min(secondFlash, point.Flashed);
                else firstFlash = Min(firstFlash, point.Flashed);
            }

            float prime = point.Flashed >= 0f ? 0f
                : secondWave ? pressure * .38f : Ease(-.20f, 0f, dy) * .14f;
            outletsLight[i] = prime + (connected ? Pulse(time - point.Flashed, .044f, .19f) * .86f : 0f);
        }

        float opened = Pulse(time - firstFlash, .035f, .162f);
        float released = Pulse(time - secondFlash, .044f, .25f);
        float gone = interruptedAt >= 0f ? Ease(interruptedAt, interruptedAt + .17f, time)
            : Ease(SecondAt + .15f, SecondAt + .42f, time);
        float mass = form * (1f - gone);
        Vector2 roll = Vector2.Lerp(first, second, passing) - centre;
        float surge = .50f * opened + .31f * pressure + .68f * released;
        uint[] pixels = sky.Pixels;
        for (int y = 0; y < size.y; y++)
        {
            float worldY = (size.y * .5f - y - .5f) / Density;
            int slide = RoundToInt((time - firstAt) * 2.6f + Sin(worldY * .32f - time * 2.1f) * 2.5f * form);
            int row = (size.y - 1 - y) * size.x;
            for (int x = 0; x < size.x; x++)
            {
                int column = Clamp(x - slide, 0, size.x - 1);
                int sample = y * size.x + column;
                float thickness = density[sample];
                if (thickness * mass < .01f)
                {
                    pixels[row + x] = 0;
                    continue;
                }

                float worldX = (x + .5f - size.x * .5f) / Density;
                float tone = relief[sample];
                Vector2 p = new(worldX, worldY);
                float edge = thickness - density[Max(0, y - 3) * size.x + Max(0, column - 2)];
                float baseLight = Clamp01(.60f * tone + .22f * Ease(-1.7f, 5f, worldY) + edge * .36f);
                Vector2 scatter = p - roll;
                float light = surge * (1f - Ease(.02f, 1f, scatter.x * scatter.x / 47f + scatter.y * scatter.y / 12f));
                for (int i = 0; i < outlets.Length; i++)
                {
                    if (outletsLight[i] < .01f) continue;
                    Vector2 away = p - (outlets[i] - centre + Vector2.up * .7f);
                    light += outletsLight[i] * (1f - Ease(.02f, 1f, away.x * away.x / 25f + away.y * away.y / 6.8f));
                }

                light = Clamp01(light * Lerp(.54f, 1.04f, tone) * Lerp(.75f, 1f, thickness));
                float opacity = (1f - Pow(1f - thickness, 2f)) * mass * .86f;
                pixels[row + x] = new Rgba32((byte)Lerp(32f + baseLight * 51f, 222f, light),
                    (byte)Lerp(40f + baseLight * 53f, 232f, light),
                    (byte)Lerp(52f + baseLight * 60f, 246f, light), (byte)(255f * opacity)).Packed;
            }
        }

        sky.Publish();
    }

    /// <summary>同一种子上的连续纹理，用于云块之间的自然过渡。</summary>
    private static float Noise(float x, float y, int seed)
    {
        int cellX = FloorToInt(x), cellY = FloorToInt(y);
        float t = Ease(0f, 1f, x - cellX);
        float u = Ease(0f, 1f, y - cellY);
        int firstCell = cellX + cellY * 157;
        return Lerp(Lerp(PixelMotion.Noise(seed, firstCell), PixelMotion.Noise(seed, firstCell + 1), t),
            Lerp(PixelMotion.Noise(seed, firstCell + 157), PixelMotion.Noise(seed, firstCell + 158), t), u);
    }

    private static float Pulse(float age, float hold, float end) => age < 0f ? 0f : 1f - Ease(hold, end, age);

    private static float Ease(float from, float to, float time)
    {
        float t = InverseLerp(from, to, time);
        return t * t * (3f - 2f * t);
    }

    public void Dispose() => sky.Dispose();
}
