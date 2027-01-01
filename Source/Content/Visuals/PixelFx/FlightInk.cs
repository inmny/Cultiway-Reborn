using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>飞行法体与背后法相使用同一套肩腕和羽列。地面前后取自朝向，拍翼只抬高翼骨。</summary>
internal static class FlightInk
{
    /// <summary>身体前方、两肩方向与离地高度各自独立。</summary>
    private readonly struct Rig(Vector2 origin, Vector2 axis, float size, bool rear, float alpha)
    {
        internal readonly Vector2 Forward = axis.normalized;
        internal readonly Vector2 Across = Vector2.Perpendicular(axis.normalized);
        internal readonly Vector2 Center = origin;
        internal readonly float Size = size, Alpha = alpha;
        internal readonly bool Rear = rear;

        /// <summary>从肩根出发，按地图纵深分配遮挡。挂件跟随翼骨，不能因抬高而退到背后。</summary>
        internal Vector2 Offset(float along, float lane) => (Forward * along + Across * lane) * Size;

        /// <summary>根尖取同一副骨架上的两处支点。</summary>
        internal void Span(InkLines l, PixelImage image, Vector2 root, Vector2 tip,
            float h0, float h1, float width, float shade = 1)
        {
            l.Between(image, Center + root + Vector2.up * (h0 * Size),
                Center + tip + Vector2.up * (h1 * Size), width * Size, shade * Alpha,
                (root.y + tip.y) * .5f, Rear);
        }
    }

    /// <summary>离手前减小翼展，最后一次收翼衔接第一下扑动。</summary>
    private static float Clock(in InkPose p, float speed) =>
        (p.ActionAge < 0 ? (p.Phase - 1) * .45f : p.Time) * speed + p.Seed * 1.71f;

    /// <summary>肩带腕先回折，羽端仍受风。飞羽向后拖，膜翅靠折叠改变迎风面积。</summary>
    private static void Wings(InkLines l, in Rig rig, float t, float spread, bool silk)
    {
        float shoulder = Sin(t), wrist = Sin(t - .71f);
        for (int j = -1; j <= 1; j += 2)
        {
            float stroke = .84f + .16f * wrist;
            var root = rig.Offset(.14f, .095f * j);
            var joint = rig.Offset(.26f + .23f * shoulder, j * .74f * spread * stroke);
            float lift = .31f * shoulder;
            if (silk)
            {
                float lag = Sin(t - 1.23f);
                var hind = rig.Offset(-1.09f + .23f * lag, j * (1.12f + .28f * lag) * spread);
                var tip = rig.Offset(.71f + .25f * wrist, j * 1.58f * spread * stroke);
                rig.Span(l, ArtTiles.SilkFan, rig.Offset(-.06f, .04f * j), hind, 0,
                    .38f * lag, j * (.76f + .13f * lag));
                rig.Span(l, ArtTiles.HawkEye, root, tip, .04f, .43f * wrist, j * (1 + .11f * shoulder));
            }
            else
            {
                for (int k = 5; k >= 0; k--)
                {
                    float u = k / 5f, wave = Sin(t - .9f - .82f * u);
                    var start = Vector2.Lerp(joint, root, u * .85f);
                    var end = rig.Offset(-.15f - 1.01f * u + .36f * wave,
                        j * spread * (1.92f - 1.19f * u + .23f * wave));
                    rig.Span(l, ArtTiles.FireQuill, start, end, lift * (1 - u), .52f * wave, j * (.43f - .11f * u));
                }
                rig.Span(l, ArtTiles.FireQuill, root, joint, 0, lift, j * .64f);
            }
        }
    }

    /// <summary>日精伏在背羽之间。尾翎晚于双翼分开，喙始终朝向当前航向。</summary>
    internal static void Crow(InkLines l, in InkPose p, in Pigment ink)
    {
        var rig = new Rig(p.At, p.X, p.Scale, p.Behind, p.Working);
        float t = Clock(p, 11);
        for (int k = -1; k <= 1; k++)
        {
            var tip = rig.Offset(-1.69f + .23f * Abs(k), k * (.41f + .16f * Cos(t - 1)) + .14f * Sin(t));
            rig.Span(l, ArtTiles.FireQuill, rig.Offset(-.21f, k * .14f), tip, 0, .09f * Sin(t - k), .32f);
        }
        Wings(l, rig, t, .57f + .43f * p.Working, false);
        rig.Span(l, ArtTiles.Sunbird, rig.Offset(-.81f, 0), rig.Offset(.89f, 0), .05f, .14f, 1.12f);
        l.Spot(p.At + Vector2.up * (.08f * p.Scale), p.Scale * (.15f + .04f * Cos(t)), "#fff7aa", .89f * p.Working, p.Behind);
        if (l.Detail > .2f) Dust(l, rig, t, "#ffad39");
    }

    /// <summary>蛾体、触须和翅眼连在各自的根节。</summary>
    private static void Silkworm(InkLines l, in Rig rig, float t, float spread)
    {
        Wings(l, rig, t, spread, true);
        for (int j = -1; j <= 1; j += 2)
        {
            var start = rig.Center + rig.Offset(.36f, .09f * j);
            var tip = rig.Center + rig.Offset(.81f + .08f * Sin(t), .39f * j);
            l.Line(start, tip, .059f * rig.Size, "#49224e", rig.Alpha, rig.Rear);
            l.Spot(tip, .068f * rig.Size, "#f7d282", rig.Alpha, rig.Rear);
        }
        rig.Span(l, ArtTiles.SilkBody, rig.Offset(-.72f, 0), rig.Offset(.54f, 0), 0, 0, .55f);
    }

    /// <summary>微尘只作贴身余光，远景保留完整翼列。</summary>
    private static void Dust(InkLines l, in Rig rig, float t, string color)
    {
        for (int i = 0; i < 8; i++)
        {
            float age = Repeat(t * .089f + .37f * i, 1);
            var point = rig.Offset(-.6f - age * 1.36f, (i % 2 == 0 ? -1 : 1) * (.59f + .29f * Sin(t - age * 3)));
            l.Spot(rig.Center + point, rig.Size * .064f, color, rig.Alpha * (1 - age), rig.Rear);
        }
    }

    /// <summary>瘴蛾沿弯路放粉，前后翅异拍。</summary>
    internal static void Moth(InkLines l, in InkPose p, in Pigment ink)
    {
        var rig = new Rig(p.At, p.X, p.Scale, p.Behind, p.Working);
        float t = Clock(p, 16);
        Silkworm(l, rig, t, .56f + .44f * p.Working);
        if (l.Detail > .22f) Dust(l, rig, t, ink.Lit);
    }

    /// <summary>常驻蛊相随着人物聚气收翅，发力时舒展。只响应人物动作，不替法术出手。</summary>
    internal static void Mantle(InkLines l, in InkPose p, in Pigment ink)
    {
        var rig = new Rig(p.At + p.X * .36f + Vector2.up * (1.65f * p.Scale),
            Vector2.up + p.Flow.Reach * .37f, 1.45f * p.Scale, true, .89f);
        Silkworm(l, rig, 5.3f * p.Time + p.Seed % 13, .9f - .37f * p.Flow.Gather + .16f * p.Flow.Drive);
    }
}
