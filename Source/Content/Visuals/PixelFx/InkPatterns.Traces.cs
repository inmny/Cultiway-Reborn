using UnityEngine;
using static PixelFx.PixelMotion;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>即时触地和成片地表共用笔法。横纵轴限定这一笔的范围，进度决定退光。</summary>
internal static partial class InkPatterns
{
    /// <summary>挤开地面，浅裂口随冲击向两侧分开。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">脚点、方向与退光进度。</param>
    /// <param name="ink">地面色阶。</param>
    internal static void Fracture(InkLines l, in InkPose p, in Pigment ink)
    {
        float fade = 1 - p.Phase, reach = .43f + .57f * EaseOut(Saturate(p.Phase * 4));
        for (int i = 0; i < 3; i++)
        {
            float side = (i - 1) * .55f;
            Vector2 bend = p.Point(.22f, side * .52f);
            Vector2 tip = p.Point(reach * (.45f + .6f * Noise(p.Seed, i)), side);
            l.Face(p.Point(-.35f, side * .22f), bend, tip, ink.Base, .54f * fade, true);
            l.Line(p.At, bend, .15f, ink.Edge, fade, true);
            l.Line(bend, tip, .11f, ink.Edge, fade, true);
            l.Line(bend + Vector2.up * .09f, tip, .078f, ink.Fleck, .82f * fade, true);
        }
    }

    /// <summary>暗底上沿真实受力方向结出冰片与斜裂纹。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">结霜中心和范围。</param>
    /// <param name="ink">冰面色阶。</param>
    internal static void Rime(InkLines l, in InkPose p, in Pigment ink)
    {
        float fade = 1 - p.Phase, q = Noise(p.Seed, 19);
        Vector2 left = p.Point(-.83f, .16f), tip = p.Point(.56f, .34f + .48f * q);
        Vector2 lip = p.Point(.09f, -.36f), end = p.Point(.95f, -.28f);
        l.Face(left, tip, lip, ink.Mid, .73f * fade, true);
        l.Face(lip, tip, end, ink.Base, .78f * fade, true);
        l.Line(left, p.At, .103f, ink.Edge, fade, true);
        l.Line(p.At, tip, .09f, ink.Fleck, fade, true);
        l.Line(lip, end, .092f, ink.Lit, fade, true);
        if (q > .45f && l.Detail > .26f)
            Crystal(l, p.At, p.Y * .58f + Vector2.up * .2f, .14f, ink, fade, true);
    }

    /// <summary>炭痕先暗，余火断续浮起。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">余火位置、范围和经过的秒数。</param>
    /// <param name="ink">焰色。</param>
    internal static void Coals(InkLines l, in InkPose p, in Pigment ink)
    {
        float fade = 1 - p.Phase, q = Noise(p.Seed, 8);
        float flicker = .61f + .39f * Sin(p.Time * 13 + q * 17);
        // 分成不等长的焦斑，沿裂口间歇透出红光。
        Vector2 a = p.Point(-.67f, .22f), b = p.Point(.61f, -.29f);
        l.Face(a, p.Point(-.17f, -.41f), b, "#442533", fade * .81f, true);
        l.Face(a, p.Point(.23f, .38f), b, ink.Edge, fade * .87f, true);
        l.Line(Vector2.Lerp(a, p.At, .31f), p.At, .11f, ink.Mid, fade * flicker, true);
        l.Spot(b, .07f, ink.Lit, fade * flicker, true);
        if (l.Detail < .15f) return;
        for (int i = 0; i < 2; i++)
        {
            float t = Repeat(p.Time * 1.91f + q + i * .42f, 1);
            Vector2 root = p.Point(i * .69f - .43f, .1f);
            Vector2 tip = root + new Vector2((q - .42f) * t * .63f, (.28f + .63f * flicker) * t);
            float glow = fade * Sin(PI * t);
            l.Face(root - p.X * .18f, root + p.X * .14f, tip, ink.Mid, glow, true);
            l.Line(Vector2.Lerp(root, tip, .68f), tip, .11f, ink.Core, glow, true);
        }
    }

    /// <summary>浅水沿椭圆弧扩散，留出断口。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">水面中心和水波范围。</param>
    /// <param name="ink">水面色阶。</param>
    internal static void Ripples(InkLines l, in InkPose p, in Pigment ink)
    {
        float r = .22f + .85f * EaseOut(p.Phase), fade = 1 - p.Phase;
        int n = l.Detail > .5f ? 14 : 8;
        for (int i = 0; i < n; i++)
        {
            if (Noise(p.Seed, i) < .23f) continue;
            float angle = i * (2 * PI / n) + p.Seed % 7;
            Vector2 a = Shell(p, angle, r), b = Shell(p, angle + 5.9f / n, r);
            l.Line(a, b, .14f, ink.Base, .84f * fade, true);
            l.Line(a + Vector2.up * .055f, b, .076f, ink.Fleck, fade, true);
        }
    }

    /// <summary>泥浆深浅由积水斑块与翻出的湿泥边组成。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">泥槽中心与范围。</param>
    /// <param name="ink">湿土色阶。</param>
    internal static void Silt(InkLines l, in InkPose p, in Pigment ink)
    {
        float q = Noise(p.Seed, 7), fade = 1 - p.Phase;
        float wave = .5f + .5f * Sin(p.Time * 3.6f + q * 12);
        float radius = p.X.magnitude * (.43f + .45f * q);
        l.Spot(p.At, radius, ink.Edge, fade, true, .5f);
        Vector2 end = p.Point(.76f, .14f), lip = p.Point(.13f, -.34f);
        l.Face(p.Point(-.69f, 0), lip, end, ink.Mid, fade * .71f, true);
        l.Line(lip, end, .14f, ink.Base, fade, true);
        l.Line(lip, Vector2.Lerp(lip, end, .26f + .45f * wave), .078f, ink.Lit, .71f * fade, true);
        if (q < .44f)
            l.Spot(p.Point(-.25f, .26f), .09f + .08f * wave, ink.Fleck, wave * fade, true, .55f);
    }

    /// <summary>湿热接触只升起细汽。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">触地位置与范围。</param>
    /// <param name="ink">汽雾色阶。</param>
    internal static void Steam(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int i = 0; i < 3; i++)
        {
            float t = Saturate(p.Phase * 1.35f - .17f * i);
            Vector2 at = p.Point(.24f * Sin(i * 2.4f + t * 5), .2f * (i - 1)) + Vector2.up * t;
            l.Spot(at, .16f + t * .29f, ink.Core, .58f * Sin(t * PI), true, .76f);
        }
    }
}
