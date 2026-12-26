using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>薄膜和镶边分别选材，沿同一条曲面边界生长。实体使用随受力方向转动的切面。</summary>
internal static partial class InkPatterns
{
    /// <summary>接近侧视时仍保留薄边的真实厚度。收束只在横向进行。</summary>
    private static Vector2 Oval(in InkPose p, float angle, float size = 1f)
    {
        Vector2 x = p.X;
        float edge = .13f * p.Scale;
        if (Abs(x.x) < edge) x.x = x.x < 0 ? -edge : edge;
        return p.At + (x * (Cos(angle) * p.Phase) + p.Y * Sin(angle)) * size;
    }

    /// <summary>内部有深浅变化的薄膜。掠过的反光带按弦长裁进曲面。</summary>
    internal static void Film(InkLines l, in InkPose p, in Pigment ink)
    {
        int steps = 18 + 2 * (int)(Min(12, 5 * p.Scale) * l.Detail);
        for (int i = 0; i < steps; i++)
        {
            float a = i * 2 * PI / steps, b = (i + 1) * 2 * PI / steps;
            Vector2 u = Oval(p, a), v = Oval(p, b);
            l.Face(p.At, u, v, Sin(a) > 0 ? ink.Mid : ink.Base, .48f * p.Phase, true);
            l.Line(Oval(p, a, .88f), Oval(p, b, .88f), .095f, ink.Lit, .79f * p.Phase);
            if (i % 4 != 0 && l.Detail > .25f)
                l.Line(Oval(p, a, .74f), Oval(p, b, .74f), .075f, ink.Fleck, .38f * p.Phase);
        }
        for (int j = 0; j < 3; j++)
        {
            float q = Repeat(p.Time * 1.65f + j * .39f, 1) * 2 - 1;
            float a = Acos(q);
            Vector2 start = Oval(p, a + .44f, .86f), end = Oval(p, .44f - a, .86f);
            l.Line(start, end, j == 0 ? .21f : .09f, ink.Lit, .45f * p.Phase);
            l.Line(start, Vector2.Lerp(start, end, .46f), .08f, ink.Core, .81f * p.Phase);
        }
        Glint(l, Oval(p, p.Time * 6f, .85f), .14f, ink, p.Phase);
    }

    /// <summary>暗底承托金属边，薄亮面随转角游走，内外分段错开。</summary>
    internal static void Rim(InkLines l, in InkPose p, in Pigment ink)
    {
        int steps = 24 + 8 * (int)(l.Detail * Min(3, p.Scale));
        float width = .136f + .028f * Min(3, p.Scale);
        for (int i = 0; i < steps; i++)
        {
            float a = i * 2 * PI / steps, b = (i + 1.08f) * 2 * PI / steps;
            Vector2 start = Oval(p, a), end = Oval(p, b);
            float facing = Cos(a * 3 - p.Time * 5);
            l.Line(start, end, width + .1f, ink.Edge, p.Phase);
            l.Spot(start, (width + .1f) * .5f, ink.Edge, p.Phase);
            l.Line(start, end, width, facing > .54f ? ink.Core : facing > -.35f ? ink.Lit : ink.Mid, p.Phase);
            l.Spot(start, width * .48f, facing > .54f ? ink.Core : ink.Lit, p.Phase);
            float outer = Saturate((p.Scale - 1f) * l.Detail) * p.Phase;
            if (i % 4 != 0 && outer > .01f)
                l.Line(Oval(p, a + p.Time, 1.13f), Oval(p, b + p.Time, 1.13f), .08f, ink.Fleck, outer);
        }
        for (int i = 0; i < 4; i++)
        {
            float a = i * PI * .5f;
            var point = Oval(p, a);
            Vector2 along = (point - p.At).normalized * .24f, side = Vector2.Perpendicular(along) * .55f;
            l.Face(point - side, point + side, point + along, ink.Lit, p.Phase);
            l.Face(point - side, point + side, point - along, ink.Mid, p.Phase);
            l.Spot(point, .085f, ink.Core, p.Phase);
        }
    }

    /// <summary>不规则两层岩面。凹口和裂缝随物体转，受光方向留在世界中。</summary>
    internal static void Facets(InkLines l, in InkPose p, in Pigment ink)
    {
        float roll = -p.Phase;
        int n = 11;
        Vector2 pivot = p.Point(.16f * Cos(roll), .17f * Sin(roll));
        for (int i = 0; i < n; i++)
        {
            float a = i * 2 * PI / n + roll, b = (i + 1) * 2 * PI / n + roll;
            float r = .87f + Noise(p.Seed, i) * .13f, s = .87f + Noise(p.Seed, (i + 1) % n) * .13f;
            Vector2 u = p.Point(Cos(a) * r, Sin(a) * r), v = p.Point(Cos(b) * s, Sin(b) * s);
            Vector2 j = Vector2.Lerp(pivot, u, .42f + .32f * Noise(p.Seed + 13, i));
            Vector2 k = Vector2.Lerp(pivot, v, .42f + .32f * Noise(p.Seed + 13, (i + 1) % n));
            float light = Sin(a - .42f) + Noise(p.Seed, i + 80) * .68f - .34f;
            l.Face(u, v, j, light > .68f ? ink.Lit : light > .15f ? ink.Mid : light > -.5f ? ink.Base : ink.Edge);
            l.Face(j, k, v, light > .8f ? ink.Core : light > .25f ? ink.Lit : light > -.7f ? ink.Mid : ink.Base);
            l.Face(pivot, j, k, light > .48f ? ink.Lit : light > -.3f || i % 2 == 0 ? ink.Mid : ink.Base);
            l.Line(u, v, .095f, ink.Edge);
            if (i % 3 == 0)
            {
                l.Line(u, j, .08f, ink.Edge, .98f);
                l.Line(j, Vector2.Lerp(j, k, .48f), .085f, ink.Edge, .82f);
            }
            if (light > 0 && l.Detail > .23f) l.Line(j, k, .078f, ink.Core, .76f);
            if (l.Detail > .45f)
                l.Spot(Vector2.Lerp(j, pivot, .36f), .054f, i % 2 == 0 ? ink.Fleck : ink.Base,
                    Saturate((p.Scale - 1) * .68f));
        }
    }

    /// <summary>贴地翻出的尘团与逆向跳石，离地后落回原地。</summary>
    internal static void Wake(InkLines l, in InkPose p, in Pigment ink)
    {
        float r = p.Scale;
        int count = 4 + (int)(l.Detail * 16);
        float speed = Min(1f, p.Time * 3f);
        for (int i = 0; i < 5; i++)
        {
            float drift = Repeat(p.Time * 3.2f + i * .38f, 1);
            var tip = p.Point(drift * r * speed, (i - 2) * .35f * r);
            l.Line(tip, tip + p.X * ((.42f + r * .5f) * speed), .09f, ink.Fleck, 1 - drift, true);
        }
        for (int i = 0; i < count; i++)
        {
            float t = Repeat(Noise(p.Seed, i) + p.Time * 2.8f, 1);
            Vector2 at = p.Point(t * Min(1.8f, p.Time * 4), (Noise(p.Seed, 50 + i) * 2 - 1) * r * .7f);
            l.Spot(at, (.16f + t * .38f) * r, ink.Fleck, (1 - t) * .68f, true, .56f);
            if (i % 2 == 0)
                l.Spot(at + Vector2.up * (4 * t * (1 - t) * r * .55f), .09f * (1 - t), ink.Base, 1 - t);
        }
    }

    /// <summary>破碎后先见厚块，再见切角和地面尘团。落点留在接触附近。</summary>
    internal static void Shatter(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, scale = Sqrt(p.Scale), fade = Saturate((1 - t) * 2.4f);
        l.Spot(p.At, (.25f + t * .8f) * scale, ink.Mid, .35f * fade, true, .45f);
        int n = 6 + (int)(l.Detail * Min(20, 9 * p.Scale));
        for (int i = 0; i < n; i++)
        {
            float q = Noise(p.Seed, i);
            Vector2 spin = Ray(i * 2.4f + t * 5);
            Vector2 pos = p.At + (Ray(i * 2.4f) * (.15f + .76f * t) + p.X * (t - .24f)) * q * scale;
            pos.y += (t * (1 - t) * (1.7f + q * 2.6f) - t * t * .25f) * scale;
            Vector2 a = spin * ((.14f + q * .17f) * scale * (1 - .8f * t));
            Vector2 b = Vector2.Perpendicular(a) * .7f;
            l.Face(pos - b, pos + b, pos + a, ink.Lit, fade);
            l.Face(pos - b, pos + b, pos - a, ink.Base, fade);
        }
    }
}
