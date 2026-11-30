using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.StoneHopCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以实际起脚和落脚为两端，画出背压的页岩扇和逐层伏回地面的落岩。</summary>
internal sealed partial class StoneHopDrawing
{
    /// <summary>像素密度和画布尺寸，为岩页的横展和空中轮廓留出边缘。</summary>
    private const int GrandDensity = 10, GrandSize = 640;

    /// <summary>形体按这一倍率封顶，保证最外层岩根和最高的断面都在画布内。</summary>
    private const float GrandScaleLimit = 6f;

    /// <summary>贴地暗根、断面、浅色岩面和新露出的层理。</summary>
    private const string RockRoot = "#382822", RockFace = "#775445", RockTop = "#B48A66", RockSeam = "#E0B78A";

    /// <summary>独立于普通落尘的巨相底层，固定在这一段跳路的中央。</summary>
    private PixelWorldCanvas grandCanvas;

    /// <summary>建立在原版人物背后的岩形画布。</summary>
    private void CreateGrandDrawing(Transform root)
    {
        grandCanvas = new PixelWorldCanvas(root, "跃岩 · 页岩扇", RenderSortingLayerNames.Objects_4,
            -109, GrandSize, GrandSize, GrandDensity);
        grandCanvas.Place(drawingCenter, false);
    }

    /// <summary>压身时先露出层理，蹬起后旧岩扇收拢，实际落点再显出新的岩扇。</summary>
    private void DrawGrand(Vector2 position, float time, float launchedAt, float landedAt, bool blocked, float height,
        float peak)
    {
        grandCanvas.Clear();
        float scale = Mathf.Min(GrandScaleLimit, appearance.At(time, appearance.Seconds));
        if (launchedAt < 0f)
        {
            float load = Mathf.Clamp01(time / Windup);
            DrawRockFan(origin, -forward, scale, PixelMotion.EaseOut(load), load * .35f, 0f);
        }
        else
        {
            float age = time - launchedAt;
            float sink = Mathf.Clamp01((age - .22f) / .30f);
            if (sink < 1f)
                DrawRockFan(origin, -forward, scale, 1f, Mathf.SmoothStep(.35f, 1f, age / .11f), sink);
        }

        if (landedAt >= 0f)
        {
            float age = time - landedAt;
            float spread = Mathf.SmoothStep(.45f, 1f, age / .065f);
            float sink = Mathf.Clamp01((age - .13f) / (Recovery - .13f));
            DrawRockFan(position, forward, scale, spread, 1f, sink);
        }
        else if (launchedAt >= 0f && !blocked)
        {
            float lift = Mathf.Clamp01(height / peak);
            Vector2 foot = GrandPixel(position);
            grandCanvas.Disc(foot, 5f * scale, 2f * scale, RockRoot, .58f * lift);
        }
        grandCanvas.Publish();
    }

    /// <summary>从实落坐标排岩。各块错时伏下，根部留在地面，棱面朝着实际发力方向。</summary>
    /// <param name="foot">这一扇岩形的真实发力脚点。</param>
    /// <param name="heading">岩扇扇面的展开方向。</param>
    /// <param name="scale">当前外形倍率。</param>
    /// <param name="spread">当前向外铺开的程度。</param>
    /// <param name="raise">当前抬升程度。</param>
    /// <param name="sink">当前伏回地面的程度。</param>
    private void DrawRockFan(Vector2 foot, Vector2 heading, float scale, float spread, float raise, float sink)
    {
        Vector2 transverse = new(-heading.y, heading.x);
        int count = Mathf.Clamp(Mathf.CeilToInt(scale), 3, 6);
        DrawRockFootprint(foot, heading, transverse, scale, spread, sink);
        for (int row = count - 1; row >= 0; row--)
        {
            float band = (row + .5f) / count;
            float settling = Mathf.SmoothStep(0f, 1f, (sink - band * .22f) / .78f);
            float fade = spread * (1f - settling);
            if (fade <= 0f) continue;
            for (int edge = -1; edge <= 1; edge += 2)
            {
                float variation = PixelMotion.Noise(seed, 2 * row + (edge > 0 ? 1 : 0));
                Vector2 basePoint = foot + scale * spread *
                    (heading * (.34f + .98f * band) + transverse * edge * (.35f + 1.44f * band));
                Vector2 at = GrandPixel(basePoint);
                float width = scale * (3.1f + 1.65f * (1f - band));
                float rise = scale * (7f + variation * 2.4f + (1f - band) * 9f) * raise *
                    (1f - settling) * (.7f + .3f * spread);
                float lean = edge * width * (.32f + spread * .38f);
                Vector2 tip = at + new Vector2(lean, -rise);
                Vector2 far = at + new Vector2(-width, 0f);
                Vector2 near = at + new Vector2(width * .86f, width * .21f);
                Vector2 joint = at + new Vector2(width * .18f, width * .52f);
                grandCanvas.Disc(at, width * 1.35f, width * .45f, RockRoot, .68f * fade);
                grandCanvas.Poly(RockRoot, fade, far, tip + new Vector2(-width * .29f, width * .34f),
                    tip, near, joint);
                grandCanvas.Poly(RockFace, fade, tip, near, joint,
                    Vector2.Lerp(joint, tip, .55f) + Vector2.left * (width * .37f));
                grandCanvas.Poly(RockTop, fade, tip, Vector2.Lerp(tip, near, .62f),
                    Vector2.Lerp(joint, tip, .47f), Vector2.Lerp(far, tip, .67f));
                grandCanvas.Poly(RockSeam, .82f * fade, Vector2.Lerp(far, tip, .77f),
                    Vector2.Lerp(tip, near, .31f), Vector2.Lerp(tip, near, .37f),
                    Vector2.Lerp(far, tip, .66f));
                grandCanvas.Poly(RockSeam, .52f * fade, Vector2.Lerp(far, tip, .42f),
                    Vector2.Lerp(tip, near, .58f), Vector2.Lerp(tip, near, .65f),
                    Vector2.Lerp(far, tip, .33f));
            }
        }
    }

    /// <summary>从脚点铺开不规则的双侧石阶，露出边缘和草地之间的空隙。</summary>
    /// <param name="foot">真实发力脚点。</param>
    /// <param name="heading">沿岩扇向外的方向。</param>
    /// <param name="transverse">岩扇展开的横向。</param>
    /// <param name="scale">当前外形倍率。</param>
    /// <param name="spread">向外铺开的程度。</param>
    /// <param name="sink">伏回地面的程度。</param>
    private void DrawRockFootprint(Vector2 foot, Vector2 heading, Vector2 transverse,
        float scale, float spread, float sink)
    {
        float extent = scale * spread;
        float fade = spread * (1f - Mathf.SmoothStep(0f, 1f, sink));
        for (int edge = -1; edge <= 1; edge += 2)
        {
            Vector2 side = transverse * edge;
            Vector2 near = GrandPixel(foot + extent * (heading * .2f + side * .28f));
            Vector2 middle = GrandPixel(foot + extent * (heading * .35f + side * .92f));
            Vector2 corner = GrandPixel(foot + extent * (heading * .82f + side * 1.72f));
            Vector2 outer = GrandPixel(foot + extent * (heading * 1.37f + side * 1.96f));
            Vector2 crest = GrandPixel(foot + extent * (heading * 1.45f + side * .8f));
            Vector2 inner = GrandPixel(foot + extent * (heading * .63f + side * .23f));
            grandCanvas.Poly(RockRoot, .81f * fade, near, middle, corner, outer, crest, inner);
            grandCanvas.Poly(RockFace, .9f * fade, middle, corner, Vector2.Lerp(corner, crest, .43f), crest, inner);
            grandCanvas.Poly(RockTop, .9f * fade, corner, outer, Vector2.Lerp(outer, crest, .66f),
                Vector2.Lerp(corner, crest, .43f));
        }
    }

    /// <summary>地图的纵向坐标向上，画布的行号向下。</summary>
    /// <param name="point">真实地面坐标。</param>
    private Vector2 GrandPixel(Vector2 point) => new(
        GrandSize * .5f + (point.x - drawingCenter.x) * GrandDensity,
        GrandSize * .5f - (point.y - drawingCenter.y) * GrandDensity);
}
