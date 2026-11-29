using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

/// <summary>天鼓的上空云层共用实际落点，两波在同一片云里先放电再聚压。</summary>
internal sealed class LightningStormDrawing : IDisposable
{
    private const float Density = 9f;
    private readonly PixelWorldCanvas sky;
    private readonly IReadOnlyList<LightningPoint> points;
    private readonly Vector2[] outlets;
    /// <summary>只计算一次的云体厚度和云层高低，放电时照亮其中一部分。</summary>
    private readonly float[] outletsLight;
    private readonly Vector2 centre, first, second;
    private readonly Vector2Int size;
    private readonly float firstAt;
    private readonly int seed;

    /// <summary>已锁定的第二波时点，缺少第二波时是第一波时点。</summary>
    internal float SecondAt { get; }

    /// <summary>云口取实际雷柱在高处的坐标，画布只覆盖本次上空需要的区域。</summary>
    internal LightningStormDrawing(Transform parent, IReadOnlyList<LightningPoint> points, float windup)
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
            Vector2 position = outlets[i] = point.Centre + Vector2.up * (point.SkyHeight * .83f);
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
        outletsLight = new float[points.Count];
        for (int index = 0; index < outlets.Length; index++) outlets[index] -= centre;
    }

    /// <summary>首波从云内照出厚薄，间拍内光压向第二波出口，最后随云身淡去。</summary>
    internal void Draw(float time, float interruptedAt)
    {
        float form = Ease(firstAt - .76f, firstAt - .32f, time);
        if (form <= 0f) return;
        float gone = interruptedAt >= 0f ? Ease(interruptedAt, interruptedAt + .17f, time)
            : Ease(SecondAt + .15f, SecondAt + .42f, time);
        float mass = form * (1f - gone);
        if (mass < .01f)
        {
            sky.Hide();
            return;
        }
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
        Vector2 roll = Vector2.Lerp(first, second, passing) - centre;
        float surge = .50f * opened + .31f * pressure + .68f * released;
        sky.Clear();
        sky.Storm(new Vector4(time, firstAt, mass, seed), new Vector4(roll.x, roll.y, surge, form),
            outlets, outletsLight);
        sky.Publish();
    }

    private static float Pulse(float age, float hold, float end) => age < 0f ? 0f : 1f - Ease(hold, end, age);

    private static float Ease(float from, float to, float time)
    {
        float t = InverseLerp(from, to, time);
        return t * t * (3f - 2f * t);
    }

    public void Dispose() => sky.Dispose();
}
