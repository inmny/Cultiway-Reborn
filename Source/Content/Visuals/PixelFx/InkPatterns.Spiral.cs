using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>混沌的骨片随漩涡翻面，活眼嵌在机械外壳里，触须各自从眼底卷回。</summary>
    internal static void DeepEye(InkLines l, in InkPose p, in Pigment c)
    {
        var f = new Figure(p);
        float s = f.Size, t = f.Time;
        if (f.Step <= 2) Relic(l, f, c, f.Step == 0 ? T.Cinder : f.Step == 1 ? T.HookNail : T.Jaw,
            f.Step == 1 ? 2 : 1, .61f);
        else
        {
            var centre = f.Shoulder + Vector2.up * .33f * s;
            int arms = f.Step < 5 ? 3 : f.Step < 7 ? 5 : 8;
            for (int j = 0; j < arms; j++)
            {
                float q = j * 2 * PI / arms;
                var last = centre;
                int steps = l.Detail < .4f ? 6 : 11;
                float phase = t * .65f + q;
                for (int i = 1; i <= steps; i++)
                {
                    float u = i / (float)steps;
                    float a = phase + 1.62f * u + .33f * Sin(t * 2.1f + 6 * u + q);
                    float r = u * s * (f.Step < 5 ? 1.31f : 2.16f + f.Force * .49f);
                    var at = centre + new Vector2(Cos(a), .71f * Sin(a) - .26f * u) * r + f.Lag * u;
                    float w = s * (.42f - u * .33f);
                    l.Line(last, at, w + .093f, c.Edge, f.Alpha, true);
                    l.Line(last, at, w, c.Mid, .91f, true);
                    l.Line(last + Vector2.up * w * .19f, at + Vector2.up * w * .19f, .24f * w, c.Fleck, .87f, true);
                    if (i == steps - 2 && f.Step >= 7) l.Picture(T.SilkEye, at, .42f * s, a, .94f, true);
                    if (i == steps) l.Picture(f.Step == 3 ? T.Marrow : T.VoidTooth, at, .36f * s, a, .91f, true);
                    last = at;
                }
            }
            if (f.Step >= 5)
            {
                var edge = centre + Vector2.up * .09f * s;
                float blink = 1 - .9f * Pow(Max(0, Cos(2.74f * t)), 45);
                l.Picture(T.MaskGear, centre, 2.13f * s, -.39f * t, f.Alpha, true);
                l.Spot(edge, s * 1.19f, c.Edge, 1, true, .54f * blink);
                l.Spot(edge, s * 1.04f, c.Fleck, 1, true, .49f * blink);
                var pupil = edge + new Vector2(.22f * Sin(t * 1.75f), 0) * s + p.Stroke * (.26f * f.Force);
                l.Spot(pupil, .47f * s, c.Base, 1, true, blink);
                for (int i = 0; i < 17; i++)
                {
                    float a = i * 2 * PI / 17 + t * .28f;
                    var v = new Vector2(Cos(a), Sin(a) * blink);
                    l.Line(pupil + v * (.31f * s), pupil + v * ((i % 2 == 0 ? .44f : .39f) * s),
                        .064f * s, i % 3 == 0 ? c.Core : c.Lit, .89f, true);
                }
                l.Spot(pupil, .19f * s, c.Edge, 1, true, blink * 1.88f);
                l.Spot(pupil + Vector2.up * .1f * s, .084f * s, c.Core, 1, true, blink * 2.44f);
                if (f.Step >= 8)
                {
                    for (int j = 0; j < 5; j++)
                    {
                        float a = t * .89f + j * 2 * PI / 5;
                        var dust = f.Foot + new Vector2(1.48f * Cos(a), .24f + .34f * Sin(a)) * s;
                        l.Spot(dust, (.35f + .25f * Sin(a + t)) * s, c.Mid, .45f, Sin(a) > 0, .53f);
                    }
                }
            }
            else l.Picture(f.Step == 4 ? T.SeedPod : T.Skull, centre, 1.09f * s, .22f * Sin(t), 1, true);
        }
    }

    /// <summary>时虫沿卷曲的脊线逐节摆动，尾节绕身前落下，沙漏反转时十二道刻度依次点亮。</summary>
    internal static void HourWorm(InkLines l, in InkPose p, in Pigment c)
    {
        var f = new Figure(p);
        float s = f.Size, t = f.Time;
        if (f.Step <= 2)
            Relic(l, f, c, f.Step == 0 ? T.FoldedBird : f.Step == 1 ? T.TimeSand : T.PaperMan, f.Step == 2 ? 2 : 1, .21f);
        else
        {
            var head = f.Shoulder + Vector2.up * .54f * s;
            if (f.Step >= 7)
            {
                float mov = t * .78f + f.Force;
                for (int i = 0; i < 12; i++)
                {
                    float a = i * PI / 6 + mov;
                    var axis = new Vector2(Cos(a), Sin(a) * .84f);
                    var tick = head + axis * (s * 1.76f);
                    l.Line(tick, tick - axis * (i % 3 == 0 ? .37f : .21f) * s, .115f * s, Pigment.Bronze.Base, .91f, true);
                    l.Line(tick, tick - axis * .16f * s, .067f * s, Pigment.Bronze.Core, .87f, true);
                    if (i % 3 == 0) l.Picture(T.JadeKnot, tick, .41f * s, -a, 1, true);
                }
                var hand = new Vector2(Sin(t * 1.63f), Cos(t * 1.63f) * .76f) * s;
                l.Line(head, head + hand * 1.53f, .083f * s, c.Lit, .82f, true);
            }
            int segments = f.Step < 5 ? 7 : l.Detail < .4f ? 13 : 21;
            var last = f.Foot;
            for (int i = segments; i >= 0; i--)
            {
                float u = i / (float)segments;
                float angle = u * 2.64f * PI - .66f * Sin(t * 1.82f - 4 * u);
                float width = s * (.23f + .73f * (1 - u));
                float sway = Sin(u * PI * .91f);
                var at = Vector2.Lerp(head, f.Foot, u) + new Vector2(Sin(angle) * 1.37f, Cos(angle) * .43f)
                    * (s * sway) + f.Lag * u;
                bool rear = u < .86f;
                if (i != segments) l.Line(last, at, width * .6f, c.Edge, f.Alpha, rear);
                l.Spot(at, width * .52f, c.Base, f.Alpha, rear, .88f);
                l.Spot(at + Vector2.up * (.09f * width), width * .39f, c.Mid, .95f, rear, .83f);
                l.Spot(at + Vector2.up * (.18f * width), width * .21f, c.Core, .95f, rear, .72f);
                if (i % 3 == 0 && i > 0) l.Picture(T.WhiteLock, at, width * .72f, angle, 1, rear);
                last = at;
            }
            l.Picture(f.Step == 3 ? T.Shade : f.Step == 4 ? T.Masque : T.TimeSand, head,
                s * 1.24f, PI * SmoothStep(0, 1, .5f + .87f * Sin(t * 1.21f)), 1, true);
            if (f.Step >= 6)
                for (int i = -1; i <= 1; i += 2)
                {
                    var root = head + Vector2.right * (i * .29f * s);
                    var tip = root + new Vector2(i * (.79f + .16f * Sin(4 * t + i)), .67f) * s;
                    Taper(l, root, tip - Vector2.up * s * .65f, tip, s * .16f, c, .94f, true);
                    l.Picture(T.TimeSand, tip, .31f * s, .08f * i, .94f, true);
                }
        }
    }
}
