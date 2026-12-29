using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    private static float Envelope(float t) => SmoothStep(0, 1, Min(t * 9, (1 - t) * 4));

    /// <summary>一头粗一头细的碎芒，按相同种子汇聚、四散或从地面升起。</summary>
    private static void Motes(InkLines l, in InkPose p, in Pigment ink, bool inward, bool up)
    {
        for (int i = 0; i < 8 + 18 * l.Detail; i++)
        {
            float u = Saturate(p.Phase * 1.65f - Noise(p.Seed, i) * .65f);
            if (u <= 0 || u >= 1) continue;
            float t = inward ? 1 - u : u;
            float a = Sin(PI * u);
            var d = Ray(i * 2.4f + t * 1.7f);
            var at = up ? p.At + new Vector2(1.88f * d.x, 3.3f * t - .9f) :
                p.At + d * (t * (1.45f + 1.5f * Noise(p.Seed, i + 29)));
            var tail = (up ? Vector2.down : (inward ? d : -d)) * (.3f * a);
            l.Line(at, at + tail, .11f, ink.Base, a);
            l.Spot(at, .085f, i % 3 == 0 ? ink.Core : ink.Lit, a);
        }
    }

    internal static void Infall(InkLines l, in InkPose p, in Pigment ink) => Motes(l, p, ink, true, false);
    internal static void Scatter(InkLines l, in InkPose p, in Pigment ink) => Motes(l, p, ink, false, false);
    internal static void Rising(InkLines l, in InkPose p, in Pigment ink) => Motes(l, p, ink, false, true);

    /// <summary>流光从实际交付处走向接受者。两人重合时也有一段向上挑起的弧。</summary>
    private static Vector2 Strand(in InkPose p, float u, int side) =>
        p.Point(u - 1, Sin(PI * u) * (.88f + side * .38f * Cos(7 * u - p.Time * 6)));

    internal static void Thread(InkLines l, in InkPose p, in Pigment ink)
    {
        float a = Envelope(p.Phase);
        int n = 8 + (int)(12 * l.Detail);
        float head = EaseOut(p.Phase * 1.28f), end = SmoothStep(0, 1, (p.Phase - .45f) * 2);
        for (int side = -1; side <= 1; side += 2)
        {
            var prev = Strand(p, end, side);
            for (int j = 1; j <= n; j++)
            {
                float u = Mathf.Lerp(end, head, j / (float)n);
                var at = Strand(p, u, side);
                l.Line(prev, at, .16f, ink.Edge, a * .82f);
                l.Line(prev, at, .08f, side > 0 ? ink.Lit : ink.Fleck, a);
                prev = at;
            }
            Glint(l, prev, .14f, ink, a);
        }
        l.Spot(p.At, .57f, ink.Mid, .46f * a * head, true);
    }

    /// <summary>后撤从起脚处拖出三道残影。位移被挡住时尾迹也会缩短。</summary>
    internal static void RetreatTrail(InkLines l, in InkPose p, in Pigment ink)
    {
        float a = Envelope(p.Phase);
        for (int j = -1; j <= 1; j++)
        {
            var origin = p.Point(-1 + p.Phase * .85f, .43f * j);
            for (int i = 1; i <= 10; i++)
            {
                float u = i / 10f;
                var next = p.Point((u - 1) * (1 - p.Phase * .85f), (1 - u) * (.43f * j + .23f * Sin(7 * u - p.Time * 6)));
                l.Line(origin, next, .34f * u, ink.Edge, a, true);
                l.Line(origin, next, .22f * u, ink.Mid, a, true);
                l.Line(origin, next, .09f, ink.Lit, a, true);
                origin = next;
            }
        }
    }

    /// <summary>断口两侧的丝弦回弹，飞出的裂片逐渐失色。</summary>
    internal static void Severance(InkLines l, in InkPose p, in Pigment ink)
    {
        float a = Envelope(p.Phase), open = EaseOut(p.Phase);
        for (int i = 0; i < 8; i++)
        {
            var d = Ray(i * PI * .25f + .28f);
            var n = Vector2.Perpendicular(d);
            var start = p.At + d * (.18f + open * 1.3f);
            var bend = start + d * .55f + n * (.32f * Sin(i + p.Time * 6));
            var tip = start + d * (1 + Noise(p.Seed, i));
            l.Face(start - n * .17f, bend, tip, ink.Base, a);
            l.Line(start, bend, .14f, ink.Lit, a);
            l.Line(bend, tip, .08f, ink.Core, a);
        }
        Glint(l, p.At, .49f * (1 - open), ink, a);
    }

    /// <summary>螺旋内收至一点，排出时沿反向舒开。外沿碎星随涡臂转动。</summary>
    private static void Spiral(InkLines l, in InkPose p, in Pigment ink, bool reverse)
    {
        float a = Envelope(p.Phase), t = reverse ? 1 - p.Phase : p.Phase;
        float r = (.2f + .55f * Sin(t * PI)) * a;
        var center = p.At + Vector2.up * (1.32f * (1 - t * t * t));
        int steps = 6 + (int)(13 * l.Detail);
        for (int i = 0; i < 3; i++)
        {
            var prev = center;
            for (int j = 1; j <= steps; j++)
            {
                float u = j / (float)steps;
                var dir = Ray(i * 2.0944f + 6 * t - 4.6f * u);
                var next = center + Vector2.Scale(dir, new Vector2(1, .68f)) * (u * (2.9f - 1.9f * t * t) * a);
                l.Line(prev, next, .56f * (1 - u), ink.Edge, a);
                l.Line(prev, next, .35f * (1 - u), ink.Mid, a);
                l.Line(prev, next, .12f * (1 - u), i == 1 ? ink.Fleck : ink.Lit, a);
                prev = next;
            }
            Glint(l, prev, .14f, ink, a);
        }
        l.Spot(center, r * 1.15f, ink.Fleck, a);
        l.Spot(center, r, ink.Base, a);
        l.Spot(center, r * .87f, ink.Edge, a);
        Glint(l, center, .22f * t, ink, a);
    }

    internal static void Vortex(InkLines l, in InkPose p, in Pigment ink) => Spiral(l, p, ink, false);
    internal static void Eruption(InkLines l, in InkPose p, in Pigment ink) => Spiral(l, p, ink, true);
}
