using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在格心铺开三片错时解卷的短叶，亮面跟着折边翻出。</summary>
internal sealed class LeafCoverDrawing : IDisposable
{
    /// <summary>整张画布恰好覆盖一格，叶尖与格边留出间隔。</summary>
    private const int Size = 24;
    private static readonly Vector2 Centre = new(Size * .5f, Size * .5f);

    /// <summary>一片叶从根到尖的半宽，末段明显收细。</summary>
    private static readonly float[] Widths = { .70f, 1.90f, 2.65f, 2.85f, 2.35f, 1.40f, .08f };

    /// <summary>完整的暗缘、厚根、叶背、两面叶肉与短暂的折边高光。</summary>
    private const string Edge = "#1D3523", Root = "#2D4C2B", Back = "#396136",
        Shade = "#4B7735", Face = "#6C983E", Lip = "#9BBC56", Glint = "#CEDB79";

    /// <summary>本次只占一格的透明像素画布。</summary>
    private readonly PixelWorldCanvas canvas;

    /// <summary>画布翻转后仍指向实际接续草边的方向。</summary>
    private readonly Vector2 grassEdge;
    private readonly bool mirror;

    /// <summary>把画面放在地表上、人物脚下。</summary>
    /// <param name="parent">本次施放的世界根节点。</param>
    /// <param name="centre">目标格心。</param>
    /// <param name="mirror">是否依来向翻转左右。</param>
    /// <param name="edge">接过卷叶的草边方向，普通施放无草边。</param>
    internal LeafCoverDrawing(Transform parent, Vector2 centre, bool mirror, Vector2Int edge)
    {
        this.mirror = mirror;
        grassEdge = new Vector2(mirror ? -edge.x : edge.x, edge.y);
        canvas = new PixelWorldCanvas(parent, "铺叶 · 卷叶", RenderSortingLayerNames.Objects_4, -94, Size, Size, Size);
        canvas.Place(centre, mirror);
    }

    /// <summary>移动原卷叶的支点，保留起手来向。</summary>
    internal void Place(Vector3 point, Vector3 size)
    {
        canvas.Place((Vector2)point + Vector2.up * point.z, mirror);
        canvas.SetWorldScale(size.x, size.y);
    }

    /// <summary>三片叶一片接一片展开，收空时顺原来的折线收回。</summary>
    /// <param name="elapsed">叶片形状对应的世界秒数。</param>
    /// <param name="opacity">整片叶在空收时的可见程度。</param>
    internal void Unfurl(float elapsed, float opacity = 1f)
    {
        canvas.Clear();
        float time = elapsed / LeafCoverCast.ContactAt;
        DrawLeaves(time, 0f, opacity);
        canvas.Publish();
    }

    /// <summary>触地后只保留压低、缩短的叶片余形，原版草皮在下方露出。</summary>
    /// <param name="progress">从实际触地到收尽的进度。</param>
    internal void Settle(float progress)
    {
        canvas.Clear();
        DrawLeaves(1f, progress, 1f - SmoothStep(0f, 1f, progress));
        canvas.Publish();
    }

    /// <summary>先画靠后的两片，再画朝脚前的短叶和相连的厚根。</summary>
    /// <param name="time">从抱卷到触地的进度。</param>
    /// <param name="settle">触地后叶片贴下和缩回的进度。</param>
    /// <param name="opacity">这拍余形的可见程度。</param>
    private void DrawLeaves(float time, float settle, float opacity)
    {
        if (grassEdge != Vector2.zero)
        {
            Vector2 root = Centre + grassEdge * 11f;
            float grow = SmoothStep(0f, 1f, InverseLerp(0f, .4f, time));
            Vector2 tip = root - grassEdge * (10f * grow);
            canvas.Bar(root, tip, 1.6f, Edge, opacity * grow);
            canvas.Bar(root, tip, .7f, Lip, opacity * grow);
        }
        Leaf(new Vector2(-.83f, -.56f), 10.3f, time, settle, opacity);
        Leaf(new Vector2(.86f, -.51f), 10.9f, InverseLerp(.13f, .96f, time), settle, opacity);
        Leaf(new Vector2(.20f, .98f), 8.4f, InverseLerp(.27f, 1f, time), settle, opacity);
    }

    /// <summary>从厚根走到叶尖，逐段摆放翻起的叶脊，沿它填入暗侧、叶面和正在外翻的亮边。</summary>
    /// <param name="axis">叶片从格心指向尖端的方向。</param>
    /// <param name="length">叶片完全铺开时的像素长度。</param>
    /// <param name="progress">该片叶从卷起到铺开的进度。</param>
    /// <param name="settle">接触后逐渐缩短的进度。</param>
    /// <param name="opacity">当前叶片的可见程度。</param>
    private void Leaf(Vector2 axis, float length, float progress, float settle, float opacity)
    {
        if (progress <= 0f) return;
        float emerge = SmoothStep(0f, 1f, InverseLerp(0f, .23f, progress));
        float front = SmoothStep(-.36f, 1.2f, progress);
        float step = length / (Widths.Length - 1) * Lerp(.66f, 1f, emerge) * Lerp(1f, .63f, settle);
        float alpha = opacity * emerge;
        Vector2 side = new(-axis.y, axis.x);
        Vector2 spine = Centre + axis * .25f;
        float width = Widths[0];
        for (int index = 1; index < Widths.Length; index++)
        {
            float along = (index - .5f) / (Widths.Length - 1);
            float fold = along - front;
            float angle = 2.8f * SmoothStep(0f, 1f, InverseLerp(-.16f, .64f, fold));
            Vector2 next = spine + axis * (step * Cos(angle)) - Vector2.up * (step * Sin(angle) * .82f);
            float nextWidth = Widths[index] * Lerp(.63f, 1f, emerge) * Lerp(1f, .67f, settle);
            Strip(spine, next, side, width, nextWidth, along, fold, settle, alpha);
            spine = next;
            width = nextWidth;
        }
    }

    /// <summary>用实色托起薄面，亮色只在转折处和它紧靠的一截叶脊露出。</summary>
    /// <param name="root">这一段靠根的脊点。</param>
    /// <param name="tip">这一段靠尖的脊点。</param>
    /// <param name="side">从叶脊横向量宽度的方向。</param>
    /// <param name="fromWidth">靠根一端的半宽。</param>
    /// <param name="toWidth">靠尖一端的半宽。</param>
    /// <param name="along">该段在整片叶上的位置。</param>
    /// <param name="fold">该段离翻边的相对距离。</param>
    /// <param name="settle">触地后的收尾进度。</param>
    /// <param name="alpha">这一段的可见程度。</param>
    private void Strip(Vector2 root, Vector2 tip, Vector2 side, float fromWidth, float toWidth,
        float along, float fold, float settle, float alpha)
    {
        Vector2 left = root - side * (fromWidth * .93f), right = root + side * fromWidth;
        Vector2 endLeft = tip - side * (toWidth * .93f), endRight = tip + side * toWidth;
        Vector2 foot = Vector2.up * Lerp(along < .35f ? 1.35f : .74f, .30f, settle);
        canvas.Poly(Edge, alpha, left - side * .45f, endLeft - side * .45f,
            endRight + side * .42f + foot, right + side * .42f + foot);
        bool showingFace = fold < .12f;
        bool turning = fold >= -.16f && fold < .16f;
        canvas.Poly(along < .2f ? Root : showingFace ? Shade : Back, alpha, left, endLeft, tip, root);
        canvas.Poly(along < .2f ? Back : turning ? Lip : showingFace ? Face : Root,
            alpha, root, tip, endRight, right);
        if (along > .22f && along < .78f && (turning || showingFace))
        {
            canvas.Bar(root + side * .23f, tip + side * .23f, turning ? .41f : .32f,
                turning ? Glint : Lip, alpha);
        }
    }

    /// <summary>最后一片叶退场时一并回收临时画布。</summary>
    public void Dispose() => canvas.Dispose();
}
