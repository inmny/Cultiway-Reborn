using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtifactAreaDrawing
{
    /// <summary>魂雾绕着幡根掠行，号令幡的暖色折面沿阵势立起。</summary>
    private static void PaintBanners(PixelWorldCanvas ground, PixelWorldCanvas air, Area area, float age,
        float opacity, float beat, bool souls)
    {
        int count = Clamp(CeilToInt(area.Radius * .88f), 5, 12);
        var colors = area.Palette;
        float spread = SmoothStep(.24f, 1f, Clamp01(age / .43f));
        for (int index = 0; index < count; index++)
        {
            float theta = (index + .27f) * PI * 2f / count;
            Vector2 outward = Polar(theta, 1f);
            Vector2 tangential = Vector2.Perpendicular(outward);
            float seed = PixelMotion.Noise((int)area.Id, index);
            float run = Repeat(age * (.41f + seed * .22f) + seed, 1f);
            float radius = area.Radius * spread * (souls ? Lerp(.24f, .77f, run) : .80f + seed * .07f);
            Vector2 foot = area.Center + Polar(theta + (souls ? .68f * run : 0f), radius);
            float flowPower = opacity * Sin(run * PI);
            if (souls)
            {
                Mist(ground, foot, tangential, 1.34f + seed * 1.1f, .66f + seed * .58f,
                    age + seed * 16f, colors, flowPower * (.65f + .26f * beat));
                Vector3 wisp = (Vector3)foot + Vector3.forward * (.19f + run * 1.08f);
                Mist(air, wisp, (Vector3)tangential + Vector3.forward * .41f,
                    .62f + .63f * seed, .31f + .24f * seed, age + seed * 19f, colors, flowPower * .93f);
                Spark(air, wisp + (Vector3)tangential * .17f, .10f + .04f * seed, colors.Core, flowPower * (.53f + beat * .31f));
            }
            if (!souls || index % 2 == 0)
            {
                Vector2 staff = area.Center + outward * (area.Radius * spread * (souls ? .78f : .86f));
                Vector2 cloth = new Vector2(.86f, .51f) + (souls ? tangential : outward) * .45f;
                float up = (1.15f + seed * .75f + beat * .32f) * spread;
                Line(air, staff, (Vector3)staff + Vector3.forward * (up + .16f), .14f, colors.Dark, opacity);
                Line(air, (Vector3)staff + Vector3.forward * .23f, (Vector3)staff + Vector3.forward * up,
                    .067f, colors.Bright, opacity * .79f);
                Drapery(air, (Vector3)staff + Vector3.forward * up, cloth.normalized, 1.83f + seed * 1.14f,
                    .83f + seed * .48f, age * (souls ? 3.8f : 6.8f) + seed * 9f, colors, opacity);
            }
        }
    }

    /// <summary>三道褶共用会摆动的布面，下缘再展开两片偏长的布角。</summary>
    private static void Drapery(PixelWorldCanvas canvas, Vector3 at, Vector2 outwards, float length, float drop,
        float clock, ArtPalette colors, float opacity)
    {
        Vector3 axis = (Vector3)outwards * length;
        Vector3 P(float t, float hem)
        {
            float sway = Sin(clock - t * 6f) * t * .31f + Sin(clock * .71f - t * 11f) * t * .10f;
            float trailing = Pow(t, 2.8f) * (.12f + .14f * Cos(clock));
            return at + axis * t + Vector3.forward * (drop * (sway - hem - trailing));
        }
        for (int foldIndex = 0; foldIndex < 5; foldIndex++)
        {
            float first = foldIndex / 5f, next = (foldIndex + 1f) / 5f;
            float hem = 1f - first * .37f, end = 1f - next * .37f;
            Quad(canvas, P(first, 0f), P(next, 0f), P(next, end), P(first, hem), colors.Dark, opacity);
            Quad(canvas, P(first, .06f), P(next, .1f), P(next, end * .68f), P(first, hem * .84f),
                foldIndex % 2 == 0 ? colors.Mid : colors.Bright, opacity * .72f);
            Quad(canvas, P(first, .20f), P(next, .27f), P(next, .36f), P(first, .32f), colors.Bright, opacity * .72f);
            Line(canvas, P(first, hem * .87f), P(next, end * .87f), .066f, colors.Core, opacity * .71f);
        }
        Triangle(canvas, P(.72f, .63f), P(1f, .61f), P(1.18f, .58f), colors.Mid, opacity);
        Triangle(canvas, P(.74f, .81f), P(.87f, .58f), P(1.05f, .94f), colors.Bright, opacity * .78f);
    }

    private static void PaintVeil(PixelWorldCanvas canvas, Vector3 foot, float phase, float opacity, ArtPalette colors)
    {
        float open = SmoothStep(1f, .30f, Clamp01(phase * 1.6f));
        Vector3 crown = foot + Vector3.forward * (1.69f + .24f * open);
        Mist(canvas, foot + Vector3.forward * .61f, Vector3.forward, 1.01f, 1.08f * open,
            phase * 1.7f, colors, opacity * .74f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 pin = crown + Vector3.right * (.47f * side * open);
            Drapery(canvas, pin, new Vector2(side * .91f, -.415f), (.30f + .74f * open), 1.19f,
                phase * 5.7f + side * 1.2f, colors, opacity * .85f);
        }
        Spark(canvas, crown, .14f * opacity, colors.Core, opacity);
    }
}
