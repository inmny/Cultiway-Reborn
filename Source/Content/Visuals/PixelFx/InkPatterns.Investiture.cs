using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>从初现到合相共用的附形，既可托主印，也可从另一具巨相的双肩展开。</summary>
    internal enum Regalia { Vines, Horns, Storm, Bloodstream, Abyss, Clock }

    /// <summary>低位在手边萌动，高位从双肩向印记聚拢。施术时迎向真正的出手方向。</summary>
    private static void Embrace(InkLines l, in InkPose p, in Pigment c, Regalia movement, Vector2 at, float strength)
    {
        bool high = p.Aspect.Step >= 5;
        float t = p.Time, s = p.Scale * (high ? 1.23f : .5f) * (.59f + .48f * strength);
        var centre = p.At + Vector2.up * (high ? 2.63f : .73f) * p.Scale;
        if (high) centre += (at - centre) * .22f;
        if (p.Invoked) centre += p.Stroke * (s * p.Phase * .64f);
        for (int side = -1; side <= 1; side += 2)
        {
            float beat = Sin(t * 2.7f + side * .57f);
            var root = centre + new Vector2(.43f * side, -.81f) * s;
            var elbow = centre + new Vector2(2.24f * side, -.12f + beat * .17f) * s;
            var tip = centre + new Vector2(side * (1.83f + beat * .22f), 1.54f + .23f * beat) * s;
            switch (movement)
            {
                case Regalia.Vines:
                    Taper(l, root, elbow, tip, .23f * s, c, strength, true);
                    for (int j = 1; j <= 3; j++)
                    {
                        float q = j * .25f;
                        var joint = Vector2.Lerp(Vector2.Lerp(root, elbow, q), Vector2.Lerp(elbow, tip, q), q);
                        var leaf = joint + new Vector2(side * .84f, .39f + Sin(t * 3 - j) * .28f) * s;
                        l.Between(T.FleckLeaf, joint, leaf, side * .59f * s, strength, rear: true);
                    }
                    l.Picture(T.Bud, tip, s * .67f, beat * .21f, strength, true);
                    break;
                case Regalia.Horns:
                    var baseAt = Vector2.Lerp(elbow, centre, .27f);
                    Taper(l, root, elbow - Vector2.up * .4f * s, baseAt, .53f * s, c, strength, true);
                    l.Between(T.Antler, baseAt, tip, side * 1.38f * s, strength, rear: true);
                    l.Between(T.HookNail, tip, tip + new Vector2(-side * .63f, .52f) * s, .43f * s, strength, rear: true);
                    break;
                case Regalia.Storm:
                    var fork = Vector2.Lerp(elbow, tip, .42f) - Vector2.right * (side * .56f * s);
                    l.Line(root, elbow, .18f * s, c.Base, strength, true);
                    l.Line(elbow, fork, .13f * s, c.Lit, strength, true);
                    l.Line(fork, tip, .09f * s, c.Core, strength, true);
                    for (int i = 0; i < 4; i++)
                    {
                        float fall = Repeat(t * 1.81f + i * .27f, 1);
                        var rain = tip + new Vector2(i * side * .24f, -fall * 2.14f) * s;
                        l.Line(rain, rain + new Vector2(-side * .13f, .43f) * s, .07f * s, c.Lit, strength * Sin(fall * PI), true);
                    }
                    break;
                case Regalia.Bloodstream:
                    for (int i = 0; i < 3; i++)
                    {
                        float surge = Repeat(t * .73f + i * .32f, 1);
                        var crest = elbow + new Vector2(side * (i - 1) * .41f, .43f + surge * 1.48f) * s;
                        float a = strength * Sin(surge * PI);
                        Taper(l, root, elbow, crest, .36f * s, c, a, true);
                        l.Picture(T.BloodPetal, crest + Vector2.up * surge * s * .31f, s * .52f, side * surge, a, true);
                    }
                    break;
                case Regalia.Abyss:
                case Regalia.Clock:
                    bool clock = movement == Regalia.Clock;
                    var last = centre - Vector2.up * (1.83f * s);
                    for (int i = 1; i <= 12; i++)
                    {
                        float angle = i * PI / 12;
                        var axis = new Vector2(side * Sin(angle), -Cos(angle));
                        var pt = centre + axis * (s * (clock ? 1.83f : 1.92f + .2f * Sin(i - t * 3)));
                        l.Line(last, pt, s * (clock ? .09f : .27f), c.Mid, strength, true);
                        if (clock)
                        {
                            float shine = Pow(Max(0, Cos(t * 2 - side * angle)), 6);
                            l.Line(pt, pt + axis * ((i % 3 == 0 ? .48f : .21f) * s), s * .106f,
                                shine > .5f ? c.Core : c.Lit, strength, true);
                        }
                        else if (i % 3 == 2)
                            l.Picture(T.SilkEye, pt, .58f * s, angle * side, strength, true);
                        last = pt;
                    }
                    break;
            }
        }
    }
}
