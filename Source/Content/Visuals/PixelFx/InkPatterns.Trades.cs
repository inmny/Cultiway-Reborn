using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>右侧提锤，落砧时短促迸出铁星。</summary>
    internal static void StrikeAnvil(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale, t = Repeat(p.Time * .88f, 1);
        var at = p.At + new Vector2(1.04f, .54f) * s;
        var x = Vector2.right * s;
        var y = Vector2.up * s;
        l.Line(at - y * .46f, at, s * .43f, ink.Edge);
        l.Line(at - x * .56f, at + x * .56f, s * .29f, ink.Mid);
        l.Line(at - x * .48f + y * .1f, at + x * .45f + y * .1f, s * .12f, ink.Lit);
        float lift = SmoothStep(0, 1, t / .71f) * (1 - SmoothStep(0, 1, (t - .71f) / .19f));
        var axis = Ray(.18f + lift * 1.17f);
        var tip = at + y * .34f + s * (axis - Vector2.right) * .97f;
        l.Line(tip - axis * s, tip, s * .15f, ink.Mid);
        var normal = new Vector2(-axis.y, axis.x) * (.28f * s);
        l.Line(tip - normal, tip + normal, s * .43f, ink.Edge);
        l.Line(tip - normal, tip + normal, s * .27f, ink.Lit);
        float age = Repeat(t + .1f, 1);
        if (age < .31f)
            for (int i = 0; i < 6; i++)
                l.Spot(at + s * (Ray(i * .58f) * (3.8f * age) + Vector2.up * (.19f - 4 * age * age)), s * (.12f - age * .27f), ink.Core);
    }

    /// <summary>纸帘从水中抬起，月白纸浆沿横篾逐层凝结。</summary>
    internal static void PaperScreen(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale, v = .5f + .5f * Sin(p.Time * 3);
        var at = p.At + Vector2.up * ((1.42f + v * .68f) * s);
        var x = Ray(.2f * Cos(p.Time * 3)) * (.89f * s);
        var y = new Vector2(-x.y, x.x) * (.22f + .44f * v);
        foreach (int side in SidesOfLot)
            l.Line(at + x * side - y * 1.2f, at + x * side + y * 1.2f, s * .18f, ink.Fleck);
        for (int i = 0; i <= 7; i++)
        {
            var a = at + y * (i / 3.5f - 1);
            l.Line(a - x, a + x, s * .128f, i == 0 || i == 7 ? ink.Edge : i <= v * 7 ? ink.Core : ink.Mid);
        }
    }

    /// <summary>草叶承露，药珠落入盏中再漾开一圈。</summary>
    internal static void HerbalDew(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale, t = Repeat(p.Time * .8f, 1);
        var at = p.At + new Vector2(-1.03f, .48f) * s;
        var y = Vector2.up * s;
        Loop(l, at, .62f * s, .36f, 0, t, ink);
        foreach (int side in SidesOfLot)
        {
            var x = Vector2.right * (s * side);
            l.Line(at + x * .56f, at - y * .34f, .2f * s, ink.Mid);
            var a = at + y * 1.19f;
            var b = a + x * .65f + y * (.43f + .18f * Sin(t * PI * 2));
            l.Line(a, b, s * .3f, ink.Mid);
            l.Line(a, b, s * .09f, ink.Lit);
        }
        float fall = Clamp01((t - .44f) / .36f);
        if (t < .8f)
        {
            var spot = at + y * (1.07f * (1 - fall * fall));
            l.Spot(spot, s * (.12f + Min(t, .45f) * .29f), ink.Lit);
            l.Spot(spot + y * .04f, s * .09f, ink.Core);
        }
        else Loop(l, at, (t - .8f) * 5 * s, .35f, 0, t, ink);
    }
}
