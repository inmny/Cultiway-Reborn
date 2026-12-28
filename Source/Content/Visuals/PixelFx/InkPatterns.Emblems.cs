using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>花瓣由暗缘、折面和亮脊组成，先抽出花心再展外瓣。</summary>
    internal static void Lotus(InkLines l, in InkPose p, in Pigment ink)
    {
        float a = Envelope(p.Phase);
        var foot = p.At - Vector2.up * .54f;
        l.Spot(foot, 2 * a, ink.Edge, .63f * a, true, .26f);
        for (int i = -4; i <= 4; i++)
        {
            float t = EaseOut((p.Phase - .025f * Abs(i)) * 2.8f);
            var dir = Ray(PI * .5f + i * (.13f + .21f * t));
            var tip = foot + dir * (t * (2.56f - .13f * Abs(i) + .14f * Sin(p.Time * 6 + i)));
            var bend = Vector2.Lerp(foot, tip, .57f);
            var side = Vector2.Perpendicular(dir) * (.42f * a);
            l.Face(foot, bend + side, tip, ink.Edge, a, true);
            l.Face(foot, bend - side, tip, ink.Edge, a, true);
            l.Face(foot, bend + side * .8f, tip, ink.Base, a, true);
            l.Face(foot, bend - side * .8f, tip, ink.Mid, a, true);
            l.Line(bend - side * .8f, tip, .09f, ink.Lit, a, true);
            l.Spot(tip, .07f, ink.Core, a, true);
        }
        Glint(l, foot, .23f * a, ink, a);
    }

    /// <summary>七柄残兵依次破土，剑格留在脚下，火沿剑脊走向尖端。</summary>
    internal static void Blades(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int i = -3; i <= 3; i++)
        {
            float t = Saturate(p.Phase * 1.3f - Abs(i) * .09f), a = Envelope(t);
            var d = Ray(PI * .5f + .39f * i);
            var s = Vector2.Perpendicular(d);
            var grip = p.At + d * (.77f * a) - Vector2.up * (.32f + .65f * (1 - a));
            var tip = grip + d * ((2.05f - .18f * Abs(i)) * EaseOut(t * 4));
            var shoulder = grip + d * .22f;
            l.Line(grip - d * .45f, grip, .18f, ink.Edge, a, true);
            l.Line(grip - s * .38f, grip + s * .38f, .16f, ink.Edge, a, true);
            l.Line(grip - s * .28f, grip + s * .28f, .078f, ink.Lit, a, true);
            l.Face(grip - s * .17f, grip + s * .17f, tip, ink.Edge, a, true);
            l.Face(shoulder, shoulder + s * .14f, tip, ink.Mid, a, true);
            l.Line(shoulder - s * .11f, tip, .083f, ink.Lit, a, true);
            l.Spot(Vector2.Lerp(shoulder, tip, Repeat(t * 2, 1)), .095f, ink.Core, a, true);
        }
    }

    private delegate void Emblem(InkLines l, Vector2 at, float t, float a, bool rear, in Pigment ink);

    /// <summary>前后交错的椭圆轨迹。身后的印记整枚退后，回噬时整圈逐渐收紧。</summary>
    private static void Orbit(InkLines l, in InkPose p, in Pigment ink, Emblem stamp, int count, float turns, bool inward)
    {
        float a = Envelope(p.Phase), r = inward ? 1 - p.Phase * p.Phase : EaseOut(p.Phase * 3);
        for (int i = 0; i < count; i++)
        {
            float theta = PI * 2 * (i / (float)count + turns * p.Phase) + .4f;
            float t = p.Time + i;
            var d = Ray(theta);
            var at = p.At + new Vector2(d.x * 1.84f, .43f + d.y * 1.08f + .19f * Sin(t * 7)) * r;
            stamp(l, at, t, a, d.y > 0, ink);
        }
    }

    /// <summary>青焰拖尾，暗眼与额火分开。</summary>
    private static void Mask(InkLines l, Vector2 at, float t, float a, bool rear, in Pigment ink)
    {
        var next = at;
        for (int j = 1; j <= 7; j++)
        {
            float u = j / 7f;
            var tail = at + new Vector2(.42f * Sin(t * 7 + u * 4), -1.12f) * u;
            l.Line(next, tail, .66f * (1 - u), ink.Base, a, rear);
            l.Line(next, tail, .36f * (1 - u), ink.Lit, a, rear);
            next = tail;
        }
        l.Spot(at, .52f, ink.Mid, .34f * a, rear);
        l.Spot(at, .35f, ink.Edge, a, rear);
        l.Spot(at, .28f, ink.Lit, a, rear);
        l.Spot(at + Vector2.up * .13f, .14f, ink.Core, a, rear);
        for (int side = -1; side <= 1; side += 2)
            l.Spot(at + new Vector2(side * .13f, -.06f), .081f, ink.Edge, a, rear, 1.48f);
    }

    /// <summary>符纸有折角、朱砂篆和一道封印。</summary>
    private static void Seal(InkLines l, Vector2 at, float t, float a, bool rear, in Pigment ink)
    {
        var d = Ray(PI * .5f + .3f * Sin(t * 4));
        var s = Vector2.Perpendicular(d);
        var top = at + d * .41f;
        var low = at - d * .46f;
        l.Line(top, low, .59f, ink.Edge, a, rear);
        l.Line(top, low, .44f, ink.Lit, a, rear);
        l.Line(top + s * .15f, low + s * .15f, .075f, ink.Core, a, rear);
        l.Line(top - s * .16f, top + s * .16f, .11f, ink.Fleck, a, rear);
        for (int i = 0; i < 3; i++)
        {
            var step = at + d * (.21f - i * .2f);
            l.Line(step + s * .12f, step - s * .12f - d * .08f, .08f, ink.Fleck, a, rear);
        }
        l.Line(top - d * .12f, low, .08f, ink.Fleck, a, rear);
        l.Face(low - s * .21f, low + s * .21f, low + s * .3f - d * .43f, ink.Base, a, rear);
    }

    /// <summary>两片鞘翅开合，用红点指明命门。</summary>
    private static void Wings(InkLines l, Vector2 at, float t, float a, bool rear, in Pigment ink)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var tip = at + new Vector2(.48f * side, .29f + .22f * Cos(23 * t));
            l.Face(at, tip, tip - Vector2.up * .34f, ink.Core, .86f * a, rear);
            l.Line(at, tip, .08f, ink.Edge, a, rear);
        }
        l.Spot(at, .23f, ink.Edge, a, rear, 1.35f);
        l.Spot(at, .16f, ink.Lit, a, rear, 1.32f);
        l.Line(at - Vector2.up * .21f, at + Vector2.up * .19f, .08f, ink.Base, a, rear);
        l.Spot(at + Vector2.up * .18f, .09f, ink.Fleck, a, rear);
    }

    internal static void Wraiths(InkLines l, in InkPose p, in Pigment ink) => Orbit(l, p, ink, Mask, 3, .76f, false);
    internal static void Returning(InkLines l, in InkPose p, in Pigment ink) => Orbit(l, p, ink, Mask, 4, -1, true);
    internal static void Talismans(InkLines l, in InkPose p, in Pigment ink) => Orbit(l, p, ink, Seal, 5, .31f, false);
    internal static void Swarm(InkLines l, in InkPose p, in Pigment ink) => Orbit(l, p, ink, Wings, 6, 1.32f, false);

    private static readonly Vector2[] Dipper =
    {
        new(-2.15f, 1.5f), new(-1.62f, .57f), new(-.56f, .88f), new(-.8f, 1.78f),
        new(.08f, 2.16f), new(1.08f, 2.02f), new(2, 1.45f)
    };

    /// <summary>七星逐一亮起，斗柄随最后一枚方孔钱落下。</summary>
    internal static void Constellation(InkLines l, in InkPose p, in Pigment ink)
    {
        var last = p.At;
        float a = Envelope(p.Phase);
        for (int i = 0; i < Dipper.Length; i++)
        {
            float t = Saturate(p.Phase * 2.6f - i * .22f);
            if (t <= 0) break;
            var at = p.At + Dipper[i] * EaseOut(t * 2);
            if (i > 0) l.Line(last, at, .088f, ink.Core, a, true);
            if (i == 3) l.Line(at, p.At + Dipper[0], .088f, ink.Lit, a, true);
            Glint(l, at, .14f + .1f * Sin(PI * t), ink, a);
            last = at;
        }
        var coin = p.At + Vector2.up * (1.26f - SmoothStep(0, 1, (p.Phase - .68f) * 3));
        l.Spot(coin, .46f, ink.Edge, a);
        l.Spot(coin, .4f, ink.Lit, a);
        l.Spot(coin, .31f, ink.Mid, a);
        l.Line(coin - Vector2.up * .06f, coin + Vector2.up * .06f, .23f, ink.Core, a);
        l.Spot(coin, .12f, ink.Edge, a);
    }
}
