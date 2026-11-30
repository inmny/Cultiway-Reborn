using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两折紫黑薄片从掌前送出，触身时一小段冷棱沿上身边侧翻回。</summary>
internal sealed class SnuffGleamDrawing : IDisposable
{
    /// <summary>像素密度与覆盖局部上身的画布大小。</summary>
    private const int Size = 48, Density = 16;

    /// <summary>实色暗面、翻面露出的紫色，以及少量冷亮切棱。</summary>
    private const string Back = "#221631", Fold = "#3d2857", Face = "#674583", Turn = "#8d65a7",
        Edge = "#abb5e6", Glint = "#ded7f7";

    /// <summary>只绘制离地薄片的透明图层，人物和地影由原版绘制。</summary>
    private readonly PixelWorldCanvas canvas;

    /// <summary>把少量实际盖到人物的片面交给原版前层。</summary>
    /// <param name="parent">该施放的原版画层根节点。</param>
    internal SnuffGleamDrawing(Transform parent) =>
        canvas = new PixelWorldCanvas(parent, "断辉 · 双折", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);

    /// <summary>按实际尖端定位，行进时错开两折，收势时从真实触点回翻。</summary>
    /// <param name="tip">实际尖端的地图位置和高度。</param>
    /// <param name="offset">相邻人物产生的显示偏移。</param>
    /// <param name="direction">尖端在屏幕中的前进方向。</param>
    /// <param name="gather">起折的进度。</param>
    /// <param name="flight">影带已经走过的行进比例。</param>
    /// <param name="after">收势进度。</param>
    /// <param name="removed">是否确认原版增益已结束。</param>
    internal void Draw(Vector3 tip, Vector2 offset, Vector2 direction, float gather, float flight, float after,
        bool removed, Vector3? size = null)
    {
        Vector2 point = (Vector2)tip + Vector2.up * tip.z + offset;
        Vector2 centre = new Vector2(Round(point.x * Density), Round(point.y * Density)) / Density;
        Vector2 nose = new(Size * .5f + (point.x - centre.x) * Density,
            Size * .5f - (point.y - centre.y) * Density);
        Vector2 axis = new(direction.x, -direction.y);
        Vector2 side = new(-axis.y, axis.x);
        if (side.y > 0f) side = -side;
        Vector3 scale = size ?? Vector3.one;
        canvas.SetWorldScale(Sqrt(scale.x * scale.y), scale.z);
        canvas.Place(centre, false);
        canvas.Clear();

        float open = SmoothStep(0f, 1f, gather);
        float retreat = SmoothStep(0f, 1f, InverseLerp(0f, removed ? .63f : .84f, after));
        if (open > 0f && retreat < 1f)
        {
            float pace = SmoothStep(0f, 1f, InverseLerp(0f, .46f, flight));
            float length = (Lerp(2.3f, 5.3f, open) + 8f * pace) * Lerp(1f, .28f, retreat);
            float width = Lerp(1.2f, 2.65f, open) * (1f - retreat * .82f);
            Ribbon(nose - axis * (retreat * 3.7f), axis, side, length, width, flight, 1f - retreat);
        }
        if (removed) Curl(nose, axis, side, after);
        canvas.Publish();
    }

    /// <summary>两折共用一个暗底。前折先露冷棱，后折稍迟露出内侧实面。</summary>
    private void Ribbon(Vector2 tip, Vector2 axis, Vector2 side, float length, float width, float flight, float alpha)
    {
        float leading = Lerp(.58f, 1.18f, Sin(PI * Clamp01(flight + .09f)));
        float following = Lerp(.32f, 1.05f, Sin(PI * Clamp01(flight - .12f)));
        Vector2 first = tip - axis * (length * .25f) + side * (width * leading);
        Vector2 hinge = tip - axis * (length * .47f) - side * (width * .51f);
        Vector2 second = tip - axis * (length * .73f) - side * (width * following);
        Vector2 tail = tip - axis * length + side * (width * .6f);
        Vector2 cheek = hinge - side * (width * .77f);
        Vector2 back = second + side * (width * .99f);
        canvas.Poly(Back, alpha, tip, first, hinge + side * (width * .72f), back, tail, second, cheek);
        canvas.Poly(Fold, alpha, tail, second, cheek, hinge + side * (width * .56f), back);
        canvas.Poly(Face, alpha, tip, first, hinge + side * (width * .58f), hinge, cheek);
        canvas.Poly(Turn, alpha, tip, first, hinge, Vector2.Lerp(hinge, tip, .33f) + side * (width * .15f));
        canvas.Poly(Face, alpha, second, cheek, Vector2.Lerp(back, second, .35f));
        canvas.Bar(tip, Vector2.Lerp(tip, first, .72f), .53f, Edge, alpha);
        if (flight > .24f && flight < .83f)
            canvas.Bar(second, Vector2.Lerp(second, cheek, .50f), .42f, Turn, alpha);
    }

    /// <summary>触点处翻回一小片带折棱的暗面。亮色沿来路退出，再露回原版人物。</summary>
    private void Curl(Vector2 touch, Vector2 axis, Vector2 side, float after)
    {
        float turn = SmoothStep(0f, 1f, InverseLerp(0f, .62f, after));
        float fade = 1f - InverseLerp(.39f, .92f, after);
        if (fade <= 0f) return;
        Vector2 lip = touch - axis * (turn * 3f) + side * (turn * 2f);
        Vector2 corner = lip - axis * (1.4f + turn * 3.6f) + side * (2.7f + turn * 1.8f);
        Vector2 heel = corner - axis * (3.5f * fade) - side * (2.2f * fade);
        canvas.Poly(Back, fade, lip, corner, heel, heel - side * (1.4f * fade), lip - axis * (1.7f * fade));
        canvas.Poly(Face, fade, lip, corner, heel, Vector2.Lerp(lip, heel, .56f) - side);
        canvas.Bar(lip, Vector2.Lerp(lip, corner, .8f), .6f, Edge, fade);
        float flash = 1f - InverseLerp(.06f, .31f, after);
        if (flash > 0f)
            canvas.Bar(lip, Vector2.Lerp(lip, corner, .47f), .57f, Glint, flash);
    }

    /// <summary>随施放结束归还透明图层。</summary>
    public void Dispose() => canvas.Dispose();
}
