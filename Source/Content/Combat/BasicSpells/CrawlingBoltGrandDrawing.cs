using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CrawlingBoltCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class CrawlingBoltDrawing
{
    /// <summary>较宽的地面雷槽和向上翻起的折脊分层绘制。</summary>
    private const int GrandCanvasSize = 264, GrandDensity = 8;
    private PixelWorldCanvas trench, ridge;
    private Vector2 grandCentre;

    /// <summary>为雷槽和竖起的折面各留一层像素画布。</summary>
    private void CreateGrandDrawing(Transform root)
    {
        trench = new PixelWorldCanvas(root, "流雷 · 雷槽", RenderSortingLayerNames.Objects_4, -109,
            GrandCanvasSize, GrandCanvasSize, GrandDensity);
        ridge = new PixelWorldCanvas(root, "流雷 · 翻起的折脊", RenderSortingLayerNames.Objects_4, -107,
            GrandCanvasSize, GrandCanvasSize, GrandDensity);
    }

    /// <summary>只在真实扫过的路段上翻起实色折脊，再按经过先后逐段倒下。</summary>
    private void DrawGrand(CrawlingBoltPath path, float time, float stopAt,
        IReadOnlyList<(Vector3 Point, Vector2 Direction, float At, bool Hurt)> flashes)
    {
        trench.Clear();
        ridge.Clear();
        grandCentre = path.Centre + Vector2.up * 3f;
        trench.Place(grandCentre, false);
        ridge.Place(grandCentre, false);
        float reachedAt = stopAt < 0f ? time : stopAt;
        float growth = Min(7f, appearance.At(Max(0f, time - ReleaseAt), appearance.Seconds));
        for (int index = 0; index < CrawlingBoltPath.Segments; index++)
        {
            float from = Max(path.KnotTime(index), time - GrandTrailLife);
            float to = Min(path.KnotTime(index + 1), reachedAt);
            if (to <= from) continue;

            var first = path.Sample(index, from);
            var last = path.Sample(index, to);
            Vector2 delta = last.Point - first.Point;
            Vector2 side = new Vector2(-delta.y, delta.x).normalized;
            float age = time - (from + to) * .5f;
            float freshness = 1f - SmoothStep(0f, 1f, InverseLerp(.25f, GrandTrailLife, age));
            float lift = growth * (.83f + .44f * PixelMotion.Noise(seed, index + 18)) *
                SmoothStep(0f, 1f, (to - from) / .12f) * Sqrt(freshness);
            DrawGrandFold(first.Point, last.Point, side, first.Width, last.Width, lift, freshness, index);
        }
        foreach (var flash in flashes)
        {
            float life = 1f - (time - flash.At) / GrandFlashLife;
            if (life is <= 0f or > 1f) continue;
            Vector2 point = flash.Point;
            Vector2 side = new(-flash.Direction.y, flash.Direction.x);
            float lift = growth * .48f * Sqrt(life);
            Vector2 contact = GrandPixel(point, flash.Point.z);
            ridge.Poly(flash.Hurt ? "#97dbff" : "#6ca1d2", life,
                contact, GrandPixel(point + side * .44f, flash.Point.z + lift * .55f),
                GrandPixel(point - flash.Direction * .28f, flash.Point.z + lift));
            ridge.Poly("#f0fdff", life, contact,
                GrandPixel(point - side * .30f, flash.Point.z + lift * .58f),
                GrandPixel(point + flash.Direction * .19f, flash.Point.z + lift * .38f));
        }
        trench.CutTiles(grandCentre, open);
        trench.Publish();
        ridge.Publish();
    }

    /// <summary>用真实宽度画暗色雷槽，再把棘状亮脊从一侧掀到另一侧。</summary>
    /// <param name="first">已扫过段的起点。</param>
    /// <param name="last">已扫过段的终点。</param>
    /// <param name="side">该段的横向。</param>
    /// <param name="startWidth">段首的实际作用半宽。</param>
    /// <param name="endWidth">段尾的实际作用半宽。</param>
    /// <param name="lift">竖起的可见高度。</param>
    /// <param name="freshness">该段剩余的可见程度。</param>
    /// <param name="index">折段编号，决定翻起的一侧。</param>
    private void DrawGrandFold(Vector2 first, Vector2 last, Vector2 side, float startWidth, float endWidth,
        float lift, float freshness, int index)
    {
        Vector2 firstLeft = first + side * startWidth, firstRight = first - side * startWidth;
        Vector2 lastLeft = last + side * endWidth, lastRight = last - side * endWidth;
        trench.Poly("#163052", freshness * .94f, GrandPixel(firstLeft), GrandPixel(firstRight),
            GrandPixel(lastRight), GrandPixel(lastLeft));
        trench.Poly("#4391cb", freshness * .78f, GrandPixel(firstLeft), GrandPixel(first),
            GrandPixel(lastRight), GrandPixel(last));

        Vector2 toe = GrandPixel(index % 2 == 0 ? firstLeft : firstRight);
        Vector2 heel = GrandPixel(index % 2 == 0 ? lastRight : lastLeft);
        Vector2 crown = GrandPixel(Vector2.Lerp(first, last, .40f), lift);
        Vector2 notch = GrandPixel(Vector2.Lerp(first, last, .54f), lift * .59f);
        Vector2 crest = GrandPixel(Vector2.Lerp(first, last, .74f), lift * .82f);
        Vector2 shoulder = GrandPixel(Vector2.Lerp(first, last, .93f), lift * .41f);
        Vector2 seam = GrandPixel(Vector2.Lerp(first, last, .49f), lift * .29f);
        ridge.Poly("#122957", freshness, toe, heel, shoulder, crest, notch, crown);
        ridge.Poly("#286ec2", freshness, toe, seam, notch, crown);
        ridge.Poly("#60b9f3", freshness, seam, shoulder, crest, notch);
        ridge.Poly("#d8f6ff", freshness, crown, notch,
            GrandPixel(Vector2.Lerp(first, last, .43f), lift * .76f));
        ridge.Poly("#addefd", freshness, crest, shoulder,
            GrandPixel(Vector2.Lerp(first, last, .68f), lift * .54f));
    }

    /// <summary>把地面支点和离地高度投到原版俯视画面。</summary>
    /// <param name="point">地面支点。</param>
    /// <param name="lift">离地高度。</param>
    private Vector2 GrandPixel(Vector2 point, float lift = 0f)
    {
        Vector2 local = point - grandCentre;
        return new Vector2(GrandCanvasSize * .5f + local.x * GrandDensity,
            GrandCanvasSize * .5f - (local.y + lift) * GrandDensity);
    }
}
