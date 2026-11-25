using Cultiway.Content.Visuals.PixelFx;
using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.RiceField;

/// <summary>三招共用原稿的碎屑、暗面和曲线画法。每招决定何时使用。</summary>
internal static partial class RiceArtDrawing
{
    internal const float Impact = 1.6f;
    private static readonly string[] Earth = { "#2d302a", "#514838", "#836a46", "#ba9562" };
    private static readonly string[] Flint = { "#23363e", "#3c5260", "#657c83", "#b4cbd0" };
    private static readonly string[] Steel = { "#243946", "#6b8897", "#9dd3dd", "#effff4" };
    private static readonly Vector2[] RockOutline =
    {
        P(-.87f, .2f), P(-.66f, -.48f), P(-.15f, -.8f), P(.62f, -.59f), P(.88f, -.12f),
        P(.57f, .52f), P(-.34f, .48f)
    };

    /// <summary>原稿像素坐标，纵坐标向下。</summary>
    internal static Vector2 P(float x, float y) => new(x, y);

    /// <summary>对准原稿里的两个关键时点。</summary>
    internal static float Between(float t, float start, float end) => Clamp01((t - start) / (end - start));

    /// <summary>保持蓄力和回收端点平缓。</summary>
    internal static float Ease(float t, float start, float end)
    {
        float n = Between(t, start, end);
        return n * n * (3f - 2f * n);
    }

    /// <summary>最快一拍在起点，留出惯性缓收。</summary>
    internal static float Out(float t)
    {
        float remain = 1f - Clamp01(t);
        return 1f - remain * remain * remain;
    }

    /// <summary>保留网页里稳定的石片和电弧形状。</summary>
    private static float Noise(int index, int seed)
    {
        unchecked
        {
            uint n = (uint)((index + 97) * 0x45d9f3b ^ (seed + 37) * 0x27d4eb2d);
            uint hash = (n ^ n >> 16) * 0x45d9f3bu;
            return (hash ^ hash >> 16) / 4294967296f;
        }
    }

    /// <summary>地面的宽影和较深的中心压住物体。</summary>
    private static void Shade(PixelWorldCanvas canvas, Vector2 at, float width, float depth, float strength)
    {
        canvas.Disc(at, width, depth, "#0f1816", .35f * strength);
        canvas.Disc(at, width * .77f, Max(1f, depth * .65f), "#0e1412", .23f * strength);
    }

    /// <summary>一圈薄光收在主体外，中心仍由实体色块作画。</summary>
    private static void Glow(PixelWorldCanvas canvas, Vector2 at, float rx, float ry, string color, float strength)
    {
        float alpha = .12f * Clamp01(strength);
        canvas.Disc(at, rx, ry, color, alpha);
        canvas.Disc(at, rx * .71f, ry * .71f, color, alpha);
        canvas.Disc(at, rx * .43f, ry * .43f, color, alpha);
    }

    /// <summary>撞击锋芒的四角和实体中心。</summary>
    private static void Spark(PixelWorldCanvas canvas, Vector2 at, float radius, string color)
    {
        canvas.Poly(color, 1f, at + P(-radius, 0), at + P(-1, -1), at + P(0, -radius),
            at + P(1, -1), at + P(radius, 0), at + P(1, 1), at + P(0, radius), at + P(-1, 1));
    }

    /// <summary>不规则破面在旋转时保留三个实色侧面。</summary>
    private static void Stone(PixelWorldCanvas canvas, Vector2 at, float size, float angle,
        string[] colors, int seed, float alpha = 1f)
    {
        float c = Cos(angle), s = Sin(angle);
        var outline = new Vector2[RockOutline.Length];
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 point = RockOutline[i];
            float spread = size * (.8f + .38f * Noise(i, seed));
            outline[i] = at + P(point.x * c - point.y * s, point.x * s + point.y * c) * spread;
        }

        canvas.Poly(colors[0], alpha, outline);
        canvas.Poly(colors[2], alpha, outline[1], outline[2], outline[3], at + P(s, -c) * size * .17f, outline[0]);
        canvas.Poly(colors[1], alpha, outline[0], outline[3], outline[4], outline[5], at + P(0, .18f) * size);
        if (size > 5f) canvas.Poly(colors[3], alpha, outline[1], outline[2], outline[3], at + P(-.1f, -.38f) * size);
    }

    /// <summary>岩屑先离地、拖慢、弹一下，再缩回地面。</summary>
    private static void Chips(PixelWorldCanvas ground, PixelWorldCanvas front, Vector2 at, float age, int count,
        int seed, string[] colors, float strength = 1f, bool metal = false)
    {
        if (age < 0f || age > 1.7f) return;
        for (int i = 0; i < count; i++)
        {
            float t = age - Noise(i, seed) * .13f;
            float life = .62f + Noise(i, seed + 1) * .84f;
            if (t < 0f || t > life) continue;
            float speed = (22f + Noise(i, seed + 3) * 88f) * strength;
            float lift = 28f + Noise(i, seed + 4) * 64f;
            float air = Max(0f, (lift - 109f * t) * t);
            float rebound = Max(0f, t - lift / 109f);
            float bounce = Max(0f, (11f - 70f * rebound) * rebound);
            Vector2 foot = at + P((Noise(i, seed + 2) - .39f) * speed * Out(t * 1.25f),
                (Noise(i, seed + 5) - .5f) * 24f * t);
            Vector2 point = foot - P(0, air + bounce);
            float n = Noise(i, seed + 6);
            float size = (.8f + n * n * n * (metal ? 3.2f : 4.6f)) * Min(1f, (life - t) * 11f);
            float angle = Noise(i, seed + 7) * 5f + t * 4f;
            if (size < .6f) continue;
            if (!metal && size > 1.7f)
            {
                Shade(ground, foot, size, 1f, .28f);
                Stone(front, point, size, angle, colors, i + seed);
            }
            else if (metal && size > 1.4f)
            {
                Vector2 end = point + P(Cos(angle), Sin(angle)) * size * 2.8f;
                front.Poly(colors[0], 1f, point + P(-size, size), point - P(0, size), end);
                front.Bar(point - P(0, size), end, .55f, colors[t < .4f ? 3 : 2]);
            }
            else front.Box(point.x, point.y, size, t < .36f ? size * 1.5f : size, colors[t < .25f ? 3 : t < .62f ? 2 : 1]);
        }
    }

    /// <summary>裂面按起点到远端依次打开，石块和裂口各自收回。</summary>
    private static void Fracture(PixelWorldCanvas ground, PixelWorldCanvas front, Vector2 origin, float age, float length,
        float width, string[] colors, int seed)
    {
        if (age < 0f || age > 2.22f) return;
        float alpha = 1f - Ease(age, 1.57f, 2.22f);
        int count = CeilToInt(length / 9f);
        Vector2 Knot(int i) => origin + P(length * i / count, i == 0 ? 0f : (Noise(i, seed) - .48f) * width * .58f);
        for (int i = 0; i < count; i++)
        {
            float dt = age - .055f * i;
            if (dt <= 0f) break;
            Vector2 a = Knot(i);
            Vector2 end = Vector2.Lerp(a, Knot(i + 1), Out(dt * 19f));
            float opening = Out(dt * 7f) * (1f - .39f * Ease(dt, .4f, 1.4f));
            float edge = (1.7f + 3.5f * Noise(i, seed + 7)) * opening * (1f - i / (count * 1.28f));
            ground.Poly(colors[0], alpha, a - P(0, edge), end - P(0, edge * .34f), end + P(0, edge), a + P(0, edge));
            ground.Poly(colors[2], alpha, a + P(0, edge), end + P(0, edge), end + P(-2, edge + 1.4f), a + P(1, edge + 2));
            if (i % 2 != 0) continue;
            int side = i % 4 == 0 ? 1 : -1;
            ground.Bar(end, end + P(11, side * width * .47f) * opening, Max(.5f, edge * .29f), colors[0], alpha);
            if (i == 0) continue;
            float rise = Out(dt * 7f) * (1f - .69f * Ease(dt, .29f, .78f));
            float size = (3.3f + Noise(i, seed + 5) * 5.6f) * opening;
            Vector2 at = P(end.x - 3, a.y + side * 4);
            Shade(ground, at, size * .87f, 1.9f, .72f * alpha);
            Stone(front, at - P(2, size + 4) * rise, size, side * rise * .94f, colors, seed + i, alpha);
        }
    }
}
