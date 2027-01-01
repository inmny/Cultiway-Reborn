using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>肩根先抬，腕骨后折，再把力传至指端。羽片和翼膜使用同一套关节。</summary>
    private static void WingJoint(InkLines l, in Figure f, in Pigment c, int side, bool membrane)
    {
        float span = f.Step < 5 ? .67f : 1;
        float t = f.Time * (membrane ? 2.75f : 3.44f) + side * .13f;
        float beat = Sin(t);
        float s = f.Size * span;
        float lift = .51f * beat + .35f * f.Force;
        var root = f.Shoulder + new Vector2(side * .35f, -.09f) * s;
        var elbow = root + new Vector2(side * .79f, .47f + lift) * s;
        var wrist = elbow + new Vector2(side * (.89f + .23f * f.Force), .16f + .34f * Sin(t - .56f)) * s;
        int count = f.Step < 5 ? 4 : f.Step >= 7 ? 8 : 6;
        var previous = wrist;
        for (int i = 0; i < count; i++)
        {
            float u = i / (count - 1f), tilt = Sin(t - .83f - u * .84f);
            var start = Vector2.Lerp(elbow, wrist, u);
            var tip = start + new Vector2(side * (.12f + u * 1.43f + .21f * f.Force),
                -1.17f + u * (membrane ? .72f : 1.71f) + .57f * tilt) * s + f.Lag * (.34f + u * .46f);
            if (membrane)
            {
                if (i != 0)
                {
                    var scallop = (tip + previous) * .5f + Vector2.up * .25f * s;
                    l.Face(previous, start, scallop, c.Base, f.Alpha, true);
                    l.Face(start, tip, scallop, i % 2 == 0 ? c.Mid : c.Edge, f.Alpha, true);
                    l.Line(previous, scallop, .072f * s, c.Lit, .64f, true);
                }
                l.Line(start, tip, .116f * s, c.Edge, .93f, true);
                l.Line(start, Vector2.Lerp(start, tip, .81f), .047f * s, c.Fleck, f.Alpha, true);
                previous = tip;
            }
            else
            {
                l.Between(T.Pinion, start, tip, (.54f - u * .21f) * s, f.Alpha, rear: true);
                l.Line(start, Vector2.Lerp(start, tip, .76f), .064f * s, c.Lit, .63f, true);
                if (i % 2 == 0 && f.Step >= 5)
                {
                    var drop = tip - Vector2.up * (Mathf.Repeat(f.Time * 1.53f + u, 1) * 1.26f * s);
                    l.Line(drop, drop + Vector2.up * .32f * s, .071f * s, c.Lit, .71f, true);
                }
            }
        }
        Limb(l, root, elbow, wrist, .34f * s, c, f.Alpha);
        l.Picture(membrane ? T.VoidTooth : T.DragonBrow, wrist, side * .58f * s, -.64f * side, 1, true);
    }

    /// <summary>风眼掠过肩背，羽梢落雨，发力时雷从层云间劈到鸦翼。</summary>
    internal static void StormBird(InkLines l, in InkPose p, in Pigment c)
    {
        var f = new Figure(p);
        float s = f.Size, t = f.Time;
        if (f.Step <= 2)
            Relic(l, f, c, f.Step == 0 ? T.Fire : f.Step == 1 ? T.Breeze : T.Ivory, f.Step == 0 ? 1 : 2, -.39f);
        else
        {
            var back = f.Shoulder;
            for (int i = -1; i <= 1; i += 2)
            {
                WingJoint(l, f, c, i, false);
                if (f.Step < 5) continue;
                for (int j = 0; j < 3; j++)
                {
                    float phase = t * 1.68f + j + i;
                    var cloud = back + new Vector2(i * (.6f + .51f * j + .12f * Cos(phase)), 1.11f + .18f * Sin(phase)) * s;
                    float radius = (.57f + .16f * Cos(phase)) * s;
                    l.Spot(cloud, radius, c.Edge, .75f, true, .45f);
                    l.Spot(cloud + Vector2.up * s * .1f, radius * .88f, c.Base, f.Alpha, true, .48f);
                    l.Spot(cloud + Vector2.up * s * .21f, radius * .64f, c.Mid, .86f, true, .36f);
                    if (j != 1) continue;
                    var last = cloud;
                    float flash = Max(f.Force, Pow(Max(0, Sin(t * 3 + i)), 9));
                    for (int k = 1; k < 7; k++)
                    {
                        var strike = cloud + new Vector2(i * (.21f * k + (k % 2 == 0 ? .13f : -.12f)), -.36f * k) * s;
                        l.Line(last, strike, .17f * s, c.Mid, flash, true);
                        l.Line(last, strike, .07f * s, c.Core, flash, true);
                        last = strike;
                    }
                }
                l.Between(T.Pinion, back, f.Foot + new Vector2(i * .93f, .12f) * s + f.Lag, .59f * s, f.Alpha, rear: true);
            }
            if (f.Step >= 5)
            {
                for (int i = -2; i <= 2; i++)
                {
                    var end = f.Foot + new Vector2(.39f * i + .16f * Sin(t * 3 + i),
                        .35f + .19f * Abs(i)) * s + f.Lag;
                    l.Between(i == 0 ? T.SunPinion : T.Pinion, back, end,
                        (.77f - .11f * Abs(i)) * s, f.Alpha, rear: true);
                }
                l.Picture(T.DawnCrow, back, 1.79f * s, .13f * Sin(2.38f * t), .98f, true);
                if (f.Step >= 7)
                    l.Picture(T.GoldenEaves, back + Vector2.up * .94f * s, 1.65f * s, 0, f.Alpha, true);
            }
        }
    }

    /// <summary>魔角由翼根向上翻卷，面具下浮出两股逆行的血潮。</summary>
    internal static void Horned(InkLines l, in InkPose p, in Pigment c)
    {
        var f = new Figure(p);
        float s = f.Size, t = f.Time;
        if (f.Step <= 2)
            Relic(l, f, c, f.Step == 0 ? T.MoonMask : f.Step == 1 ? T.VoidTooth : T.DreamPetal, f.Step == 0 ? 1 : 2, .42f);
        else
        {
            var head = f.Shoulder + Vector2.up * (.36f * s);
            MantleBase(l, f, c);
            for (int i = -1; i <= 1; i += 2)
            {
                WingJoint(l, f, c, i, true);
                var temple = head + new Vector2(.38f * i, .36f) * s;
                var bend = temple + new Vector2(.59f * i, .28f) * s;
                var tip = bend + new Vector2(-.17f * i, .78f + .16f * f.Force) * s;
                Limb(l, temple, bend, tip, s * .38f, f.Step == 7 ? Pigment.Glass : Pigment.Bronze, .94f);
                if (f.Step < 5) continue;
                var last = head;
                for (int j = 1; j <= 12; j++)
                {
                    float u = j / 12f, twist = u * 6 - 2.85f * t;
                    var point = Vector2.Lerp(head, f.Foot, u) + new Vector2(i * (1.24f * Sin(PI * u) + .26f * Sin(twist)),
                        .16f * Cos(twist)) * s + f.Lag * u;
                    float w = s * (.13f + .13f * Sin(u * 4 + t * 4) + .08f);
                    l.Line(last, point, w, c.Base, f.Alpha, true);
                    l.Line(last, point + Vector2.up * (.04f * s), w * .55f, c.Lit, .9f, true);
                    if (j == 5 || j == 8) l.Picture(f.Step >= 8 ? T.Fire : T.RedPearl, point, s * .43f, i * .28f, 1);
                    last = point;
                }
            }
            if (f.Step >= 5)
            {
                l.Picture(T.AsuraMask, head, 1.99f * s, .07f * Sin(t * 2), f.Alpha, true);
                l.Picture(T.Jaw, head - Vector2.up * (.57f + .25f * f.Force) * s, .96f * s, 0, .94f, true);
            }
        }
    }
}
