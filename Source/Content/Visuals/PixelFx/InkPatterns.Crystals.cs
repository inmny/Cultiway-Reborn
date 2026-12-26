using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>从根到尖画有肩部和暗面的冰棱。小碎晶与高棱共用受光方向。</summary>
    /// <param name="l">本次取样的笔画。</param>
    /// <param name="root">晶根。</param>
    /// <param name="axis">根到尖的实际投影。</param>
    /// <param name="width">截面半宽。</param>
    /// <param name="ink">材质色阶。</param>
    /// <param name="alpha">结晶或退光程度。</param>
    /// <param name="rear">是否处于人物背后。</param>
    private static void Crystal(InkLines l, Vector2 root, Vector2 axis, float width, in Pigment ink, float alpha, bool rear)
    {
        if (axis.sqrMagnitude < .0025f || alpha < .02f) return;
        Vector2 tip = root + axis;
        Vector2 across = Vector2.Perpendicular(axis.normalized) * width;
        if (across.x > 0) across = -across;
        Vector2 left = root + axis * .54f + across;
        Vector2 right = root + axis * .37f - across;
        Vector2 ridge = root + axis * .61f + across * .13f;
        l.Face(root, left, tip, ink.Base, alpha, rear);
        l.Face(root, right, tip, ink.Edge, alpha, rear);
        l.Face(root, left, ridge, ink.Mid, alpha, rear);
        l.Face(left, ridge, tip, ink.Fleck, alpha, rear);
        l.Face(ridge, right, tip, ink.Lit, alpha * .8f, rear);
        l.Line(left, tip, .084f, ink.Core, alpha, rear);
        if (width > .12f && l.Detail > .27f)
        {
            l.Line(right, tip, .09f, ink.Base, alpha, rear);
            l.Line(root + axis * .15f, ridge, .083f, ink.Fleck, alpha, rear);
            l.Line(ridge, tip, .11f, ink.Core, alpha, rear);
        }
    }

    /// <summary>晶簇依次破土、开裂、回落。主棱与侧棱共用一个生长中心，近景才补飞屑。</summary>
    /// <param name="l">本簇独占的笔画。</param>
    /// <param name="p">根脚、横向半宽、主棱投影和本簇的寿命进度。</param>
    /// <param name="ink">结晶的材质色阶。</param>
    internal static void Outcrop(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, rise = EaseOut(Saturate(t * 4.9f));
        float fall = Saturate((t - .38f - .17f * Noise(p.Seed, 0)) * 2.4f);
        float fade = 1 - fall * fall;
        l.Line(p.At - p.X, p.At + p.X * .87f, .14f, ink.Edge, fade * .7f, true);
        Vector2 peak = p.Y * (rise * fade);
        Crystal(l, p.At, peak, p.X.magnitude * (.55f + .26f * rise), ink, fade, true);
        if (l.Detail < .18f) return;
        for (int i = 0; i < 2; i++)
        {
            float sign = i == 0 ? 1 : -1;
            float delay = Noise(p.Seed, 8 + i);
            Vector2 basePoint = p.At + p.X * (sign * .55f);
            Vector2 tilt = p.X * (sign * (.84f + 1.44f * delay));
            Vector2 axis = (peak * (.34f + delay * .32f) + tilt * fade) * Saturate(t * 6 - delay);
            Crystal(l, basePoint, axis, p.X.magnitude * .46f, ink, fade, true);
            float flight = Saturate((t - .36f - delay * .14f) * 2);
            if (flight <= 0 || flight >= 1 || l.Detail < .44f) continue;
            Vector2 chip = basePoint + p.Y * (.44f * (1 - flight)) + tilt * flight +
                Vector2.up * (flight * (1 - flight) * 1.48f);
            l.Line(chip, chip + Ray(flight * 8 + i) * .13f, .092f, ink.Core, 1 - flight);
        }
    }

    /// <summary>从内圈卷向外缘的断续雪流。厚浪留在人物后方，近侧只带起少量轻晶。</summary>
    /// <param name="l">本拍的数值笔画。</param>
    /// <param name="p">风眼和实际覆盖半轴，进度为成形强度。</param>
    /// <param name="ink">冰雪色阶。</param>
    internal static void Flurry(InkLines l, in InkPose p, in Pigment ink)
    {
        float r = p.X.magnitude, power = p.Phase;
        if (r < .04f || power < .01f) return;
        float growth = Expansion(p.Scale);
        float turn = p.Time * 3.6f + p.Seed % 19;
        int steps = Clamp(CeilToInt(10 + r * 3 * l.Detail), 12, 30);
        float spread = .46f + power * .54f;
        // 留出风眼，两股主流与外缘的碎浪按不同半径推移。线宽只随材质轻微增厚。
        for (int i = 0; i < 5; i++)
        {
            float q = Noise(p.Seed, i);
            float alpha = power * (i < 2 ? 1 : l.Detail * (.56f + .4f * q));
            if (alpha < .04f) continue;
            float angle = turn + i * 2.81f + .38f * Sin(p.Time * 2 + i);
            float inner = i < 2 ? .09f : .33f + .31f * q;
            float sweep = i < 2 ? 3.76f : 1.33f + q;
            Vector2 last = default;
            for (int j = 0; j <= steps; j++)
            {
                float u = (float)j / steps;
                float a = angle + sweep * u;
                float curl = Sin(u * 14 - p.Time * 9 + i);
                float reach = Mathf.Lerp(inner, .94f - .08f * q, u) + .022f * curl;
                Vector2 at = Shell(p, a, reach * spread);
                float crest = Sin(PI * u) * (.72f + .28f * curl);
                float width = (.26f + .39f * growth) * crest * (i < 2 ? 1.56f : .85f);
                float light = alpha * Saturate(crest * 2.4f);
                if (j > 0)
                {
                    // 迎风面与背风面分开，亮雪地上也能看见卷起的浪脊。
                    Vector2 rim = Ray(a) * (width * .38f);
                    l.Line(last, at, width * 1.47f, ink.Edge, light * .87f, true);
                    l.Line(last, at, width, ink.Base, light, true);
                    l.Line(last + rim, at + rim, width * .72f, ink.Mid, light, true);
                    if (curl > -.38f) l.Line(last + rim, at + rim, width * .37f, ink.Core, light, true);
                    if (curl > .3f && j % 3 == 0 && l.Detail > .25f)
                        Crystal(l, at + rim, Ray(a + .84f) * (.32f + width), .19f, ink, light, true);
                }
                last = at;
            }
        }
        // 碎片按自己的半径和速度飞旋，越过近侧后沉回地面。
        int count = 6 + (int)((14 + growth * 32) * l.Detail);
        for (int i = 0; i < count; i++)
        {
            float q = Noise(p.Seed, i + 7);
            float t = Repeat(p.Time * (.7f + .42f * q) + Noise(p.Seed, i + 61), 1);
            float a = turn + i * 2.4f + t * .93f;
            float air = Sin(t * PI), alpha = air * power;
            Vector2 at = Shell(p, a, (.32f + .59f * q) * spread) + Vector2.up * (.49f * air);
            Vector2 tangent = Ray(a + 1.81f);
            bool rear = Sin(a) > -.5f;
            if (i % 3 == 0)
                Crystal(l, at, tangent * ((.22f + .44f * q) * air), .12f, ink, alpha, rear);
            else
            {
                l.Line(at, at + tangent * .28f, .105f, ink.Base, alpha * .85f, rear);
                l.Spot(at, .085f, ink.Core, alpha, rear);
            }
        }
    }
}
