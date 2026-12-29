using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>同一个涡心投到足下呈扁椭圆，升到背后则张开成黑日。</summary>
    internal static readonly InkPattern
        Whirlpool = Well(.09f, 1, .43f, 3),
        BlackSun = Well(2.03f, .85f, .91f, 5);

    /// <summary>固定数量的弧臂内卷，碎星沿曲线向中心沉没。横移只拖动外缘。</summary>
    private static InkPattern Well(float lift, float size, float flat, int arms) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = Expand(p) * size;
            var origin = p.At + Vector2.up * (lift * p.Scale);
            l.Spot(origin, 1.28f * s, ink.Edge, .93f, true, flat);
            for (int j = 0; j < arms; j++)
            {
                float angle = j * (2 * PI / arms) - p.Time * 2.2f;
                var last = origin;
                int count = l.Detail < .5f ? 7 : 11;
                for (int i = 1; i <= count; i++)
                {
                    float u = i / (float)count;
                    var v = Ray(angle - u * 4.65f);
                    var at = origin + new Vector2(v.x, flat * v.y) * (1.49f * s * u) + p.X * u * .38f;
                    l.Line(last, at, .28f * (1 - u) + .05f, ink.Mid, 1, true);
                    l.Line(last, at, .078f, j % 2 == 0 ? ink.Fleck : ink.Lit, 1, true);
                    last = at;
                }
                float t = 1 - Repeat(p.Time * .74f + j * .41f, 1);
                var d = Ray(angle - t * 4.65f);
                var star = origin + new Vector2(d.x, d.y * flat) * (1.49f * s * t) + p.X * t * .38f;
                l.Spot(star, .123f, ink.Core, 1, true);
                l.Spot(last, .075f, ink.Fleck, 1, true);
            }
            l.Spot(origin, s * .56f, ink.Mid, 1, true, flat);
            l.Spot(origin, s * .49f, ink.Edge, 1, true, flat);
        };

    /// <summary>碎星从高处偏转、沉入脚下，星轨不代表场内真实目标。</summary>
    internal static void Starfall(InkLines l, in InkPose p, in Pigment ink)
    {
        int n = 5 + (int)(6 * l.Detail);
        for (int i = 0; i < n; i++)
        {
            float t = 1 - Repeat(p.Time * .66f + Noise(p.Seed, i), 1);
            float a = i * 2.4f + t * 4;
            var at = p.At + new Vector2(Cos(a) * (1.58f - t * .5f), Sin(a) * .52f + t * 1.82f) * Expand(p) * Sqrt(t);
            float fade = Sin(t * PI);
            l.Line(at, at + new Vector2(-Sin(a) * .2f, .16f) * fade, .09f, ink.Lit, fade, true);
            l.Spot(at, .095f, ink.Core, fade, true);
        }
    }

    /// <summary>上睑与下睑分开收合，瞳孔慢半拍追随身体的横移。</summary>
    private static void Eye(InkLines l, Vector2 at, float r, float t, in Pigment ink)
    {
        float open = 1 - .86f * Pow(Max(0, Cos(2 * t)), 12);
        var h = Vector2.up * (open * r * .39f);
        var left = at - Vector2.right * r;
        var right = at + Vector2.right * r;
        for (int j = -1; j <= 1; j += 2)
        {
            l.Face(left, right, at + j * h, ink.Edge, 1, true);
            l.Line(left, at + j * h, .111f, ink.Base, 1, true);
            l.Line(right, at + j * h, .111f, ink.Base, 1, true);
            l.Line(left, at + j * h, .077f, ink.Lit, 1, true);
            l.Line(right, at + j * h, .077f, ink.Lit, 1, true);
        }
        var iris = at + Vector2.right * (.14f * r * Sin(t * 2.3f));
        l.Spot(iris, .25f * r, ink.Mid, 1, true, open * 1.18f);
        l.Line(iris - .62f * h, iris + .62f * h, .1f, ink.Core, open, true);
    }

    internal static void Gaze(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Time * 1.6f;
        var at = p.At + new Vector2(.83f + .09f * Cos(t), 1.06f + .19f * Sin(t)) * Expand(p) + p.X * .48f;
        Eye(l, at, .6f * Expand(p), t, ink);
    }

    internal static void Veil(InkLines l, in InkPose p, in Pigment ink) =>
        Eye(l, p.At + Vector2.up * (2.32f * p.Scale) + p.X * .35f, 1.2f * Expand(p), p.Time, ink);

    /// <summary>两道轻重不同的影身沿侧后方错步，脚下不产生实体阴影。</summary>
    internal static void Reflections(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int j = -1; j <= 1; j += 2)
        {
            float a = .6f + .22f * Sin(p.Time * 2 + j);
            var foot = p.At + new Vector2(j * (.58f + .33f * a), .18f * a) * Expand(p) + p.X * a;
            var head = foot + p.Y * (.84f + .09f * Cos(p.Time * 3 + j));
            var hem = Vector2.right * .28f * p.Scale;
            l.Face(foot - hem, foot + hem, head, ink.Edge, a, true);
            l.Line(foot + hem * j, head, .09f, ink.Mid, a, true);
            l.Spot(head, .19f * p.Scale, ink.Edge, a, true);
            l.Spot(head + Vector2.up * .19f, .11f, ink.Base, a, true);
            l.Spot(head - Vector2.right * .06f, .057f, ink.Lit, a, true);
            Taper(l, head - Vector2.up * .17f, foot + hem * j * 3, foot + hem * j * 2,
                .21f, ink, a, true, 4);
        }
    }

    /// <summary>沿用实际移运的七星方位，亮点沿斗柄逐颗流动。</summary>
    internal static void Stars(InkLines l, in InkPose p, in Pigment ink)
    {
        var last = p.At;
        var start = p.At;
        for (int i = 0; i < Dipper.Length; i++)
        {
            var at = p.At + Vector2.up * (.45f + .083f * Sin(p.Time * 2)) + Dipper[i] * (.61f * Expand(p)) + p.X * .43f;
            if (i == 0) start = at;
            else
            {
                l.Line(last, at, .127f, ink.Edge, .93f, true);
                l.Line(last, at, .076f, ink.Lit, 1, true);
            }
            if (i == 3) l.Line(at, start, .08f, ink.Core, 1, true);
            float r = .105f + .093f * Pow(Max(0, Cos(p.Time * 3 - i * .9f)), 4);
            l.Spot(at, r + .045f, ink.Base, 1, true);
            l.Spot(at, r, ink.Lit, 1, true);
            l.Spot(at, r * .62f, ink.Core, 1, true);
            last = at;
        }
    }

    /// <summary>双轮各自转动，内刻度随外环逆行。</summary>
    internal static void HeavenDial(InkLines l, in InkPose p, in Pigment ink)
    {
        var at = p.At + Vector2.up * (1.88f * p.Scale) + p.X * .35f;
        float r = p.Scale * .94f;
        Loop(l, at, r, 1, 0, p.Time, ink);
        for (int i = 0; i < 12; i++)
        {
            var d = Ray(i * PI / 6 - p.Time * .63f);
            l.Line(at + d * (.61f * r), at + d * (.86f * r), .11f, i % 3 == 0 ? ink.Core : ink.Lit, 1, true);
        }
        Cash(l, at, p.Time, 1, true, ink);
    }

    /// <summary>法相与随身虚影复用现有像素行、旗面和曲线。深色挖空，亮色只给眼、护额与甲缘。</summary>
    internal static readonly InkPattern
        SoulFlags = Pennons(2, .55f, 1.43f, false),
        UnderworldGate = Effigy(2.86f, .39f, .9f,
            "..........4..........","3.......23332.......3",".3333333333333333333.",
            "..11221112321112211..","....2222233322222....","...433333343333334...",
            "....13..33333..31....","....13.3040403.31....","....13..32223..31....",
            "....13...222...31....","....13.........31....","....13.........31....",
            "....12.........21....","....32.........23....","...333.........333..."),
        DeathMask = Effigy(2.32f, 1.2f, .97f,
            "....1111111....","..11444444411..",".1444443444441.",".1444455544441.",
            "144444434444441","144444434444441","144000444000441","144050444050441",
            ".4400044400044.","..14444044441..","...140404041...","...143434341...","....1111111...."),
        Moth = Effigy(3.24f, .67f, .9f,
            "4......3...3......4","43.....3...3.....34","3422....3.3....2243",
            "213322..353..223312","3101223135313221013",".31001230503210013.",
            "..235123151321532..","...2333215123332...","....22121512122....",
            "..331123151321133..",".43532321312323534.",".3122311.5.1132213.",
            "..32211..3..11223..","..31...........13..",".3...............3."),
        Warlord = Effigy(2.79f, 1.03f, .94f,
            "3........3........3","32......343......23","332....33333....233",
            ".3332.2235322.2333.",".22332211011223322.","..211103333301112..",
            "...3022113112203...","...1323300033231...","....10453035401....",
            "....11002320011....",".....132000231.....",".....034424430.....",
            "......1233321......",".......00200.......");
}
