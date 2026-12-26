using UnityEngine;
using static PixelFx.PixelMotion;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>接触只取真实来向、位置与受力；无目标的散去只沿来路回暗。尺寸均以地格为单位。</summary>
internal static partial class InkPatterns
{
    /// <summary>在来侧短暂压亮。高光与来向一致，侧面留给材质本身。</summary>
    /// <param name="l">本拍独占笔画。</param>
    /// <param name="p">触点、来向和横向，进度为冲击经过的比例。</param>
    /// <param name="ink">本次材质色阶。</param>
    internal static void Contact(InkLines l, in InkPose p, in Pigment ink)
    {
        float flash = Saturate(1 - p.Phase * 3.6f);
        if (flash <= 0) return;
        Vector2 reach = p.X * (.62f * flash * p.Scale);
        Vector2 side = p.Y * ((.12f + .21f * flash) * p.Scale);
        Vector2 root = p.At - reach * .37f;
        l.Face(p.At + reach * .32f, root + side, root - reach, ink.Mid, .87f * flash);
        l.Face(p.At + reach * .32f, root - side, root - reach, ink.Lit, .93f * flash);
        l.Line(root - reach * .55f, p.At, .115f, ink.Core, flash);
        l.Spot(p.At, .18f * p.Scale, ink.Core, flash);
    }

    /// <summary>沿挡面向两侧泄力，短屑只退向来侧。</summary>
    /// <param name="l">本次独占笔画。</param>
    /// <param name="p">挡点、入射方向与切线。</param>
    /// <param name="ink">入射材质色阶。</param>
    internal static void Deflect(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, fade = 1 - t;
        float spread = .19f + EaseOut(t) * .89f;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 start = p.At - p.X * (.08f + .24f * t);
            Vector2 mid = start + p.Y * (sign * spread * .64f);
            Vector2 end = start + (p.Y * sign - p.X * .43f) * spread;
            l.Line(start, mid, .23f, ink.Base, fade);
            l.Line(mid, end, .17f, ink.Mid, fade);
            l.Line(start, mid, .12f, ink.Core, fade);
            l.Line(mid, end, .083f, ink.Fleck, fade);
            if (l.Detail < .25f) continue;
            for (int i = 0; i < 3; i++)
            {
                Vector2 at = mid - p.X * (t * (.57f + Noise(p.Seed, i))) + p.Y * (sign * (i - 1) * spread * .39f);
                l.Line(at, at - p.X * .22f, .09f, ink.Lit, fade);
            }
        }
    }

    /// <summary>把压碎点还原到地面与离地高度，重用受力碎石的抛落。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">厚度向量是受力点的离地投影。</param>
    /// <param name="ink">岩石色阶。</param>
    internal static void Crushed(InkLines l, in InkPose p, in Pigment ink) =>
        Rubble(l, new(p.At - p.Extrusion, p.X, p.Extrusion, p.Time * 1.45f, p.Phase, p.Scale, p.Seed), ink);

    /// <summary>裂片从迎击面翻出，冰棱沿受力方向散开。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">接触姿态和寿命进度。</param>
    /// <param name="ink">晶体色阶。</param>
    internal static void Splinters(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, fade = 1 - t * t;
        int count = 4 + (int)(l.Detail * 6);
        for (int i = 0; i < count; i++)
        {
            float q = Noise(p.Seed, i);
            Vector2 dir = (Ray(i * 2.4f + p.Seed % 7) + .33f * p.X).normalized;
            Vector2 at = p.At + dir * ((.13f + EaseOut(t) * (.42f + q)) * p.Scale);
            at.y += t * (.75f + q - t * 2.13f);
            Vector2 axis = (dir - Vector2.up * (t * .49f)) * ((.24f + .42f * q) * fade * p.Scale);
            Crystal(l, at, axis, (.078f + .092f * q) * fade, ink, fade, false);
        }
    }

    /// <summary>余电从触点向外跳，侧枝先灭，节点回闪一次。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">真实触点与电流来向。</param>
    /// <param name="ink">电弧色阶。</param>
    internal static void Forks(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, flash = Saturate(1 - Abs(t - .46f) * 8);
        int count = 3 + (int)(l.Detail * 2);
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Ray(i * 2.4f + .65f * Noise(p.Seed, i));
            Vector2 end = dir * ((.58f + .91f * Noise(p.Seed + 5, i)) * p.Scale * (.79f + .32f * flash));
            Discharge(l, new(p.At, end, default, p.Time, t, .82f, p.Seed + i), ink);
        }
        l.Spot(p.At, .16f, ink.Core, Max(1 - t * 3, flash));
    }

    /// <summary>接触时挤开火舌，外缘卷起，炭星落后于焰尖。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">接触点、来向与进度。</param>
    /// <param name="ink">火焰色阶。</param>
    internal static void Flare(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, fade = 1 - t;
        for (int i = 0; i < 3 + (int)(l.Detail * 4); i++)
        {
            float q = Noise(p.Seed, i);
            Vector2 dir = Ray(i * 2.4f) + p.X * .42f;
            Vector2 root = p.At + dir * (EaseOut(t) * .88f * p.Scale) + Vector2.up * (t * t);
            Vector2 tip = root + (dir * .51f + Vector2.up * (q + t)) * (p.Scale * fade);
            Vector2 side = Vector2.Perpendicular((tip - root).normalized) * (.23f * fade);
            l.Face(root - side, root + side, tip, ink.Mid, fade);
            l.Line(root, Vector2.Lerp(root, tip, .65f), .107f, ink.Lit, fade);
            l.Spot(tip, .084f, ink.Core, fade);
        }
    }

    /// <summary>沿已飞过的尾段拆散，碎片止在末端后方，落空时没有受击高光。</summary>
    /// <param name="l">独占笔画。</param>
    /// <param name="p">末点和投影后的来路。</param>
    /// <param name="ink">法体色阶。</param>
    internal static void Unravel(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, fade = 1 - t;
        int count = 3 + (int)(l.Detail * 7);
        for (int i = 0; i < count; i++)
        {
            float q = Noise(p.Seed, i);
            float u = (.08f + .89f * q) * fade;
            Vector2 at = p.Point(u, (Noise(p.Seed + 3, i) - .5f) * p.Scale * EaseOut(t));
            Vector2 end = at + p.X * (.18f * fade);
            l.Line(at, end, .16f * fade, ink.Base, fade);
            l.Line(at, end, .084f, i % 3 == 0 ? ink.Lit : ink.Mid, fade);
        }
    }
}
