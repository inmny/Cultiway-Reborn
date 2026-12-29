using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>漆碗下窄上宽，三股白汽轮流升散。</summary>
    internal static void SteamBowl(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Time, s = p.Scale;
        var at = p.At + new Vector2(-1.08f, .42f + .08f * Sin(t * 3)) * s;
        for (int i = 0; i < 5; i++)
        {
            var row = at + Vector2.up * (.11f * i * s);
            l.Spot(row, (.28f + .075f * i) * s, i % 2 == 0 ? ink.Edge : ink.Base, flat: .38f);
        }
        l.Spot(at + Vector2.up * .51f * s, .52f * s, ink.Lit, flat: .22f);
        for (int k = -1; k <= 1; k++)
        {
            float u = Repeat(t * .67f + .33f * k, 1);
            var tip = at + new Vector2(.24f * k, .54f) * s;
            l.Spot(tip, .1f * s, ink.Core);
            for (int n = 1; n <= 6; n++)
            {
                var next = tip + new Vector2(.065f * Sin(t * 4 + n + k), u * .21f) * s;
                l.Line(tip, next, .065f * s, ink.Core, 1 - u);
                tip = next;
            }
        }
    }

    /// <summary>青瓷细颈坛缓缓倾斜，酒珠从坛嘴斜落。</summary>
    internal static void Flask(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Time * 2, s = p.Scale, b = .5f + .5f * Sin(t);
        var foot = p.At + new Vector2(1, .81f + .12f * Cos(t)) * s;
        var axis = Ray(1.68f + 1.12f * b) * s;
        var mouth = foot + axis * .81f;
        l.Line(foot, mouth, .27f * s, ink.Edge);
        l.Line(foot, mouth, .16f * s, ink.Lit);
        l.Spot(foot, .46f * s, ink.Edge);
        l.Spot(foot, .37f * s, ink.Base);
        l.Spot(foot + axis * .15f, .25f * s, ink.Mid);
        l.Spot(foot + axis * .23f, .12f * s, ink.Core);
        l.Spot(mouth, .16f * s, ink.Fleck);
        for (int i = 0; i < 4; i++)
        {
            float u = Repeat(t * .68f + i * .25f, 1);
            var drop = mouth + new Vector2(-.88f * u, -1.3f * u * u) * s;
            l.Spot(drop, .075f * s, ink.Core, SmoothStep(0, 1, (b - .54f) * 3) * (1 - u));
        }
    }

    /// <summary>两侧经线固定，梭子穿过时挑起相邻的丝线。</summary>
    internal static void Shuttle(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale, t = p.Time * 3, x = 1.15f * Sin(t);
        var at = p.At + Vector2.up * (1.4f * s);
        for (int k = -4; k <= 4; k++)
        {
            float pos = k * .31f;
            var top = at + new Vector2(pos, .44f - .15f * Abs(pos)) * s;
            var down = top + new Vector2(.13f * Sin(t + k), -1.12f - .18f * Cos(k)) * s;
            var cross = (top + down) * .5f + Vector2.up * (.21f * Max(0, 1 - Abs(pos - x) * 2) * s);
            l.Line(top, cross, .055f * s, ink.Lit, .8f, true);
            l.Line(cross, down, .06f * s, ink.Mid, .8f, true);
            l.Spot(down, .07f * s, ink.Fleck);
        }
        var shuttle = at + new Vector2(x, .12f * Cos(t * 2)) * s;
        var delta = Vector2.right * .32f * s;
        l.Line(shuttle - delta, shuttle + delta, .17f * s, ink.Edge);
        l.Line(shuttle - delta, shuttle + delta, .09f * s, ink.Core);
        l.Spot(shuttle, .11f * s, ink.Fleck);
    }
}
