using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>八术的笔法。横轴为截断后的全程，纵轴为覆盖半宽，挤出量记本拍与依托数。</summary>
internal static class ArtInk
{
    /// <summary>椭圆上的一点。</summary>
    private static Vector2 Orbit(float a, float r, float y = 1) => new(Cos(a) * r, Sin(a) * r * y);

    /// <summary>从佩剑飞出青锋。开时分列，近敌时并锋，穗子落后半拍。</summary>
    internal static void Edge(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, t = p.Phase, a = p.Working;
        Vector2 x = p.X.normalized, y = p.Y.normalized;
        int wings = Min(3, FloorToInt(s - .55f) + (int)p.Extrusion.y - 1);
        for (int i = -wings; i <= wings; i++)
        {
            float k = i == 0 ? s : s * .52f, width = .145f * k;
            float f = Sin(PI * t), d = i / (float)Max(1, wings);
            var tip = p.At + p.X * t + p.Y * (d * f * .9f) + Vector2.up * (.58f + .38f * f);
            var heel = tip - x * (k * 1.86f) + y * (d * k * (.24f - .48f * t));
            var axis = (tip - heel).normalized;
            var side = new Vector2(-axis.y, axis.x);
            var guard = heel + axis * (.34f * k);
            var ridge = guard + axis * (.82f * k);
            l.Line(heel - axis * (k * t), tip, width * 3, c.Mid, .23f * a, true);
            l.Line(heel, guard, width, "#503436", a);
            l.Line(guard - side * (.32f * k), guard + side * (.32f * k), width, "#ffcd69", a);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var edge = ridge + side * (sign * width);
                l.Face(guard, edge, tip, sign < 0 ? c.Base : c.Lit, a);
                l.Face(guard, guard + side * (sign * width), edge, sign < 0 ? c.Edge : c.Mid, a);
            }
            l.Line(guard, tip, .06f * k, c.Core, a);
            var last = heel;
            for (int n = 1; n <= 6; n++)
            {
                var next = heel - x * (.135f * n * k) + side * (.11f * k * Sin(21 * t - n + i));
                l.Line(last, next, .09f * k, "#e43048", a);
                last = next;
            }
        }
    }

    /// <summary>连片的绛水下有暗流，支流由真实收获拓宽。浪尖在最后一程结瓣。</summary>
    internal static void Tide(InkLines l, in InkPose p, in Pigment c)
    {
        float a = p.Working, s = p.Scale, t = p.Time, reach = p.Extrusion.x > 0 ? 1 : p.Phase;
        int count = l.Detail > .3f ? 24 : 12;
        var last = p.At;
        // 水头在收口处留下翻卷的断面，避免短线段的方头接缝。
        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i <= count; i++)
            {
                float u = reach * i / count;
                float flow = Sin(u * 8 - t * 4);
                var at = p.At + p.X * u + p.Y * (.12f * flow);
                float lip = Sqrt(Clamp01(5 * u + .06f) * Clamp01(5 * (reach - u) + .12f));
                float h = (.69f + .12f * Sin(u * 14 - t * 8) + .08f * Cos(u * 6 - t * 4)) * s;
                l.Spot(at, h * lip * (layer == 0 ? 1 : .88f), layer == 0 ? c.Edge : c.Base, .76f * a, true);
            }
        for (int j = -3; j <= 3; j++)
        {
            last = p.At;
            for (int i = 1; i <= count; i++)
            {
                float u = reach * i / count, z = 17 * u - 7 * t + j;
                float spread = Sqrt(Clamp01(4 * u) * Clamp01(5 * (reach - u) + .16f));
                var at = p.At + p.X * u + p.Y * (j * .202f + .145f * Sin(z) + .095f * Sin(z * 1.78f)) * spread;
                l.Line(last, at, s * (.12f + .08f * Sin(z)), j % 2 == 0 ? c.Mid : c.Lit, a * .72f, j >= 0);
                if (Cos(z) > .93f) l.Spot(at + Vector2.up * (.2f * s), .072f, c.Core, a);
                last = at;
            }
        }
        for (int j = 0; j < 9; j++)
        {
            var petal = Orbit(j * .698f + t * .75f, .91f * s, .64f);
            var at = p.At + p.X * p.Phase;
            var tip = at + petal + Vector2.up * (.38f * s);
            l.Face(at, at + Orbit(j * .698f + t * .75f + .42f, .63f * s), tip, c.Mid, a);
            l.Line(tip, at + petal * .55f, .09f, c.Lit, a);
        }
    }

    /// <summary>鬼门下只有一缕受托旧念。青焰分叉随回旋方向拖曳。</summary>
    internal static void Wraith(InkLines l, in InkPose p, in Pigment c)
    {
        float r = p.Scale, a = p.Working, t = p.Time;
        var pivot = p.At + Vector2.up * (.31f * r);
        float opening = SmoothStep(.16f, .7f, p.Phase * 4) * a;
        l.Spot(pivot, r * opening, "#191630", a * .55f, true, 1.33f);
        for (int j = 0; j < 3; j++)
        {
            var prev = pivot;
            for (int i = 0; i <= 32; i++)
            {
                float angle = i * .19635f + t * (j % 2 == 0 ? 1 : -1);
                var pt = pivot + new Vector2(Cos(angle) * opening, Sin(angle) * .93f) * r * (1 - .18f * j);
                if (i > 0 && (i + j) % 8 != 0) l.Line(prev, pt, .064f, j == 0 ? c.Lit : c.Mid, a * (.91f - .24f * j), true);
                if (i % 8 == 0) l.Spot(pt, .084f, c.Core, a, true);
                prev = pt;
            }
        }
        for (int i = 0; i < 36; i++)
        {
            float angle = i * PI / 18 + .55f * t;
            var d = new Vector2(Cos(angle) * opening, Sin(angle) * .93f);
            l.Line(pivot + d * r, pivot + d * (r * (1.12f + .09f * Sin(9 * t + i))), .09f, i % 4 == 0 ? c.Core : c.Mid, a, true);
        }
        var head = pivot + Orbit(-5 * t, r * .77f, .64f);
        for (int j = 16; j >= 1; j--)
        {
            float u = j / 16f;
            var pos = pivot + Orbit(-5 * t + u * 3.4f, r * (.77f - .35f * u), .64f);
            l.Spot(pos, r * (.18f - .16f * u), c.Mid, a * (1 - u * .7f));
            l.Spot(pos, r * (.08f - .07f * u), c.Lit, a);
        }
        l.Picture(ArtTiles.Shade, head, .91f * r, .13f * Sin(6 * t), a);
    }

    /// <summary>七根弦各有相位。可见波锋与本拍使用同一个弦宽。</summary>
    internal static void Strings(InkLines l, in InkPose p, in Pigment c)
    {
        var x = p.X.normalized;
        float s = p.Scale, a = p.Working, u = p.Phase;
        for (int i = 0; i < 7; i++)
        {
            var at = p.At + x * ((i - 3) * .097f) + Vector2.up * .59f;
            var middle = at + x * (Sin(p.Time * 32 - i) * .29f * (1 - u));
            l.Line(at - p.Y, middle, .064f, i % 2 == 0 ? c.Core : c.Lit, a * .86f);
            l.Line(at + p.Y, middle, .064f, c.Lit, a * .86f);
        }
        for (int i = 0; i < 3; i++)
        {
            var crest = p.At + p.X * u + Vector2.up * .5f - x * (.29f * i);
            var last = crest - p.Y - x * (.16f * s);
            for (int k = 1; k <= 16; k++)
            {
                float h = k / 8f - 1;
                var at = crest + p.Y * h - x * (.16f * s * h * h + .065f * Sin(h * 8 + p.Time * 17));
                l.Line(last, at, .24f, c.Mid, .58f * a);
                l.Line(last, at, .083f, i == 0 ? c.Core : c.Lit, a);
                if (i == 0 && k % 4 == 0) l.Spot(at, .1f, "#fff2b7", a);
                last = at;
            }
        }
    }

    /// <summary>木纹细枰逐手收窄，落子先悬再坠，受压处亮金线。</summary>
    internal static void Stones(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        int beat = (int)p.Extrusion.x;
        Vector2 x = new(.71f * s, .71f * s), y = new(-.71f * s, .71f * s);
        l.Face(p.At + x, p.At + y, p.At - x, c.Edge, .48f * a, true);
        l.Face(p.At + x, p.At - y, p.At - x, c.Edge, .48f * a, true);
        int divisions = s > 3 ? 6 : 4;
        for (int i = -divisions; i <= divisions; i++)
        {
            float w = i / (float)divisions;
            var h = x * (1 - Abs(w));
            l.Line(p.At + y * w - h, p.At + y * w + h, .076f, c.Lit, .76f * a, true);
            h = y * (1 - Abs(w));
            l.Line(p.At + x * w - h, p.At + x * w + h, .076f, c.Lit, .76f * a, true);
        }
        for (int i = 0; i <= beat; i++)
        {
            float drop = i == beat ? Max(0, 1 - p.Phase * 4) : 0;
            var baseAt = p.At + Orbit(.785f + i * PI * .5f, s * .79f);
            var at = baseAt + Vector2.up * (drop * drop * s);
            l.Spot(baseAt, s * .22f, c.Edge, a * .72f, true, .45f);
            l.Picture(i % 2 == 0 ? ArtTiles.Obsidian : ArtTiles.Ivory, at, .39f * s, 0, a);
        }
    }

    /// <summary>纸轴向两边展，墨点散作爪印。真正落地的虎另由世界绘制。</summary>
    internal static void Scroll(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working, t = p.Phase;
        var mid = p.At + Vector2.up * (.72f * s);
        float w = s * SmoothStep(.12f, 1, t * 5);
        var x = Vector2.right * w;
        l.Line(mid - x, mid + x, 1.13f * s, c.Core, .9f * a, true);
        for (int side = -1; side <= 1; side += 2)
        {
            var top = mid + x * side;
            var y = Vector2.up * (.64f * s);
            l.Line(top - y, top + y, .18f * s, "#492833", a, true);
            l.Spot(top + y, .097f * s, "#ffbb62", a, true);
            l.Spot(top - y, .097f * s, "#ffbb62", a, true);
        }
        l.Picture(ArtTiles.InkFace, mid, Min(w * 1.44f, s * 1.25f), 0, a, true);
        for (int i = 0; i < 21; i++)
        {
            float u = Repeat(t * 1.4f + i * .27f, 1);
            var pos = mid + Orbit(i * 2.4f, u * s * 1.14f) - Vector2.up * u * u * s;
            l.Spot(pos, .15f * s * (1 - u), i % 8 == 0 ? "#ce2538" : c.Edge, a * (1 - u));
        }
    }

    /// <summary>炉足、铜胆与掀盖沿用实际炼丹器具，火舌从外向内收。</summary>
    internal static void Kiln(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        l.Spot(p.At, s, c.Edge, a * .65f, true, .7f);
        ArtTiles.Furnace.Draw(l, p.Time * 1.3f, p.At + Vector2.up * (.73f * s), 1.54f * s, .03f * Sin(9 * p.Time), a, true);
        for (int i = 0; i < 16; i++)
        {
            float angle = i * .3927f + p.Time * 2;
            float h = Repeat(p.Time * 1.54f + i * .23f, 1);
            var pt = p.At + Orbit(angle, s * (1 - .25f * h), .64f);
            l.Picture(ArtTiles.Fire, pt + Vector2.up * (s * h * .59f), s * (.46f - .28f * h), .3f * Sin(i + 9 * p.Time), a * (1 - h * h), Sin(angle) > 0);
            l.Spot(pt + Vector2.up * (s * h * 1.57f), .069f, c.Core, a * (1 - h));
        }
    }

    /// <summary>角、须、鬃先后昂起，两排利齿之间推出渐宽的惊涛。</summary>
    internal static void Roar(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working, t = p.Phase;
        float facing = p.X.x < 0 ? -1 : 1;
        var head = p.At + Vector2.up * (.42f * s) + p.X.normalized * (.48f * s * Sin(PI * t));
        for (int i = 0; i < 12; i++)
        {
            float h = i / 12f;
            var to = head - new Vector2(facing * (.33f + h * .77f), .47f * h + .22f * Sin(p.Time * 9 - i * .71f)) * s;
            l.Line(head, to, s * (.32f - .21f * h), i % 2 == 0 ? c.Base : c.Mid, a, true);
        }
        l.Picture(ArtTiles.Wyrm, head, 1.54f * s * facing, .11f * Sin(6 * t) * facing, a, true);
        for (int i = 0; i < 3; i++)
        {
            float u = Max(0, t - i * .057f);
            var crest = p.At + p.X * u + Vector2.up * .53f;
            var y = p.Y * (.24f + .76f * u);
            var last = crest - y;
            for (int k = 1; k <= 22; k++)
            {
                float q = k / 11f - 1;
                var pt = crest + y * q - p.X.normalized * (q * q * s * .18f) + Orbit(k * 2 + p.Time * 14, .058f);
                l.Line(last, pt, .32f, c.Mid, .5f * a);
                l.Line(last, pt, .093f, i == 0 ? c.Core : c.Lit, a);
                last = pt;
            }
        }
    }
}
