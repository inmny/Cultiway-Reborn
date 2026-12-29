using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>三枚阳爻自下而上翻成断爻。方孔钱另循原有卦币轨迹绕身。</summary>
    internal static void Trigram(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Time * 2.3f, s = p.Scale;
        for (int i = 0; i < 3; i++)
        {
            float gap = .17f * SmoothStep(0, 1, Sin(t - i));
            var center = p.At + Vector2.up * ((1.32f + .26f * i + .05f * Sin(t)) * s);
            foreach (int side in SidesOfLot)
            {
                var from = center + Vector2.right * (gap * side * s);
                var to = center + Vector2.right * (.62f * side * s);
                l.Line(from, to, s * .18f, ink.Edge);
                l.Line(from, to, s * .096f, ink.Lit);
                l.Spot(to, s * .05f, ink.Core);
            }
        }
    }
    private static readonly int[] SidesOfLot = { -1, 1 };

    /// <summary>罗盘贴地，内圈转、外圈定，红针摆动时扫过十二刻。</summary>
    internal static void Luopan(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Time * 1.7f, s = p.Scale;
        var at = p.At + Vector2.down * (.12f * s);
        Loop(l, at, 1.46f * s, .53f, 0, t, ink);
        Loop(l, at, .83f * s, .53f, 0, -t, ink);
        for (int i = 0; i < 12; i++)
        {
            var axis = Ray(i * PI / 6);
            axis.y *= .53f;
            l.Line(at + axis * (1.04f * s), at + axis * (1.35f * s), .083f * s, i % 3 == 0 ? ink.Core : ink.Mid);
        }
        var hand = Ray(.75f * Sin(t) + .24f * t);
        hand.y *= .53f;
        l.Line(at - hand * (.85f * s), at + hand * (1.31f * s), .12f * s, ink.Fleck);
        l.Spot(at + hand * (1.31f * s), .12f * s, ink.Core);
    }

    /// <summary>斗柄随呼吸轻摆，七点沿星链依次明暗。</summary>
    internal static void SevenLights(InkLines l, in InkPose p, in Pigment ink)
    {
        var last = p.At;
        float s = p.Scale, t = p.Time;
        var first = p.At;
        for (int i = 0; i < 7; i++)
        {
            float u = .5f + .5f * Cos(3 * t - i * .93f);
            var at = p.At + (DipperStars[i] + new Vector2(.13f * Sin(t), .14f * Sin(t * 1.5f + i * .3f))) * s;
            if (i == 0) first = at;
            else l.Line(last, at, .052f * s, ink.Lit, .77f, true);
            if (i == 3) l.Line(at, first, .052f * s, ink.Lit, .77f, true);
            l.Spot(at, (.12f + .091f * u) * s, ink.Mid);
            l.Spot(at, (.067f + .065f * u) * s, ink.Core);
            if (u > .65f) l.Line(at - Vector2.up * .22f * s, at + Vector2.up * .22f * s, .054f * s, ink.Core, u);
            last = at;
        }
    }
    private static readonly Vector2[] DipperStars = [new(-.4f,1.85f),new(-1.32f,1.64f),new(-1.09f,1.02f),
        new(-.36f,1.18f),new(.3f,1.65f),new(.85f,1.52f),new(1.48f,1.13f)];
}
