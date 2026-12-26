using UnityEngine;
using static PixelFx.PixelMotion;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>把实际尺寸中超出原型的部分平滑压到零至一之间。只用于纹理和余势，不能再乘到射程上。</summary>
    /// <param name="scale">本拍实际倍率。</param>
    internal static float Expansion(float scale)
    {
        float extra = Max(0, scale - 1);
        return extra / (extra + 1);
    }

    /// <summary>沿已走过的一段放电。两端固定，先从内侧节点引出短叉，再叠跳动的主芯。</summary>
    /// <param name="l">本段独占的笔画。</param>
    /// <param name="p">横轴是实际位移，纵轴可限定分叉朝向，进度是该段的退光比例。</param>
    /// <param name="ink">电弧色阶。</param>
    internal static void Discharge(InkLines l, in InkPose p, in Pigment ink)
    {
        float length = p.X.magnitude;
        if (length < .035f || p.Phase >= 1) return;
        Vector2 axis = p.X / length, side = Vector2.Perpendicular(axis);
        float growth = Expansion(p.Scale), fade = 1 - p.Phase;
        float pulse = .81f + .19f * Cos(44 * p.Time + p.Seed % 13);
        int count = Clamp(CeilToInt(length * 4), 3, 16);
        float reach = Min(1, length * 1.6f) * (.42f + 1.37f * growth);
        Vector2 last = p.At;
        for (int i = 1; i <= count; i++)
        {
            float u = (float)i / count;
            float jump = Noise(p.Seed, i) - .5f + .24f * Sin(33 * p.Time + i * 4);
            Vector2 node = p.At + p.X * u + side * (i == count ? 0 : jump * reach * .38f);
            float light = fade * pulse * Saturate((fade - .22f * Noise(p.Seed, i + 14)) * 4);
            if (i < count && l.Detail > .1f)
            {
                // 多出来的能量向外分流。每支独立涨落，颜色先从末梢退回。
                float bias = Noise(p.Seed + 11, i);
                float amount = Saturate((.47f + growth - bias) * 3) * l.Detail;
                float beat = .72f + .28f * Sin(29 * p.Time + i * 2.7f + p.Seed % 7);
                Vector2 outwards = p.Y == Vector2.zero ? side * ((i & 1) == 0 ? 1 : -1) : p.Y;
                Vector2 drift = axis * (.52f * Noise(p.Seed - 2, i) - .4f);
                Vector2 span = (outwards + drift) * (reach * beat * (.65f + bias));
                Vector2 a = node;
                for (int j = 1; j <= 4 && amount > 0; j++)
                {
                    Vector2 b = node + span * (j * .25f) + axis * ((Noise(p.Seed + i, j) - .5f) * reach * .41f);
                    float alpha = light * amount * Saturate(beat * 2 - j * .12f);
                    l.Line(a, b, .18f - j * .025f, ink.Mid, alpha, p.Behind);
                    l.Line(a, b, .083f, j <= 2 ? ink.Core : ink.Lit, alpha, p.Behind);
                    if (j == 2 && growth > 0 && l.Detail > .5f)
                    {
                        Vector2 spur = b + span * .17f - axis * (.32f * reach);
                        l.Line(b, spur, .08f, ink.Lit, alpha * growth);
                    }
                    a = b;
                }
            }
            float width = (.13f + .11f * growth) * (.77f + .47f * Noise(p.Seed + 5, i)) * (.52f + .48f * fade);
            if (l.Detail > .28f) l.Line(last, node, width * 3.4f, ink.Mid, .29f * light, true);
            l.Line(last, node, width * 1.93f, ink.Base, light, p.Behind);
            l.Line(last, node, width * 1.38f, ink.Lit, light, p.Behind);
            l.Line(last, node, .088f, ink.Core, light * Saturate(fade * 2.5f - .68f), p.Behind);
            last = node;
        }
    }

    /// <summary>环绕挂点的流风。背面先卷起，近面扫过脚边，沿实际步向拖出收尖的尾迹。</summary>
    /// <param name="l">本拍独占的笔画。</param>
    /// <param name="p">两轴为回旋范围，厚度向量为最近的实际位移，进度为散开比例。</param>
    /// <param name="ink">风的暗边、迎光面和亮芯。</param>
    internal static void Slipstream(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, fade = 1 - t * t, growth = Expansion(p.Scale);
        float turn = EaseOut(t);
        // 迎风端快，旧尾逐渐断开。增量按流线逐条显出，远景保留两条主线。
        for (int i = 0; i < 6; i++)
        {
            float opacity = fade * (i < 2 ? 1 : Saturate(1 + growth * 5 - (i - 1)) * l.Detail);
            if (opacity <= .02f) continue;
            float offset = Noise(p.Seed, i);
            float radius = (.56f + .44f * turn) * (1 - i * .085f);
            float angle = .55f + i * 2.36f + offset * .69f + turn * (6.3f + 2.6f * offset);
            float sweep = (.78f + 1.4f * Sin(PI * Sqrt(t))) * (1 - i * .074f);
            int n = 8 + (int)(8 * l.Detail);
            Vector2 last = default;
            for (int j = 0; j <= n; j++)
            {
                float u = (float)j / n, a = angle - sweep * (1 - u);
                float roll = Sin(a), taper = Sin(PI * u);
                float tail = (1 - u) * (1 - u);
                float arc = radius * (.72f + .28f * u + .45f * tail);
                Vector2 at = p.Point(Cos(a) * arc, roll * arc) - p.Extrusion * tail;
                at.y += (.22f + growth) * tail + (.1f + .28f * i) * (.5f + .5f * roll) + .12f * t * i;
                if (j > 0)
                {
                    float width = (.19f + .12f * growth) * (.18f + taper) * (1 - i * .095f);
                    bool rear = roll > 0 || i > 1;
                    if (j > n / 3 && l.Detail > .35f)
                    {
                        Vector2 rim = Vector2.up * (.12f + .21f * taper);
                        l.Line(last + rim, at + rim, .08f, ink.Lit, opacity * taper * .74f, rear);
                    }
                    l.Line(last, at, width * 1.65f, ink.Base, opacity * .68f, rear);
                    l.Line(last, at, width, ink.Lit, opacity, rear);
                    if (u > .32f && u < .88f) l.Line(last, at, .084f, ink.Core, opacity, rear);
                }
                last = at;
            }
            if (l.Detail > .25f)
            {
                Vector2 tip = last + Ray(angle) * (.13f + t * .4f);
                l.Line(tip, tip + Ray(angle + 1.6f) * .18f, .09f, ink.Core, opacity);
                // 卷起的碎叶沿切向错开，顶端先亮后暗。
                Vector2 drift = Ray(angle + 1.57f);
                for (int j = 0; j < 3; j++)
                {
                    float u = Repeat(t * 1.65f + offset + j * .33f, 1);
                    Vector2 leaf = tip + drift * (.18f + .97f * u) + Vector2.up * (u * (.28f + growth));
                    Vector2 vein = Ray(angle + 7 * u) * .19f;
                    float alpha = Sin(PI * u) * opacity;
                    l.Line(leaf - vein, leaf, .14f, ink.Mid, alpha);
                    l.Line(leaf, leaf + vein * .52f, .09f, ink.Core, alpha);
                }
            }
        }
    }
}
