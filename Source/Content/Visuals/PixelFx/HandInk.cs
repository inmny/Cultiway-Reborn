using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>显相与贴身法术共用掌弓和指节。腕点取自手臂或已确认的触点。</summary>
internal static class HandInk
{
    /// <summary>掌形的两个屏幕轴和对应的地面纵深。</summary>
    private readonly struct Palm(Vector2 root, Vector2 axis, Vector2 side, Vector2 depth)
    {
        internal Vector2 Point(float f, float x) => root + axis * f + side * x;
        internal float Foot(float f, float x) => depth.x * f + depth.y * x;
    }

    /// <summary>法相一手托珠，另一手随着发力稍后收指。</summary>
    internal static void Hold(InkLines l, in Pigment ink, Vector2 wrist, float size, int hand, float gather)
    {
        Vector2 axis = new Vector2(-hand * .41f, .86f) * size;
        Open(l, new Palm(wrist, axis, Vector2.Perpendicular(axis) * (hand * .83f), default),
            ink, size, 1 - .55f * gather, .93f, true);
    }

    /// <summary>两缕电弧从近地卷入掌心，落空不会显出巨掌。</summary>
    internal static void Gather(InkLines l, in InkPose p, in Pigment c)
    {
        float r = Lerp(1.47f, .39f, p.Phase);
        for (int j = -1; j <= 1; j += 2)
        {
            var last = p.At;
            for (int k = 1; k <= 6; k++)
            {
                float t = k / 6f;
                var next = p.At + p.Y * (j * t * r) - p.X * (t * (.51f + .19f * Sin(5 * k + 23 * p.Time)));
                l.Line(last, next, .16f, c.Base, 1 - t * .8f);
                l.Line(last, next, .085f, c.Lit, 1 - t * .7f);
                last = next;
            }
        }
    }

    /// <summary>实伤回执确定掌根，手腕先抬，指尖稍迟。掌背法纹随触点余电一同熄灭。</summary>
    internal static void Strike(InkLines l, in InkPose p, in Pigment c)
    {
        float rise = SmoothStep(0, 1, p.Time / .32f);
        float fall = SmoothStep(0, 1, (p.Time - .43f) / .41f);
        float size = (.82f + Min(4, p.Scale - 1) * 1.56f) * (.25f + .75f * rise) * (1 - .43f * fall);
        Vector2 side = Vector2.Perpendicular(p.X);
        // 朝镜头出掌时缩短可见掌面，斜向时见到较厚的掌侧。
        Vector2 length = p.X * ((.87f + .27f * Max(0, -p.X.y)) * size);
        Vector2 across = side * (.74f * size);
        var up = Vector2.up * (size * (.39f - .26f * fall));
        var palm = new Palm(p.At, length + up, across, new Vector2(length.y, across.y));
        float spread = SmoothStep(0, 1, (p.Time - .07f) / .32f) * (1 - fall);
        float alpha = 1 - fall;
        l.Spot(new Vector2(p.At.x, p.Ground), .42f * size, c.Edge, alpha * .36f, true, .56f);
        Open(l, palm, c, size, spread, alpha, false);
        for (int k = 0; k < 5; k++)
        {
            float lane = (k - 2) * .18f;
            var at = palm.Point(.51f, lane);
            var raw = palm.Point(.53f + .5f * spread, lane * 2);
            var fork = Vector2.Lerp(at, raw, .61f) + side * (Sin(42 * p.Time + k) * .08f * size);
            l.Part(palm.Foot(.63f, lane) - .07f * size);
            l.Line(at, fork, .047f * size, c.Core, alpha * .95f);
            l.Line(fork, raw, .028f * size, c.Lit, alpha * .83f);
        }
    }

    /// <summary>掌根、掌弓、拇指与四枚长短不同的指节沿同一对轴摆放。</summary>
    private static void Open(InkLines l, in Palm palm, in Pigment c, float size, float spread, float a, bool rear)
    {
        Vector2 wrist = palm.Point(0, 0);
        Vector2 bow = palm.Point(.47f, 0);
        if (!rear) l.Part(palm.Foot(.22f, 0));
        l.Line(wrist, bow, size * .62f, c.Edge, a, rear);
        l.Line(wrist, bow, size * .55f, c.Base, a, rear);
        l.Line(wrist, bow, size * .41f, c.Mid, a, rear);
        l.Between(ArtTiles.CloudCuff, palm.Point(-.22f, 0), palm.Point(.18f, 0), size * .66f, a, rear:rear);
        for (int i = 0; i < 5; i++)
        {
            bool thumb = i == 0;
            float x = thumb ? -.34f : (i - 2.37f) * .24f;
            float extend = SmoothStep(0, 1, (spread - .062f * i) * 1.38f);
            float length = (thumb ? .37f : .64f - Abs(i - 2) * .087f) * (.49f + .51f * extend);
            float root = thumb ? .16f : .45f;
            float tip = root + length;
            float reach = x * (thumb ? 1.47f + .64f * extend : 1.09f + .37f * extend);
            var from = palm.Point(root, x * .66f);
            var knuckle = palm.Point(root + length * .54f, (x + reach) * .48f) + Vector2.up * (.065f * size);
            var end = palm.Point(tip, reach);
            if (!rear) l.Part(palm.Foot(root + length * .56f, x));
            float w = (thumb ? .19f : .157f) * size;
            l.Line(from, knuckle, w * 1.29f, c.Edge, a, rear);
            l.Line(knuckle, end, w * 1.1f, c.Edge, a, rear);
            l.Line(from, knuckle, w, c.Mid, a, rear);
            l.Line(knuckle, end, w * .8f, c.Lit, a, rear);
            l.Spot(knuckle, w * .48f, c.Base, a, rear);
            l.Spot(knuckle + Vector2.up * (.2f * w), w * .26f, c.Lit, a, rear);
            l.Spot(end, w * .28f, c.Core, a, rear);
        }
        if (!rear) l.Part(palm.Foot(.23f, 0) - .055f * size);
        var seal = palm.Point(.32f, 0);
        l.Spot(seal, .144f * size, c.Edge, a, rear);
        l.Spot(seal, .107f * size, c.Lit, a, rear);
        l.Spot(seal, .067f * size, c.Core, a, rear);
    }
}
