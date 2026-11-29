using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>紫黑厚根拖着错拍的细芯，真正碰掉护身时在身侧拆成两小截。</summary>
internal sealed class FrayWardDrawing : IDisposable
{
    /// <summary>整像素画布的边长和一地块对应的像素数。</summary>
    private const int Size = 56, Density = 16;

    /// <summary>实色暗根、紫折面、冷芯与接触瞬间的小亮棱。</summary>
    private const string Ink = "#1c1229", Root = "#37234f", Face = "#765098",
        Core = "#c396ed", Flash = "#f5d9fc";

    /// <summary>世界内唯一一块随法术一起销毁的小画布。</summary>
    private readonly PixelWorldCanvas canvas;

    /// <summary>在原版人物前方放置一块只绘制短线的像素画布。</summary>
    /// <param name="parent">本次法术的原版画层根节点。</param>
    internal FrayWardDrawing(Transform parent) =>
        canvas = new PixelWorldCanvas(parent, "乱线 · 折丝", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);

    /// <summary>跟随真实尖端，先画厚根，再画错半拍的芯，最后读实际接触结果。</summary>
    /// <param name="tip">线头实际停留的位置与离地高度。</param>
    /// <param name="offset">原版人物实际显示偏移。</param>
    /// <param name="direction">投到屏幕上的来向。</param>
    /// <param name="gather">出手前的聚丝进度。</param>
    /// <param name="flight">出手以来的世界秒数，收势时固定在触碰那一拍。</param>
    /// <param name="after">收势进度，行进中为零。</param>
    /// <param name="hit">是否确实移除了本次护身。</param>
    internal void Draw(Vector3 tip, Vector2 offset, Vector2 direction, float gather, float flight, float after, bool hit)
    {
        Vector2 projected = (Vector2)tip + Vector2.up * tip.z + offset;
        Vector2 centre = new Vector2(Round(projected.x * Density), Round(projected.y * Density)) / Density;
        Vector2 nose = new(Size * .5f + (projected.x - centre.x) * Density,
            Size * .5f - (projected.y - centre.y) * Density);
        Vector2 axis = new(direction.x, -direction.y);
        Vector2 side = new(-axis.y, axis.x);
        canvas.Place(centre, false);
        canvas.Clear();

        float stretch = SmoothStep(0f, 1f, InverseLerp(0f, .15f, flight));
        float length = (Lerp(2f, 5f, gather) + 16f * stretch) * Lerp(1f, .33f, after);
        float tail = Lerp(1f, 0f, InverseLerp(.20f, .76f, after));
        if (tail > 0f)
            Trace(nose - axis * (after * 3f), axis, side, length, flight * 30f, tail);
        if (hit) Split(nose, axis, side, after);
        canvas.Publish();
    }

    /// <summary>确实结甲后，两截折丝在施术者掌前合拢。</summary>
    /// <param name="hand">施术者实际掌位。</param>
    /// <param name="offset">原版人物实际显示偏移。</param>
    /// <param name="direction">施放来向。</param>
    /// <param name="after">拆护身后的收势进度。</param>
    internal void DrawBraid(Vector3 hand, Vector2 offset, Vector2 direction, float after)
    {
        canvas.Place((Vector2)hand + Vector2.up * hand.z + offset, false);
        canvas.Clear();
        Vector2 centre = new(Size * .5f, Size * .5f);
        Vector2 axis = new(direction.x, -direction.y);
        Vector2 side = new(-axis.y, axis.x);
        float close = SmoothStep(0f, 1f, InverseLerp(0f, .65f, after));
        float opacity = 1f - InverseLerp(.65f, 1f, after);
        Vector2 fold = side * Lerp(6f, 1f, close);
        canvas.Poly(Ink, opacity, centre - fold - axis * 5f, centre - fold + axis * 3f,
            centre - fold + axis * 5f + side * 2f, centre - fold - axis * 3f + side);
        canvas.Poly(Face, opacity, centre + fold + axis * 5f, centre + fold - axis * 3f,
            centre + fold - axis * 5f - side * 2f, centre + fold + axis * 3f - side);
        canvas.Bar(centre - axis * 2f, centre + axis * 2f, .9f, Flash, close * opacity);
        canvas.Publish();
    }

    /// <summary>半拍落后的细芯跨过短结，尾部先留缺口再退成暗片。</summary>
    /// <param name="tip">正在行进的像素尖端。</param>
    /// <param name="axis">线头前进的画布方向。</param>
    /// <param name="side">折起处横向伸出的方向。</param>
    /// <param name="length">当前可见线的像素长度。</param>
    /// <param name="phase">这一刻折纹经过的拍数。</param>
    /// <param name="alpha">整条线退去的程度。</param>
    private void Trace(Vector2 tip, Vector2 axis, Vector2 side, float length, float phase, float alpha)
    {
        float lift = Sin(phase * .81f);
        float lateLift = Sin((phase - .5f) * .81f);
        Vector2 brow = tip - axis * (length * .23f) + side * (1.4f + .65f * lift);
        Vector2 crease = tip - axis * (length * .44f) - side * (1.25f - .80f * lift);
        Vector2 nick = tip - axis * (length * .66f) + side * .75f;
        Vector2 lower = side * (1.6f + 1.05f * Clamp01(length / 18f));
        canvas.Poly(Ink, alpha, tip, brow - side, crease - side, nick, crease + lower, brow + lower);
        canvas.Poly(Root, alpha, tip, brow, crease, nick, crease + lower * .55f, brow + lower * .62f);
        canvas.Poly(Face, alpha, tip, brow, crease + lower * .36f, crease, brow + side * 1.15f);
        canvas.Bar(tip, brow + side * ((lateLift - lift) * .68f), .68f, Core, alpha);
        if (length < 8f) return;

        Vector2 knot = crease - axis * .45f + side * ((lateLift - lift) * .8f);
        canvas.Poly(Core, alpha, knot, knot + axis * 2.25f + side * .40f, knot + side * 1.5f - axis * .7f);
        Vector2 stray = tip - axis * (length * .79f) - side * (.8f + .50f * lateLift);
        Vector2 tail = tip - axis * length + side * .6f;
        canvas.Poly(Ink, alpha, stray, stray + side * 2.25f - axis * 1.2f, tail);
        canvas.Bar(stray, Vector2.Lerp(stray, tail, .55f), .57f, Face, alpha);
    }

    /// <summary>从实际触点向来路错开两截，亮棱先熄，暗折随后变窄。</summary>
    /// <param name="touch">真正解除护身的画布坐标。</param>
    /// <param name="axis">这道线的来向。</param>
    /// <param name="side">短折横向岔开的方向。</param>
    /// <param name="after">确认接触后的收势进度。</param>
    private void Split(Vector2 touch, Vector2 axis, Vector2 side, float after)
    {
        float open = SmoothStep(0f, 1f, after);
        float fade = 1f - open;
        Vector2 high = touch - axis * (open * 5f) - side * (1f + open * 5.5f);
        Vector2 low = touch - axis * (1f + open * 6f) + side * (1.1f + open * 3.5f);
        Vector2 highFold = high - axis * (4.7f * fade) - side * (3.1f * fade);
        Vector2 lowFold = low - axis * (5.7f * fade) + side * (2.1f * fade);
        canvas.Poly(Ink, fade, high, highFold, highFold - axis * (2.6f * fade), high - axis * 1.65f + side);
        canvas.Poly(Ink, fade, low, lowFold, lowFold - axis * (2.1f * fade), low - side * 1.55f);
        canvas.Bar(high, highFold, .70f, Core, fade);
        canvas.Bar(low, lowFold, .80f, Face, fade);
        if (after < .29f)
            canvas.Bar(touch - axis * 2.2f - side * 1.1f, touch, .77f, Flash, 1f - after / .29f);
    }

    /// <summary>施放结束时交还像素图层。</summary>
    public void Dispose() => canvas.Dispose();
}
