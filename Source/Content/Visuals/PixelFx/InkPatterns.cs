using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>通用的起手与受力。每笔按局部时间重建，无需给每个粒子登记定时器。</summary>
internal static partial class InkPatterns
{
    /// <summary>沿单位圆取一条射线。</summary>
    private static Vector2 Ray(float angle) => new(Cos(angle), Sin(angle));

    /// <summary>发力中心留出清晰的明暗层次，只让实际亮点在中心闪白。</summary>
    private static void Glint(InkLines l, Vector2 at, float r, in Pigment ink, float alpha)
    {
        l.Spot(at, r * 2.4f, ink.Mid, .14f * alpha);
        l.Spot(at, r, ink.Lit, .9f * alpha);
        l.Spot(at, r * .57f, ink.Core, alpha);
        l.Line(at - Vector2.right * r * 1.7f, at + Vector2.right * r * 1.7f, .08f, ink.Core, alpha);
        l.Line(at - Vector2.up * r * 1.3f, at + Vector2.up * r * 1.3f, .08f, ink.Core, alpha);
    }

    /// <summary>周围短丝依次收向真实出口。</summary>
    internal static void Gather(InkLines l, in InkPose p, in Pigment ink)
    {
        float scale = Sqrt(p.Scale);
        int count = 4 + (int)(7 * l.Detail * Min(scale, 2));
        for (int i = 0; i < count; i++)
        {
            float t = Saturate(p.Phase * 1.5f - Noise(p.Seed, i) * .5f);
            Vector2 dir = Ray(i * 2.4f + t * .6f) * scale;
            Vector2 tip = p.At + dir * ((1 - t) * .68f);
            l.Line(tip, tip + dir * (.23f * (1 - t)), .08f, i % 3 == 0 ? ink.Core : ink.Mid, Sin(t * PI));
        }
        Glint(l, p.At, .17f * scale * p.Phase, ink, p.Phase);
    }

    /// <summary>着地前保持地面轮廓不变，背面的水光沿实际边界汇拢。</summary>
    internal static void Footprint(InkLines l, in InkPose p, in Pigment ink)
    {
        l.Spot(p.At, p.X.magnitude, ink.Edge, .32f + .24f * p.Phase, true, p.Y.magnitude / Max(.01f, p.X.magnitude));
        int n = 12 + (int)(12 * l.Detail);
        for (int i = 0; i < n; i++)
        {
            float a = 2 * PI * i / n;
            float b = a + 5f / n;
            l.Line(p.Point(Cos(a), Sin(a)), p.Point(Cos(b), Sin(b)), .095f,
                i % 3 == 0 ? ink.Core : ink.Lit, .5f + .5f * p.Phase, true);
        }
    }

    /// <summary>短时触点波纹，交错亮段沿外沿传开。</summary>
    internal static void Pulse(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, r = (.12f + EaseOut(t) * .62f) * Sqrt(p.Scale);
        for (int i = 0; i < 18; i++)
        {
            float a = i * PI / 9 + t;
            l.Line(p.At + Ray(a) * r, p.At + Ray(a + .32f) * r, .1f,
                i % 3 == 0 ? ink.Lit : ink.Core, (1 - t) * (i % 4 == 0 ? .25f : 1f));
        }
        Glint(l, p.At, .31f * (1 - t), ink, 1 - t);
    }

    /// <summary>沿实际受力方向喷出短亮线，亮芯先灭，零星残光稍晚落下。</summary>
    internal static void Sparks(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, size = Sqrt(p.Scale);
        Vector2 axis = p.X.normalized;
        int count = 5 + (int)(l.Detail * Min(16, size * 9));
        for (int i = 0; i < count; i++)
        {
            float speed = (.27f + Noise(p.Seed, i) * .69f) * size;
            Vector2 dir = (Ray(i * 2.4f + p.Seed % 17) + axis * .55f) * speed;
            Vector2 tip = p.At + dir * EaseOut(t) - Vector2.up * (t * t * .38f);
            l.Line(tip - dir * (.32f * (1 - t)), tip, .09f, i % 3 == 0 ? ink.Core : ink.Fleck, 1 - t);
        }
        Glint(l, p.At, .32f * (1 - t) * size, ink, 1 - t);
    }

    /// <summary>纯数值限幅。</summary>
    private static float Saturate(float x) => x <= 0 ? 0 : x >= 1 ? 1 : x;
}
