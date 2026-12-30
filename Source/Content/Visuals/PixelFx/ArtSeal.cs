using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>百艺道印。同一笔形从初悟、凝丹、化婴带到显相，授业时落在弟子身上，失手时从裂缝散去。</summary>
internal sealed class ArtSeal
{
    /// <summary>常驻印记和分裂后的两半。只在登记时切分一次。</summary>
    private readonly PixelImage mark, left, right;
    /// <summary>所在一脉的山水、火候或星幕。</summary>
    private readonly Strip vista;

    /// <summary>沿曲折的竖缝剖开原图。断印不覆盖原有工序或造出一件成品。</summary>
    internal ArtSeal(PixelImage image, Strip sky)
    {
        mark = image;
        vista = sky;
        var a = new PixelSurface(mark.Width, mark.Height);
        var b = new PixelSurface(mark.Width, mark.Height);
        for (int y = 0; y < mark.Height; y++)
            for (int x = 0; x < mark.Width; x++)
                (x < (mark.Width + (y % 3) - 1) / 2 ? a : b).Set(x, y, mark.Get(x, y));
        left = a.Capture();
        right = b.Capture();
    }

    /// <summary>炼气只露一笔微光，随呼吸靠近掌心。</summary>
    internal void Sprout(InkLines l, in InkPose p, in Pigment ink)
    {
        float a = 1 - p.Working;
        if (a <= .01f) return;
        var at = p.At + p.X * .12f + new Vector2(.79f, .68f + .1f * Sin(p.Time * 2.3f)) * p.Scale;
        l.Picture(mark, at, .67f * p.Scale, .09f * Cos(p.Time * 2), a);
        l.Spot(at + new Vector2(.19f, .24f) * p.Scale, .066f * p.Scale, ink.Core,
            a * Pow(Max(0, Sin(3 * p.Time)), 4));
    }

    /// <summary>金丹悬于身后。三道行印随丹环错开，近弧掠过脚下，远弧绕到冠后。</summary>
    internal void Core(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale;
        var centre = p.At + Vector2.up * (.94f * s) + p.X * .18f;
        float t = p.Time * .96f;
        l.Picture(ArtTiles.GoldCore, centre + Vector2.up * (.91f * s), .52f * s, 0, .96f, true);
        for (int i = 0; i < 3; i++)
        {
            float angle = t + i * (2 * PI / 3);
            Vector2 last = centre;
            int count = l.Detail > .37f ? 8 : 4;
            for (int j = 0; j <= count; j++)
            {
                float f = j / (float)count, u = angle - 1.73f * (1 - f);
                var next = centre + new Vector2(1.27f * Cos(u), .82f * Sin(u)) * s;
                if (j > 0) l.Line(last, next, .077f * s, j == count ? ink.Core : "#ffcc69", .23f + f * .53f, true);
                last = next;
            }
            l.Picture(mark, last, s * (.35f - .06f * Sin(angle)), .16f * Cos(angle), .91f, Sin(angle) > 0);
        }
    }

    /// <summary>元婴托住本命印，在人物另一侧缓慢升降。玉带、袖口和印各自动作。</summary>
    internal void Spirit(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale, t = p.Time;
        var at = p.At + new Vector2(-.89f + .14f * Sin(t * 1.26f), 1.66f + .22f * Sin(2.2f * t)) * s + p.X * .31f;
        ArtTiles.LittleSpirit.Sample(l, t, at, s * .081f, 0, .96f, true, false);
        var seal = at + new Vector2(.14f * Cos(t * 2.6f), .84f + .12f * Sin(t * 3.2f)) * s;
        l.Picture(mark, seal, .59f * s, 0, 1, true);
        l.Spot(seal + Vector2.up * (.35f * s), .08f * s, ink.Lit, .85f, true);
    }

    /// <summary>化神在真人之后张开一方小境。本命印悬在景中，行艺时收光让出清晰的工序。</summary>
    internal void Domain(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Time, s = p.Scale, a = 1 - .76f * p.Working;
        Vector2 at = p.At + p.X * .24f + new Vector2(0, 2.18f + .09f * Sin(t * 1.3f)) * s;
        vista.Sample(l, t, at, .132f * s, 0, .91f * a, true, false);
        var focus = at + new Vector2(.1f * Sin(t), .44f + .12f * Sin(2.45f * t)) * s;
        l.Picture(ArtTiles.Moon, focus, 1.38f * s, 0, a, true);
        l.Picture(mark, focus, .94f * s, 0, a, true);
    }

    /// <summary>授法递篇，交物递原件，活物只移交照料印。结尾留在接手人的印与来路取同一画稿。</summary>
    internal InkPattern Relay(ArtPart? cargo, float size, bool fragment = false)
    {
        InkPattern path = ArtMotion.Exchange(cargo ?? (ArtPart)mark, size, .82f);
        return (InkLines l, in InkPose p, in Pigment ink) =>
        {
            path(l, p, ink);
            float t = p.Phase, lift = SmoothStep(0, 1, (t - .48f) * 2);
            float alpha = Clamp01((t - .39f) * 4) * Clamp01((1 - t) * 7);
            if (alpha <= .01f) return;
            var landing = p.At + new Vector2(.73f * lift, .61f + .69f * lift);
            l.Picture(fragment ? left : mark, landing, .39f + .35f * lift, .14f * (1 - lift), alpha);
            if (!fragment) l.Spot(landing + Vector2.up * .41f, .079f, ink.Core, alpha);
        };
    }

    /// <summary>判断应验时道印由小至大凝实，光从四角回收。</summary>
    internal void Confirm(InkLines l, in InkPose p, in Pigment ink)
    {
        float u = p.Phase;
        var at = p.At + new Vector2(-.82f,1 + .25f * u);
        float a = Clamp01(Min(u, 1 - u) * 6);
        l.Picture(mark, at, .5f + .61f * SmoothStep(0, 1, u * 1.8f), 0, a);
        for (int i = 0; i < 4; i++)
        {
            float angle = PI * i * .5f + u;
            var ray = new Vector2(Cos(angle), Sin(angle));
            l.Line(at + ray * (1.5f - u), at + ray * (1.76f - u), .09f, ink.Core, a);
        }
    }

    /// <summary>本门印记先出现裂缝，两半失光下坠。失败不画出交给他人的连线。</summary>
    internal void Break(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, fall = Clamp01((t - .33f) * 1.5f);
        float a = Clamp01(t * 8) * Clamp01((1 - t) * 3);
        var at = p.At + new Vector2(-.92f, 1.1f + .12f * Sin(PI * t));
        float split = .12f * Clamp01(fall * 8) + .43f * fall;
        for (int side = -1; side <= 1; side += 2)
        {
            var pos = at + new Vector2(side * split, -(1.1f + side * .24f) * fall * fall);
            l.Picture(side < 0 ? left : right, pos, 1.01f - .27f * fall, -side * fall * .74f, a);
            if (fall <= 0) continue;
            var cinder = at + new Vector2(.84f * side * fall, fall * (1.1f - 2.87f * fall));
            l.Spot(cinder, .072f, ink.Base, a);
        }
        float hot = Clamp01(1 - Abs(t - .36f) * 6);
        l.Line(at + new Vector2(.15f, .48f), at + new Vector2(-.12f, 0), .105f, "#fff1bb", hot);
        l.Line(at + new Vector2(-.12f, 0), at + new Vector2(.1f, -.48f), .091f, "#ff614a", hot);
    }
}
