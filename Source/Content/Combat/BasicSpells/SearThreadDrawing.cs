using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用少量实色画厚亮头、暗橙回尾，以及贴着真实触点裂开的短片。</summary>
internal sealed class SearThreadDrawing : IDisposable
{
    /// <summary>画幅容纳完整线尾，像素大小与原版人物相近。</summary>
    private const int Density = 16, Size = 104;
    private static readonly Vector2 Centre = Vector2.one * (Size * .5f);

    /// <summary>从焦红边、暗橙尾到近白热芯的实色色板。</summary>
    private const string Char = "#592027", Oxide = "#a44327", Copper = "#db642f",
        Honey = "#ffb85e", Core = "#fff1c6";

    /// <summary>透明画层和固定的画面纵横轴。</summary>
    private readonly PixelWorldCanvas canvas;
    private Vector2 axis, side;

    /// <summary>亮头展开的宽度取自实际碰撞截面。</summary>
    private readonly float widthScale;
    /// <summary>主位行进时把已经走过的热丝展开成双股。</summary>
    private readonly bool braided;

    /// <summary>随当前画面放置到世界像素格的画布中心。</summary>
    private Vector2 placed;

    /// <summary>为这一发创建透明像素画布。</summary>
    /// <param name="parent">原版世界中的施放节点。</param><param name="forward">路线在地图上的实方向。</param>
    /// <param name="widthScale">实际热头横截面的倍率。</param>
    /// <param name="braided">是否将主位热丝画成双股。</param>
    internal SearThreadDrawing(Transform parent, Vector2 forward, float widthScale, bool braided)
    {
        canvas = new PixelWorldCanvas(parent, "烙线 · 炽丝", RenderSortingLayerNames.EffectsTop_5,
            1, Size, Size, Density);
        Face(forward);
        this.widthScale = widthScale;
        this.braided = braided;
    }

    internal void Face(Vector2 forward)
    {
        axis = Screen(forward);
        side = new Vector2(-axis.y, axis.x);
    }

    /// <summary>脚边一小截暗红丝折拢，聚到离脚时才露出暖色。</summary>
    /// <param name="foot">当前脚边的真实起点。</param><param name="progress">起势已过的比例。</param>
    internal void Prepare(Vector3 foot, float progress)
    {
        Place(foot);
        Vector2 tip = At(foot);
        float open = SmoothStep(0f, 1f, progress);
        Vector2 bend = tip - axis * 3f + side * Lerp(2.4f, 1.25f, open);
        canvas.Bar(tip - axis * Lerp(5.6f, 4.4f, open), bend, .75f, Char);
        canvas.Bar(bend, tip, .7f, Oxide);
        canvas.Bar(tip - axis * Lerp(1.7f, 3f, open), tip, .7f, Copper, open);
        if (braided)
        {
            Vector2 root = tip - axis * Lerp(5f, 16f, open);
            Vector2 fold = tip - axis * 5f - side * Lerp(2f, 8f, open);
            canvas.Poly(Char, 1f, root, bend + side * 3f, tip, fold);
            canvas.Bar(root, fold, 2f, Oxide);
            canvas.Bar(fold, tip, 1.45f, Honey);
        }
        canvas.Publish();
    }

    /// <summary>只给实际走过的路线添线尾，亮块集中在线头。</summary>
    /// <param name="head">真实前沿位置。</param><param name="distance">已经沿路线走过的距离。</param>
    internal void Fly(Vector3 head, float distance)
    {
        Place(head);
        Vector2 tip = At(head);
        Tail(tip, TailPixels(distance), 1f);
        float length = Min(distance * Density, 9.5f);
        float width = Lerp(1f, 2.48f * widthScale, Clamp01(length / 6f));
        Head(tip, axis, length, width, 1f, Core);
        canvas.Publish();
    }

    /// <summary>在实触点压亮或碎暗，长尾向头部缩去，随后只剩少量离散短片。</summary>
    /// <param name="head">停住的路线中心。</param><param name="touch">实际触及的表面点。</param>
    /// <param name="distance">实际走过的距离。</param><param name="retreat">由挡面朝外的方向。</param>
    /// <param name="kind">触身、遇挡或走到尽头。</param><param name="age">收住后经过的世界秒数。</param>
    internal void Collapse(Vector3 head, Vector3 touch, float distance, Vector2 retreat, EffectEventKind kind, float age)
    {
        Place(touch);
        Vector2 point = At(touch);
        float lineFade = 1f - SmoothStep(0f, 1f, Clamp01(age / .12f));
        Vector2 tailEnd = At(head) - axis * Lerp(0f, 2.2f, 1f - lineFade);
        Tail(tailEnd, TailPixels(distance) * lineFade, lineFade);

        if (kind == EffectEventKind.Contact)
        {
            float pinch = Clamp01(age / .049f);
            Head(point, axis, Lerp(4.5f, 1.7f, pinch), Lerp(2.8f * widthScale, 3.25f, pinch), 1f - pinch, Core);
            Shard(point, -axis, -side, age - .024f, 6.1f, 3.5f, Honey);
            Shard(point, -axis, side, age - .038f, 4.6f, 2.6f, Copper);
        }
        else if (kind == EffectEventKind.Clash)
        {
            Vector2 back = Screen(retreat);
            Vector2 edge = new(-back.y, back.x);
            Head(point, -back, 3.5f, 2.1f, 1f - Clamp01(age / .043f), Copper);
            Shard(point, back, edge, age, 5.8f, 4.35f, Copper);
            Shard(point, back, -edge, age - .018f, 7.4f, 2.7f, Oxide);
            Shard(point, back, edge, age - .043f, 3.2f, 6.1f, Oxide);
        }
        else
            Head(point, axis, 4f * lineFade, 1.1f, lineFade, Copper);

        canvas.Publish();
    }

    /// <summary>在长暗丝末段用两条错开的橙边留出细缝，再折回来接入主线。</summary>
    /// <param name="tip">尾部所接的亮头。</param><param name="length">当前实长换算的像素数。</param>
    /// <param name="opacity">收尾时整条暗丝的可见程度。</param>
    private void Tail(Vector2 tip, float length, float opacity)
    {
        if (length < 1f || opacity <= 0f) return;
        Vector2 heel = tip - axis * length;
        Vector2 elbow = tip - axis * (length * .73f);
        Vector2 returnEnd = tip - axis * (length * .38f);
        float fold = Min(3f, length * .22f);
        canvas.Bar(heel, tip, 1f, Char, opacity);
        canvas.Bar(elbow, tip, .58f, Copper, opacity);
        Vector2 turn = heel + axis * (fold * .6f) + side * fold;
        Vector2 lip = elbow + side * (fold * .87f);
        canvas.Bar(heel, turn, .72f, Oxide, opacity);
        canvas.Bar(turn, lip, .78f, Oxide, opacity);
        canvas.Bar(lip, returnEnd + side * (fold * .4f), .63f, Oxide, opacity);
        if (braided)
        {
            float opening = Min(8f, length * .23f);
            Vector2 lower = elbow - side * opening;
            Vector2 upper = returnEnd + side * opening;
            canvas.Poly(Char, opacity, heel, lower, tip, upper);
            canvas.Bar(heel, lower, 2f, Oxide, opacity);
            canvas.Bar(lower, tip, 1.65f, Honey, opacity);
            canvas.Bar(heel, upper, 1.9f, Copper, opacity);
            canvas.Bar(upper, tip, 1.3f, Honey, opacity);
        }
    }

    /// <summary>画出钝亮前缘和偏在一侧的热芯，色块都留在路线前缘之后。</summary>
    /// <param name="tip">已经到达的实际前缘。</param>
    /// <param name="heading">当前亮块的前向，碰墙时转到墙面方向。</param>
    /// <param name="length">亮块沿路线的长度。</param>
    /// <param name="width">亮块的像素半宽。</param><param name="opacity">当前可见程度。</param>
    /// <param name="hot">这一拍允许出现的最亮颜色。</param>
    private void Head(Vector2 tip, Vector2 heading, float length, float width, float opacity, string hot)
    {
        Vector2 rim = new(-heading.y, heading.x);
        Vector2 neck = tip - heading * (length * .34f);
        Vector2 back = tip - heading * length;
        canvas.Poly(Char, opacity, tip - rim * (width * .60f), tip + rim * (width * .43f),
            neck + rim * width, back + rim * .55f, back - rim * .53f, neck - rim * (width * .86f));
        canvas.Poly(Copper, opacity, tip - rim * (width * .48f), tip + rim * (width * .34f),
            neck + rim * (width * .64f), back, neck - rim * (width * .66f));
        canvas.Poly(hot, opacity, tip - rim * (width * .39f), tip + rim * (width * .17f),
            neck + rim * (width * .28f), tip - heading * (length * .72f), neck - rim * (width * .53f));
    }

    /// <summary>断片从实触位置错时裂出，减速时变细，先降色再回暗。</summary>
    /// <param name="point">实际触点。</param><param name="back">离开触面的方向。</param>
    /// <param name="spread">断片分开的方向。</param><param name="age">扣除本片延迟的秒数。</param>
    /// <param name="recoil">最大后退像素数。</param><param name="opening">最大侧移像素数。</param>
    /// <param name="hot">断片裂开时的实色。</param>
    private void Shard(Vector2 point, Vector2 back, Vector2 spread, float age, float recoil, float opening, string hot)
    {
        if (age < 0f || age >= .178f) return;
        float life = age / .178f;
        float flow = PixelMotion.EaseOut(life);
        Vector2 edge = point + back * (recoil * flow) + spread * (opening * flow);
        Vector2 root = edge + back * Lerp(3.9f, 1.45f, flow);
        float alpha = 1f - SmoothStep(0f, 1f, life);
        canvas.Poly(Char, alpha, edge, root + spread * 1.4f, root + back * .6f, root - spread * .7f);
        canvas.Poly(life < .42f ? hot : Oxide, alpha, edge, root + spread * .75f, root - spread * .25f);
    }

    /// <summary>按世界像素格放置透明画布，移动时保持像素对齐。</summary>
    /// <param name="point">当前前沿或实触点。</param>
    private void Place(Vector3 point)
    {
        Vector2 projected = Project(point);
        placed = new Vector2(Round(projected.x * Density), Round(projected.y * Density)) / Density;
        canvas.Place(placed, false);
        canvas.Clear();
    }

    /// <summary>把实际世界触点换为当前画布中的像素位置。</summary>
    /// <param name="point">实际地图点与高度。</param>
    private Vector2 At(Vector3 point) => Centre + Screen(Project(point) - placed) * Density;

    /// <summary>沿原版画面方向叠上离地高度。</summary>
    /// <param name="point">实际地图点与高度。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>像素画布以向下为正方向。</summary>
    /// <param name="value">地图方向或偏移。</param>
    private static Vector2 Screen(Vector2 value) => new(value.x, -value.y);

    /// <summary>只画实际已走过的路线，远离热头的尾端先退去。</summary>
    /// <param name="distance">沿路线已经走过的距离。</param>
    private static float TailPixels(float distance) => Min(distance, 2.66f) * Density;

    /// <summary>主线已经散尽时清掉画布，留下单独收束的焰梭。</summary>
    internal void Clear()
    {
        canvas.Clear();
        canvas.Publish();
    }

    /// <summary>释放本次施放的透明画层。</summary>
    public void Dispose() => canvas.Dispose();
}
