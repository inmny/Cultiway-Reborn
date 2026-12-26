using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>护面的横轴始终沿真实地面挡线，纵轴是投影高度，厚度沿面法线。前后两层各自留空。</summary>
internal static partial class InkPatterns
{
    /// <summary>用两片同色三角面组成一段面片。</summary>
    private static void Panel(InkLines l, Vector2 a, Vector2 b, Vector2 c, Vector2 d, string color, float alpha, bool rear)
    {
        l.Face(a, b, c, color, alpha, rear);
        l.Face(c, d, a, color, alpha, rear);
    }

    /// <summary>屏面按实际横向长度分段。正侧视都保留面厚，朝镜头的薄边留在人物前。</summary>
    private static Vector2 Depth(in InkPose p)
    {
        Vector2 n = Vector2.Perpendicular(p.X.normalized);
        return (n.y > 0 ? -n : n) * p.Scale;
    }

    /// <summary>非等高晶片交叠，亮脊只在迎光处连成短线。</summary>
    internal static void CrystalWall(InkLines l, in InkPose p, in Pigment ink)
    {
        float alpha = 1 - p.Phase;
        int count = Clamp(CeilToInt(p.X.magnitude * (2 + 2 * l.Detail)), 4, 48);
        Vector2 d = Depth(p);
        l.Line(p.At - p.X, p.At + p.X, .18f, ink.Edge, .75f * alpha, true);
        for (int i = 0; i < count; i++)
        {
            float key = Noise(p.Seed, i);
            float t = (i + (i == 0 ? 0 : (key - .5f) * .73f)) / count;
            float next = (i + 1 + (i + 1 == count ? 0 : (Noise(p.Seed, i + 1) - .5f) * .73f)) / count;
            Vector2 a = p.Point(2 * t - 1, 0), b = p.Point(2 * next - 1, 0);
            Vector2 u = p.Y * ((.76f + .23f * key) * alpha);
            Vector2 v = p.Y * ((.72f + .22f * Noise(p.Seed, i + 1)) * alpha);
            Vector2 tip = Vector2.Lerp(a, b, .22f + .52f * key) + p.Y * ((.80f + .27f * key) * alpha);
            Vector2 fold = Vector2.Lerp(a, b, .18f + key * .5f) + d * .95f;
            Panel(l, a, b, b + v, a + u, ink.Base, .64f * alpha, true);
            l.Face(a + u, b + v, tip, ink.Lit, alpha);
            l.Face(fold, a + u, tip, ink.Mid, .67f * alpha);
            l.Face(fold, tip, b + v, key > .6f ? ink.Base : ink.Mid, .57f * alpha);
            l.Line(a + u, tip, .105f, ink.Core, alpha);
            l.Line(tip, b + v, .09f, ink.Fleck, alpha);
            l.Line(Vector2.Lerp(fold, tip, key * .56f), tip, .075f, ink.Lit, alpha * .64f);
            if (key < .52f) l.Face(a + u, fold, b + v * .41f, ink.Edge, alpha * .41f);
            if (l.Detail > .25f)
            {
                float flash = Saturate(1 - Abs(Repeat(t - p.Time * .72f + 1, 1) - .5f) * 8);
                l.Line(Vector2.Lerp(fold, tip, .27f), tip, .1f, ink.Core, flash * alpha);
                l.Line(a + u - d, a + u, .09f, ink.Mid, alpha);
            }
            l.Line(a + d, b + d, .11f, ink.Edge, alpha * .92f);
        }
    }

    /// <summary>水片从连续的起伏面上折下。侧视用分离的前后亮线与水滴交代体积。</summary>
    internal static void Cascade(InkLines l, in InkPose p, in Pigment ink)
    {
        float fade = 1 - p.Phase;
        Vector2 d = Depth(p);
        int count = Clamp(CeilToInt(p.X.magnitude * (3 + 4 * l.Detail)), 7, 56);
        Vector2 prev = default;
        for (int i = 0; i <= count; i++)
        {
            float s = 2f * i / count - 1, key = Noise(p.Seed, i);
            float wave = Sin(5 * s + p.Time * 8) + .5f * Sin(12 * s - p.Time * 12);
            float h = (.91f + wave * .09f) * fade;
            Vector2 foot = p.Point(s, 0), top = foot + p.Y * h + d * (wave * .26f);
            if (i > 0)
            {
                Vector2 left = foot - p.X * (2f / count);
                Panel(l, left, foot, top, prev, ink.Base, .41f * fade, true);
                Panel(l, prev, top, top + d, prev + d, ink.Mid, fade * .8f, false);
                l.Line(prev + d, top + d, .105f, wave > .18f ? ink.Core : ink.Fleck, fade);
                l.Line(left, foot, .14f, ink.Edge, fade * .71f, true);
            }
            prev = top;
            float fall = Repeat(p.Time * (1.18f + key) + key, 1);
            Vector2 a = Vector2.Lerp(top, foot, fall * fall) + d * (.45f + .4f * key);
            Vector2 turn = Vector2.Lerp(top, foot, .58f) + d * (.52f + wave * .55f);
            l.Face(top, turn, foot + d, ink.Mid, .48f * fade);
            l.Line(top, a, .135f, ink.Mid, .52f * fade);
            if (key < .67f)
            {
                Vector2 splash = foot + d * (1 + .83f * key) + Vector2.up * (fall * (1 - fall) * 1.42f);
                l.Line(foot, splash, .085f, ink.Lit, fade * (1 - fall));
                l.Spot(splash, .081f, ink.Fleck, fade * (1 - fall));
            }
            l.Line(a, Vector2.Lerp(a, foot + d, .28f), .085f, ink.Fleck, .8f * fade);
            l.Spot(foot + d * fall, .065f + .057f * key, ink.Lit, fade * .8f, false, .62f);
            if (key > .42f && l.Detail > .28f)
                l.Spot(top + Vector2.up * (.44f * fall * (1 - fall) + .13f), .066f, ink.Core, fade * Sin(fall * PI));
        }
    }

    /// <summary>灵力薄幕以交错的菱面提示张力，脉冲沿两端移动。</summary>
    internal static void Lattice(InkLines l, in InkPose p, in Pigment ink)
    {
        float a = 1 - p.Phase;
        Vector2 d = Depth(p), up = p.Y * a;
        Vector2 u = p.At - p.X, v = p.At + p.X;
        Panel(l, u, v, v + up, u + up, ink.Base, .21f * a, true);
        l.Line(u, v, .16f, ink.Edge, a * .76f, true);
        l.Line(u + up, v + up, .12f, ink.Lit, a);
        l.Line(u, u + up, .14f, ink.Lit, a);
        l.Line(v, v + up, .14f, ink.Lit, a);
        int n = Clamp(CeilToInt(p.X.magnitude * (1.3f + l.Detail)), 4, 32);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n, wave = Pow(.5f + .5f * Cos(t * 12.56f - p.Time * 5), 5);
            Vector2 b = u + p.X * (2 * t), e = b + p.X * (2f / n);
            Vector2 m = (e + b + up) * .5f + d * .45f;
            l.Line(b, m, .075f, ink.Mid, (.29f + .49f * wave) * a);
            l.Line(m, e + up, .075f, ink.Fleck, (.22f + .51f * wave) * a);
            l.Line(b + up, m, .075f, ink.Lit, (.21f + .46f * wave) * a);
            l.Line(m, e, .075f, ink.Mid, (.28f + .50f * wave) * a);
            l.Spot(m, .06f + .06f * wave, ink.Core, (.32f + .66f * wave) * a);
            l.Line(b + d, e + d, .095f, ink.Fleck, (.5f + .45f * wave) * a);
        }
    }
}
