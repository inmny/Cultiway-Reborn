using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两条厚侧硬折膜在脚边错时合口，折棱很快降回地面。</summary>
internal sealed class ShadowShearsDrawing : IDisposable
{
    /// <summary>按原版人物比例选择的像素密度和画布边长。</summary>
    private const int Density = 12;

    /// <summary>巨相为纵向翻起的折膜和落回地面的碎片留出画幅。</summary>
    private readonly int size;

    /// <summary>紫黑断面、墨蓝厚侧、冷紫折面和窄蓝冷边。</summary>
    private const string Ink = "#181326", Side = "#222747", Face = "#594571",
        BackFace = "#3e426b", Rim = "#a7b0e8", Flash = "#cadefa";

    /// <summary>底层保留原版人物遮挡，脚前只有近片的翻折。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>当前画布对齐的世界中心。</summary>
    private Vector2 centre;

    /// <summary>建立两层随本次施放回收的画布。</summary>
    /// <param name="parent">当前世界的法术根节点。</param>
    /// <param name="grand">是否需要容纳伸展的巨相折膜。</param>
    internal ShadowShearsDrawing(Transform parent, bool grand)
    {
        size = grand ? 480 : 72;
        ground = new PixelWorldCanvas(parent, "影剪 · 贴地折面", RenderSortingLayerNames.Objects_4, -107, size, size, Density);
        front = new PixelWorldCanvas(parent, "影剪 · 脚前卷边", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>按两片真实尖端画合口，结算后压平本色并落下短碎边。</summary>
    /// <param name="lead">先合的一片尖端。</param>
    /// <param name="follow">后合的一片尖端。</param>
    /// <param name="direction">本次出手方向。</param>
    /// <param name="travel">两片已经走过的比例。</param>
    /// <param name="gather">起势的成形进度。</param>
    /// <param name="after">从实际结算到收尽的进度。</param>
    /// <param name="hit">是否确实剪除目标身上的疾行。</param>
    /// <param name="stop">实际脚点或挡点。</param>
    /// <param name="scale">影钩实际展开的尺度。</param>
    /// <param name="appearance">当前已长出的外观倍率。</param>
    internal void Draw(Vector3 lead, Vector3 follow, Vector2 direction, float travel, float gather, float after,
        bool hit, Vector3 stop, float scale, float appearance)
    {
        Vector3 middle = (lead + follow) * .5f;
        centre = new Vector2(Round(middle.x * Density), Round(middle.y * Density)) / Density;
        ground.Place(centre, false);
        front.Place(centre, false);
        ground.Clear();
        front.Clear();

        Vector2 axis = new(direction.x, -direction.y);
        Vector2 side = new(-axis.y, axis.x);
        float open = SmoothStep(0f, 1f, gather);
        float collapse = SmoothStep(0f, 1f, after);
        if (hit)
        {
            float pinch = 1f - InverseLerp(0f, .36f, after);
            lead = Vector3.Lerp(lead, stop, pinch);
            follow = Vector3.Lerp(follow, stop, pinch);
        }

        float alpha = Lerp(.25f, 1f, open) * (1f - collapse);
        float leadFold = SmoothStep(0f, 1f, InverseLerp(.27f, .86f, travel));
        float followFold = SmoothStep(0f, 1f, InverseLerp(.46f, 1f, travel));
        Fold(lead, axis, side, open, leadFold, collapse, alpha, scale);
        Fold(follow, axis, -side, open, followFold, collapse, alpha, scale);
        if (appearance > 1f)
        {
            float growth = Min(appearance - 1f, 3.4f);
            RaisedFold(lead, axis, side, leadFold, collapse, alpha, growth);
            RaisedFold(follow, axis, -side, followFold, collapse, alpha, growth);
        }
        if (hit) CutMark(Pixel(stop), axis, side, after);
        ground.Publish();
        front.Publish();
    }

    /// <summary>贴地投影先沿来路张开，三段厚折棱再依序翻高，合口后从臂根向刃尖塌回。</summary>
    /// <param name="point">实际刃尖，巨相从这里长出。</param>
    /// <param name="axis">送影的方向。</param>
    /// <param name="outward">朝影钩外侧的方向。</param>
    /// <param name="fold">这一片的扣合进度。</param>
    /// <param name="collapse">收势进度。</param>
    /// <param name="alpha">该片的可见强度。</param>
    /// <param name="growth">超过原大小的部分。</param>
    private void RaisedFold(Vector3 point, Vector2 axis, Vector2 outward, float fold, float collapse, float alpha,
        float growth)
    {
        Vector2 tip = Pixel(point);
        Vector2 floor = tip + Vector2.up * (point.z * Density);
        float length = 30f * growth * Lerp(1f, .34f, collapse);
        float width = 24f * growth * Lerp(1f, .48f, fold);
        Vector2 heel = floor - axis * (length * .54f);
        Vector2 shoulder = floor + axis * (length * .43f) + outward * width;
        Vector2 jaw = floor + axis * (length * Lerp(1.22f, .64f, fold)) + outward * (width * .64f);
        ground.Poly(Ink, alpha * .63f, floor, jaw, shoulder, heel, Vector2.Lerp(heel, floor, .42f));

        var layer = outward.y >= 0f ? front : ground;
        float rise = 24f * growth * (1f - collapse);
        Vector2 highHeel = heel - Vector2.up * (rise * .26f);
        Vector2 highShoulder = shoulder - Vector2.up * (rise * Lerp(1f, .70f, fold));
        Vector2 highJaw = jaw - Vector2.up * (rise * Lerp(.54f, .86f, fold));
        layer.Poly(Ink, alpha, heel, shoulder, jaw, tip, highJaw, highShoulder, highHeel);
        layer.Poly(Side, alpha, heel, shoulder, highShoulder, highHeel);
        layer.Poly(outward.y >= 0f ? Face : BackFace, alpha, shoulder, jaw, highJaw, highShoulder);
        layer.Poly(Side, alpha, jaw, tip, highJaw);
        Vector2 ridge = Vector2.Lerp(highShoulder, highJaw, .62f);
        Vector2 throat = Vector2.Lerp(shoulder, jaw, .69f);
        layer.Poly(Rim, alpha * .86f, highShoulder, ridge, Vector2.Lerp(ridge, throat, .28f),
            Vector2.Lerp(highShoulder, shoulder, .42f));
        layer.Bar(Vector2.Lerp(floor, jaw, .32f), jaw, 1.35f, BackFace, alpha);
        layer.Bar(highHeel, highShoulder, 1f, Face, alpha);
        layer.Bar(highShoulder, highJaw, 1.2f, Rim, alpha);
        layer.Bar(highJaw, tip, .78f, Rim, alpha);
        for (int index = 1; index <= 3; index++)
        {
            float along = index * .25f;
            Vector2 crest = Vector2.Lerp(highShoulder, highJaw, along);
            Vector2 root = Vector2.Lerp(shoulder, jaw, along);
            Vector2 notch = Vector2.Lerp(crest, root, .52f);
            layer.Poly(BackFace, alpha, crest, notch - axis * 1.4f, notch + axis * 1.4f);
            layer.Bar(crest, notch, .45f, Rim, alpha * .62f);
        }
    }

    /// <summary>由暗断口、厚侧和受光的短棱组成一条带缺口的卷边。</summary>
    /// <param name="point">该片实际尖端。</param>
    /// <param name="axis">在画布上前进的方向。</param>
    /// <param name="outward">这一片向外卷起的方向。</param>
    /// <param name="gather">起势成形的进度。</param>
    /// <param name="fold">这一片向内扣合的进度。</param>
    /// <param name="collapse">膜落回地面的进度。</param>
    /// <param name="alpha">当前膜的实色强度。</param>
    /// <param name="scale">影膜的横向尺度。</param>
    private void Fold(Vector3 point, Vector2 axis, Vector2 outward, float gather, float fold, float collapse, float alpha,
        float scale)
    {
        bool near = outward.y >= 0f;
        var layer = near ? front : ground;
        Vector2 tip = Pixel(point);
        float length = Lerp(4f, near ? 15f : 13f, gather) * Lerp(1f, .38f, collapse);
        float width = Lerp(1.5f, 5.8f, gather) * Lerp(1f, .54f, fold) * Lerp(1f, .24f, collapse) * scale;
        Vector2 lip = tip - axis * (length * .04f) + outward * (width * Lerp(.83f, .67f, fold));
        Vector2 crown = tip - axis * (length * Lerp(.26f, .36f, fold)) + outward * (width * 1.25f);
        Vector2 shoulder = tip - axis * (length * .61f) + outward * (width * .80f);
        Vector2 tail = tip - axis * length + outward * (width * .10f);
        Vector2 root = tip - axis * (length * .60f) + outward * (width * .19f);
        Vector2 notch = tip - axis * (length * .27f) + outward * (width * .59f);
        Vector2 tooth = tip - axis * (length * .15f) + outward * (width * .10f);
        Vector2 crease = Vector2.Lerp(notch, crown, .48f);
        Vector2 bevel = Vector2.Lerp(root, shoulder, .56f);
        Vector2 floor = new(0f, point.z * Density + 1.15f);

        ground.Poly(Ink, alpha * .28f, tip + floor, crown + floor, shoulder + floor, tail + floor, root + floor);
        layer.Poly(Ink, alpha, tip, lip, crown, shoulder, tail, root, notch, tooth);
        layer.Poly(Side, alpha, tip, lip, crown, shoulder, tail, bevel, notch, tooth);
        layer.Poly(near ? Face : BackFace, alpha, lip, crown, shoulder, bevel, crease, notch);
        float rim = alpha * Lerp(.58f, .98f, fold);
        layer.Bar(Vector2.Lerp(crown, shoulder, .30f), lip, .65f, Rim, rim);
        layer.Bar(lip, Vector2.Lerp(lip, tip, .73f), .58f, Rim, rim);
    }

    /// <summary>从已确认脚点分出两截窄折棱，亮处先灭，暗片随后贴地退尽。</summary>
    /// <param name="foot">实际脚点在画布上的位置。</param>
    /// <param name="axis">来向在画布上的方向。</param>
    /// <param name="side">两片分开的方向。</param>
    /// <param name="after">接触后的收势进度。</param>
    private void CutMark(Vector2 foot, Vector2 axis, Vector2 side, float after)
    {
        float move = SmoothStep(0f, 1f, after);
        float length = Lerp(6.2f, 1.7f, move);
        float fade = 1f - move;
        Vector2 first = foot - axis * (move * 4.3f) + side * (move * 4f);
        Vector2 second = foot - axis * (move * 5.7f) - side * (move * 3.2f);
        ground.Poly(Face, fade, first, first - axis * length + side * (2.2f * fade),
            first - axis * (length * .49f) - side * fade);
        ground.Poly(Side, fade, second, second - axis * length - side * (2.4f * fade),
            second - axis * (length * .43f) + side * fade);
        front.Bar(foot - side * 1.8f, foot + side * 2.4f, .58f, Flash, 1f - InverseLerp(0f, .28f, after));
    }

    /// <summary>将世界脚位和实际离地高度映到画布。</summary>
    /// <param name="point">地面坐标和离地高度。</param>
    private Vector2 Pixel(Vector3 point) => new(size * .5f + (point.x - centre.x) * Density,
        size * .5f - (point.y - centre.y + point.z) * Density);

    /// <summary>两张画布随施放同时退场。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
