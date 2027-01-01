using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>枝、角和骨刺按同一条弯曲轴生长，背光侧压暗，分叉挂在实际末节。</summary>
    private static void Limb(InkLines l, Vector2 start, Vector2 bend, Vector2 end, float width, Pigment c, float alpha)
    {
        l.Line(start, bend, width * 1.22f, c.Edge, alpha, true);
        l.Line(bend, end, width * .81f, c.Edge, alpha, true);
        var ridge = Vector2.up * width * .14f;
        l.Line(start + ridge, bend + ridge, width * .77f, c.Base, alpha, true);
        l.Line(bend + ridge, end, width * .49f, c.Mid, alpha, true);
        l.Line(start + ridge * 2, bend + ridge * 2, width * .23f, c.Lit, alpha, true);
        l.Face(end + (end - bend) * .21f, end + ridge * 2, end - ridge * 2, c.Core, alpha, true);
    }

    /// <summary>从一枝药苗到双干参天。血露在枝间凝成，冠顶翻叶，老根仍落在本人脚边。</summary>
    internal static void Grove(InkLines l, in InkPose p, in Pigment c)
    {
        var f = new Figure(p);
        float s = f.Size, t = f.Time;
        if (f.Step <= 2)
            Relic(l, f, c, f.Step == 0 ? T.Bud : f.Step == 1 ? T.Herb : T.Flower, f.Step >= 2 ? 2 : 1, -.26f);
        else
        {
            bool mature = f.Step >= 5;
            float span = mature ? 1 : .55f;
            var heart = f.Shoulder + Vector2.up * (mature ? .33f : .54f) * s;
            int limbs = f.Step >= 7 ? 4 : mature ? 3 : 2;
            l.Spot(f.Foot, s * span * 2.02f, "#173736", .4f, true, .38f);
            for (int i = -1; i <= 1; i += 2)
            {
                var baseAt = f.Foot + new Vector2(.48f * i, .25f) * s;
                var bend = Vector2.Lerp(baseAt, heart, .46f) + new Vector2(.41f * i, .09f) * s + f.Lag * .23f;
                Limb(l, baseAt, bend, heart, .39f * s, Pigment.Rock, f.Alpha);
                for (int j = 0; j < limbs; j++)
                {
                    float u = (float)j / limbs;
                    float sway = t * 2.36f + i * 1.2f - u * .95f;
                    float wind = .14f * Sin(sway) + f.Force * .31f;
                    var tip = heart + new Vector2(i * (1.94f - u * 1.42f + wind), .03f + u * 1.61f + .13f * Cos(sway)) * (s * span);
                    var fork = Vector2.Lerp(heart, tip, .59f) - Vector2.up * (.38f * s * span);
                    Limb(l, j == 0 ? bend : heart, fork, tip, .23f * s * span, Pigment.Rock, f.Alpha);
                    float w = (.47f + .2f * span) * s;
                    l.Spot(tip - Vector2.up * (.07f * s), w, c.Edge, f.Alpha, true, .53f);
                    l.Spot(tip, w * .91f, c.Base, f.Alpha, true, .52f);
                    for (int k = -1; k <= 1; k++)
                    {
                        float phi = sway + k * .69f;
                        var stem = tip + new Vector2(.32f * k, .19f - Abs(k) * .09f) * w;
                        var leaf = stem + new Vector2(.57f * k + .22f * Sin(phi), .7f + .17f * Cos(phi)) * w;
                        l.Between(T.FleckLeaf, stem, leaf, .59f * w, f.Alpha, rear: true);
                    }
                    if (mature && j < 2)
                    {
                        var fruit = tip + new Vector2(.14f * Sin(sway), -.51f - .12f * Cos(sway)) * s;
                        l.Line(tip, fruit, .065f * s, c.Mid, .89f, true);
                        l.Picture(f.Step == 5 ? T.RedPearl : T.Flower, fruit, .42f * s, .22f * Sin(sway), 1, true);
                    }
                    if (j < 3)
                    {
                        var end = f.Foot + new Vector2(i * (1.1f + j * .39f), -.51f + .36f * j) * s * span;
                        Taper(l, baseAt, end + Vector2.up * (.46f * s) + f.Lag * .24f, end,
                            .19f * s, c, f.Alpha, j != 0, 4);
                    }
                }
            }
            if (mature)
            {
                // 双干间的髓光、树心与新梢。向上收窄，脚边给人物留出净空。
                var core = f.Foot + Vector2.up * s * .67f;
                for (int i = -1; i <= 1; i += 2)
                {
                    var bend = (heart + core) * .5f + Vector2.right * (i * .32f * s);
                    Limb(l, core, bend, heart, .33f * s, c, f.Alpha);
                    var bud = heart + new Vector2(i * .32f, .97f + .09f * Sin(t * 3 + i)) * s;
                    l.Between(T.FleckLeaf, heart, bud, i * .78f * s, .96f, rear: true);
                    l.Picture(T.Flower, bud, .47f * s, .17f * Cos(t), 1, true);
                }
                float rise = Mathf.Repeat(t * .64f, 1);
                l.Spot(Vector2.Lerp(core, heart, rise), .11f * s, c.Core, Sin(PI * rise), true);
            }
            l.Picture(f.Step >= 8 ? T.JadeKnot : T.SeedPod, heart, .79f * s, .09f * Sin(t), 1, true);
        }
    }

    /// <summary>兽足依次压地，前爪比鬃甲先探出。到龙裔之阶长出分叉的额角。</summary>
    internal static void Predator(InkLines l, in InkPose p, in Pigment c)
    {
        var f = new Figure(p);
        float s = f.Size, t = f.Time;
        if (f.Step <= 2)
            Relic(l, f, c, f.Step == 0 ? T.Coin : f.Step == 1 ? T.Viper : T.PawBack, f.Step == 0 ? 1 : 2, -.42f);
        else
        {
            bool mature = f.Step >= 5;
            var forehead = f.Shoulder + Vector2.up * (.52f * s) + p.Flow.Follow * .28f;
            MantleBase(l, f, c);
            for (int side = -1; side <= 1; side += 2)
            {
                var arm = f.Shoulder + new Vector2(.83f * side, -.21f) * s;
                float stride = Sin(5.1f * t) * side * Min(1, p.X.magnitude);
                float extension = f.Force * (1 + side * p.Stroke.x) * .39f;
                var paw = f.Foot + new Vector2(side * (1.06f + extension), .39f + stride * .24f + extension) * s;
                l.Spot(paw - Vector2.up * s * .3f, s * .52f, c.Edge, .51f, true, .41f);
                if (mature)
                {
                    var elbow = Vector2.Lerp(arm, paw, .51f) + Vector2.right * (.49f * side * s);
                    Limb(l, arm, elbow, paw, .57f * s, c, f.Alpha);
                    l.Picture(T.ScaleMail, arm, side * s * 1.27f, side * -.24f, .94f, true);
                    for (int j = 0; j < 4; j++)
                    {
                        var root = forehead + new Vector2(side * .69f, .38f - .28f * j) * s;
                        var tip = root + new Vector2(side * (.72f + .09f * Cos(t * 4 - j)), .32f - j * .26f) * s + f.Lag;
                        l.Between(T.SunPinion, root, tip, .47f * s, f.Alpha, rear: true);
                    }
                    if (f.Step >= 7)
                    {
                        var horn = forehead + new Vector2(side * .55f, .42f) * s;
                        l.Between(T.Antler, horn, horn + new Vector2(side * .52f, .96f) * s, side * .67f * s, 1, rear: true);
                    }
                }
                l.Picture(T.Paw, paw, side * .81f * s, .25f * side, .95f);
                for (int j = -1; j <= 1; j++)
                {
                    var nail = paw + new Vector2(j * .18f, -.14f) * s;
                    l.Between(T.HookNail, nail, nail + new Vector2(.08f * side, -.31f - extension) * s, .17f * s, 1);
                }
            }
            if (mature)
            {
                l.Picture(T.TigerMane, forehead, 2.08f * s, .045f * Sin(2.6f * t), f.Alpha, true);
                for (int i = -1; i <= 1; i += 2)
                    l.Spot(forehead + new Vector2(i * .4f, .01f) * s, .113f * s, c.Core, .93f, true, .56f + f.Force);
            }
        }
    }
}
