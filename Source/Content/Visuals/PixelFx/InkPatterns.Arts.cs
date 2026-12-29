using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>三足铜炉在身侧沉浮。火舌托起丹珠，炉耳和足不跟火焰一起伸缩。</summary>
    internal static void Censer(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Time * 2.8f, s = p.Scale;
        var bowl = p.At + new Vector2(.93f, .4f + .09f * Sin(t)) * s;
        for (int k = -1; k <= 1; k++)
        {
            var end = bowl + new Vector2(.32f * k, -.39f + .09f * Abs(k)) * s;
            l.Line(bowl + Vector2.right * (k * .2f * s), end, .11f * s, ink.Edge);
            var wick = end + Vector2.down * (.19f * s);
            l.Line(wick, wick + new Vector2(.06f * Cos(t + k), .25f + .14f * Sin(4 * t + k)) * s, .13f * s, ink.Base);
            l.Spot(wick, .07f * s, ink.Lit);
            if (k == 0) continue;
            var ear = bowl + new Vector2(.51f * k, .31f) * s;
            l.Line(bowl, ear, .13f * s, ink.Edge);
            l.Line(ear, ear - Vector2.right * (k * .16f * s), .08f * s, ink.Fleck);
        }
        l.Spot(bowl, .43f * s, ink.Edge, flat: .78f);
        l.Spot(bowl, .35f * s, ink.Mid, flat: .72f);
        l.Spot(bowl + Vector2.up * (.22f * s), .41f * s, ink.Fleck, flat: .26f);
        l.Spot(bowl + Vector2.up * (.24f * s), .32f * s, ink.Base, flat: .20f);
        var bead = bowl + new Vector2(.08f * Sin(t), .64f + .15f * Cos(t)) * s;
        l.Spot(bead, .15f * s, ink.Base);
        l.Spot(bead + Vector2.up * (.045f * s), .09f * s, ink.Core);
    }

    /// <summary>悬壶以红绳系在嫩枝下，三针沿脉势舒展。</summary>
    internal static void Gourd(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Time * 2, s = p.Scale;
        var neck = p.At + new Vector2(-.86f + .09f * Sin(t), .6f + .06f * Cos(t)) * s;
        var head = neck + new Vector2(.06f * Cos(t), .19f) * s;
        var root = neck - Vector2.up * (.24f * s);
        l.Spot(root, .32f * s, ink.Edge); l.Spot(root, .255f * s, ink.Fleck);
        l.Spot(head, .22f * s, ink.Edge); l.Spot(head, .16f * s, ink.Lit);
        l.Line(head, head + new Vector2(.1f, .32f) * s, .105f * s, ink.Mid);
        Leaf(l, head + Vector2.up * (.24f * s), new Vector2(-.31f, .17f) * s, ink, 1);
        l.Line(neck - Vector2.right * (.15f * s), neck + Vector2.right * (.15f * s), .096f * s, "#ec5340");
        l.Line(neck, neck + new Vector2(-.41f, -.37f + .1f * Cos(t)) * s, .06f * s, "#ec5340");
        for (int k = -1; k <= 1; k++)
        {
            var tip = p.At + new Vector2(.64f + .2f * k, .4f + .16f * Sin(t * 2 + k)) * s;
            var h = tip + new Vector2(.14f + .18f * k, .69f) * s;
            l.Line(tip, h, .05f * s, ink.Core);
            l.Line(Vector2.Lerp(tip, h, .7f), h, .1f * s, ink.Base);
            l.Spot(h, .075f * s, ink.Fleck);
        }
    }

    /// <summary>走脉时亮点随波峰前行。</summary>
    internal static void PulseLine(InkLines l, in InkPose p, in Pigment ink)
    {
        float u = p.Phase, a = Sin(PI * u);
        var root = p.At + Vector2.up * 1.52f;
        var last = root - Vector2.right * 1.55f;
        for (int i = 1; i <= 28; i++)
        {
            float x = i / 28f;
            var here = root + new Vector2(3.1f * (x - .5f), .46f * Sin((x - u) * 29) * Exp(-100 * (x - u) * (x - u)));
            l.Line(last, here, .128f, ink.Edge, a);
            l.Line(last, here, .069f, ink.Core, a);
            if (Abs(x - u) < .02f) l.Spot(here, .115f, ink.Fleck, a);
            last = here;
        }
    }

    /// <summary>从足畔挑起新枝。叶片随梢头依次展开，枝头的果实稍迟落稳。</summary>
    internal static void Sapling(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale, t = p.Time * 2;
        var at = p.At + new Vector2(-.88f, -.28f) * s;
        for (int i = 0; i < 6; i++)
        {
            float a = .46f * i + t;
            var end = at + new Vector2(.09f * Sin(a), .32f + .04f * Cos(a)) * s;
            l.Line(at, end, .1f * s, ink.Edge);
            l.Line(at, end, .054f * s, ink.Lit);
            var leaf = new Vector2((i % 2 == 0 ? -.45f : .45f), .17f + .14f * Sin(a - .6f)) * s;
            Leaf(l, end, leaf, ink, 1);
            if (i == 3 || i == 5)
            {
                var fruit = end + leaf * .73f + Vector2.down * (.18f * s);
                l.Spot(fruit, .15f * s, ink.Edge);
                l.Spot(fruit, .11f * s, ink.Fleck);
                l.Spot(fruit + Vector2.up * .04f * s, .046f * s, ink.Core);
            }
            at = end;
        }
    }

    /// <summary>鹿角分叉护在肩后，一对灵珠沿两侧角尖交替明灭。</summary>
    internal static void Antlers(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale, t = p.Time * 2.2f;
        for (int k = -1; k <= 1; k += 2)
        {
            var at = p.At + new Vector2(k * .28f, .69f) * s;
            for (int i = 0; i < 4; i++)
            {
                var to = at + new Vector2(k * (.46f - .087f * i), .13f + .084f * i + .033f * Sin(t + i)) * s;
                var fork = to + new Vector2(-k * .12f, .36f + .057f * Cos(t + i)) * s;
                l.Line(at, to, .14f * s, ink.Edge, 1, true);
                l.Line(at, to, .084f * s, ink.Lit, 1, true);
                l.Line(to, fork, .065f * s, ink.Fleck, 1, true);
                l.Spot(fork, (.064f + .035f * Sin(t + k * i)) * s, ink.Core);
                at = to;
            }
        }
    }
}
