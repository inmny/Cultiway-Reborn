using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>从尖端逐渐展开的颗粒涡流。截面和轴长来自实际锥体，不按规模重复延长。</summary>
    internal static void Helix(InkLines l, in InkPose shape, in Pigment ink)
    {
        var p = new InkPose(shape.At + shape.X, -2 * shape.X, shape.Y, shape.Time, shape.Phase, shape.Scale, shape.Seed);
        int bands = Clamp(CeilToInt(p.X.magnitude * (1.6f + l.Detail * 2.3f)), 4, 18);
        for (int i = 0; i < bands; i++)
        {
            float u = (float)i / bands, v = (i + 1f) / bands;
            float radius = Sqrt(u) * (1 - .22f * u);
            float next = Sqrt(v) * (1 - .22f * v);
            float turn = 16 * u - p.Time * 24;
            float a = .92f - .77f * u * u;
            Panel(l, p.Point(u, radius * -.76f), p.Point(v, next * -.76f), p.Point(v, next * .64f),
                p.Point(u, radius * .64f), ink.Base, a, false);
            Vector2 head = p.Point(u, radius * .23f * Sin(turn));
            l.Face(head, p.Point(v, next * .65f), p.Point(v, -next * .26f), ink.Mid, a);
            l.Line(p.Point(u, radius * .26f), p.Point(v, next * .16f), .088f, ink.Fleck, a * .62f);
            l.Line(p.Point(u, -.69f * radius), p.Point(v, -.74f * next), .1f, ink.Edge, a);
            l.Line(p.Point(u, .56f * radius), p.Point(v, .61f * next), .1f, ink.Lit, a);
        }
        // 每条螺纹穿到背面后变暗。少量颗粒从尾部脱离。
        int count = 10 + (int)(bands * 6 * l.Detail);
        for (int i = 0; i < count; i++)
        {
            float key = Noise(p.Seed, i);
            float u = Repeat(i * .618f + p.Time * .94f, 1);
            float angle = u * 22 - p.Time * 27 + key * 1.55f;
            float r = Sqrt(u) * (.48f + key * .65f);
            Vector2 a = p.Point(u, Sin(angle) * r);
            float alpha = Saturate(5 * (1 - u));
            if (Cos(angle) < 0) l.Spot(a, .064f, ink.Edge, alpha * .65f, true);
            else
            {
                Vector2 b = p.Point(u + .043f, Sin(angle + .55f) * r);
                l.Line(a, b, .085f, key < .44f ? ink.Lit : ink.Fleck, alpha);
                l.Spot(b, .063f, ink.Core, alpha * .8f);
                if (u > .52f)
                {
                    Vector2 dust = p.Point(u, Sin(angle + .5f) * r * 1.28f);
                    l.Spot(dust, .07f, ink.Mid, .84f * alpha);
                    l.Spot(dust + p.X * (key * .085f), .056f, ink.Lit, alpha);
                }
            }
        }
    }

    /// <summary>晶刃共享实际长短轴，暗脊保住轮廓，两侧折射带随飞行错开。</summary>
    internal static void Shard(InkLines l, in InkPose p, in Pigment ink)
    {
        Vector2 tip = p.At + p.X, tail = p.At - p.X, high = p.Point(-.33f, 1), low = p.Point(-.54f, -.88f);
        Vector2 mid = p.Point(.12f, .23f * Sin(p.Time * 16 + p.Seed % 17));
        l.Face(tail, high, tip, ink.Base, .98f);
        l.Face(tail, low, tip, ink.Edge);
        l.Face(tip, high, mid, ink.Lit, .95f);
        l.Face(high, mid, tail, ink.Mid, .78f);
        l.Face(tail, low, mid, ink.Base, .93f);
        l.Face(mid, tip, low, ink.Mid, .86f);
        l.Line(high, tip, .088f, ink.Core);
        l.Line(low, tip, .088f, ink.Edge);
        l.Line(mid, tail, .085f, ink.Fleck);
        l.Line(mid, tip, .105f, ink.Core);
    }

    /// <summary>一段棱柱的投影，原点和两轴给出三角端面，厚度向量来自实际棱柱。</summary>
    internal static void Prism(InkLines l, in InkPose p, in Pigment ink)
    {
        Vector2 a = p.At, b = a + p.X, c = a + p.Y, shift = p.Extrusion;
        Vector2 d = a + shift, e = b + shift, f = c + shift;
        l.Face(a, b, c, ink.Edge, .87f, true);
        Panel(l, a, b, e, d, ink.Base, .83f, false);
        Panel(l, a, c, f, d, ink.Mid, .8f, false);
        // 大侧面由一条随时间移动的折射脊分开，避免正交投影后只剩整块亮板。
        Vector2 ridge = Vector2.Lerp(c, b, .39f) + shift * (.43f + .1f * Sin(8 * p.Time));
        l.Face(c, b, ridge, ink.Fleck, .76f);
        l.Face(c, f, ridge, ink.Base, .87f);
        l.Face(b, e, ridge, ink.Mid, .76f);
        l.Face(e, f, ridge, ink.Lit, .86f);
        l.Line(b, ridge, .102f, ink.Core);
        l.Line(ridge, f, .09f, ink.Fleck);
        l.Line(b, e, .10f, ink.Base);
        l.Line(c, f, .12f, ink.Edge);
        l.Face(d, e, f, ink.Base, .82f);
        Vector2 hub = (d + e + f) / 3;
        l.Face(d, f, hub, ink.Mid, .84f);
        l.Face(e, f, hub, ink.Fleck, .84f);
        l.Line(a, b, .11f, ink.Edge);
        l.Line(a, d, .12f, ink.Edge);
        l.Line(d, e, .095f, ink.Lit);
        l.Line(c, b, .11f, ink.Core);
        l.Line(c, f, .085f, ink.Fleck);
        l.Line(f, e, .105f, ink.Core);
        int slices = 1 + (int)(Min(5, shift.magnitude * 2) * l.Detail);
        for (int i = 0; i < slices; i++)
        {
            float t = Repeat(i * .618f + p.Time * .94f, 1);
            Vector2 root = c + shift * t;
            l.Line(root, Vector2.Lerp(root, ridge, .27f + .45f * Noise(p.Seed, i)),
                .08f, ink.Core, Sin(PI * t) * .82f);
        }
        Glint(l, Vector2.Lerp(c, b, Repeat(p.Time * 2.3f, 1)), .131f, ink, .95f);
    }

    /// <summary>雾层沿真实外缘卷起，中部间断露出地面。消散时先打开雾团间的空隙。</summary>
    internal static void Mist(InkLines l, in InkPose p, in Pigment ink)
    {
        float r = p.X.magnitude;
        if (r < .03f) return;
        int count = 9 + (int)(Min(r * 3.5f, 26) * l.Detail);
        float fade = 1 - p.Phase;
        // 各条雾带沿不同半径卷动。相交处自然变浓，留白透出地砖和脚点。
        l.Spot(p.At, r * .97f, ink.Edge, .19f * fade, true);
        for (int i = 0; i < count; i++)
        {
            float q = Noise(p.Seed, i), drift = Noise(p.Seed + 17, i);
            float angle = i * 2.4f + p.Time * (.46f + drift * .57f);
            float distance = .15f + .62f * Sqrt(q);
            float size = Min(r * .21f, .38f + .54f * drift);
            float rise = Sin(p.Time * 3f + i * 1.6f);
            Vector2 last = default;
            int folds = 3 + (int)(4 * l.Detail);
            for (int j = 0; j < folds; j++)
            {
                float t = (float)j / (folds - 1);
                float d = distance + .1f * Sin(t * 5 + rise * 1.5f + i);
                Vector2 at = Shell(p, angle + t * (.32f + .57f * drift), d);
                float width = size * (.45f + .54f * Sin(t * PI)) * (.58f + .42f * fade);
                float strength = (.25f + .11f * rise) * fade;
                if (j > 0) l.Line(last, at, width * 1.28f, ink.Base, strength, true);
                l.Spot(at, width, ink.Edge, strength * .88f, true, .72f);
                l.Spot(at + Vector2.up * (.3f * width), width * .87f, ink.Mid, strength, true, .55f);
                last = at;
            }
            if (i % 2 == 0)
            {
                float t = Repeat(p.Time * 1.3f + drift, 1);
                Vector2 mote = last + Vector2.up * t * size;
                l.Spot(mote, .09f, ink.Fleck, fade * Sin(t * PI), true);
                l.Line(mote, mote + Vector2.right * .13f, .07f, ink.Fleck, .55f * fade);
            }
            float edge = PI * 2 * i / count;
            Vector2 start = Shell(p, edge, .98f);
            Vector2 end = Shell(p, edge + PI * 1.85f / count, .98f);
            l.Line(start, end, .1f, ink.Edge, .73f * fade, true);
            if (q < .46f) l.Line(start, Vector2.Lerp(start, end, .63f), .08f, ink.Fleck, .52f * fade);
        }
    }

    /// <summary>沿相邻两个有效触点抬起破碎波峰。短片向内折下，不画从圆心出发的长线。</summary>
    internal static void Breaker(InkLines l, in InkPose p, in Pigment ink)
    {
        float q = Noise(p.Seed, 0), fade = 1 - p.Phase;
        float width = (.27f + .73f * q) * (.67f + .33f * fade);
        Vector2 a = p.At, b = p.At + p.X;
        Vector2 inner = p.Point(.18f + .63f * q, width);
        Vector2 ridge = p.Point(.49f, .17f);
        l.Face(a, b, inner, ink.Base, .66f * fade, true);
        l.Face(a, ridge, inner, ink.Mid, .63f * fade, true);
        l.Line(a, b, .16f, ink.Lit, fade);
        l.Line(ridge, inner, .088f, ink.Fleck, .66f * fade);
        if (l.Detail < .2f || q < .23f) return;
        Vector2 chip = inner + Vector2.up * (.23f + .72f * q) * Sin(PI * Saturate(p.Time / .62f));
        Vector2 s = Ray(p.Seed + p.Time * 6) * (.09f + .105f * q) * fade;
        l.Face(chip - s, chip + s, chip + Vector2.Perpendicular(s), ink.Mid, fade);
        l.Line(chip, chip + s, .083f, ink.Core, fade);
    }
}
