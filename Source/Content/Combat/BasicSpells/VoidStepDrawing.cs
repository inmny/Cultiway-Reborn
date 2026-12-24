using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>起脚的暗影向脚底收紧，落脚的冷紫亮面沿来向翻开，再随世界时间退去。</summary>
internal sealed class VoidStepDrawing : EffectInstance
{
    /// <summary>沿用每格像素数，给脚点贴近格边时的折片留出空间。</summary>
    private const int PixelsPerTile = 16, Size = 56;

    /// <summary>每张画布的圆心都对准对应的真实脚点。</summary>
    private static readonly Vector2 Foot = new(Size * .5f, Size * .5f);

    /// <summary>落脚后只保留这段短促余势。</summary>
    internal const float Tail = .36f;

    /// <summary>冷紫暗缘、背面、主体、亮面和落脚时短亮的芯。</summary>
    private const string Shadow = "#28213F", Fold = "#51417D", Violet = "#8167C8",
        Pale = "#B5A7F7", Glint = "#ECE4FF";

    /// <summary>画层父节点、起脚暗面及成功落脚后的脚下和脚前画层。</summary>
    private readonly Transform root;
    private readonly PixelWorldCanvas departure;
    private PixelWorldCanvas arrival, lip;

    /// <summary>沿施放来向和两侧取画布上的像素。</summary>
    private readonly Vector2 direction, side;

    /// <summary>用于为落脚折片挑选可重复的碎屑方向。</summary>
    private readonly int seed;

    /// <summary>最初落脚的世界时点、余势已过秒数及上一次画到的时点。</summary>
    private double landedAt;
    private float age, drawnAt;

    /// <summary>把起点画层放到施术者真正站立的脚点上。</summary>
    /// <param name="root">当前世界的专属招式节点。</param>
    /// <param name="origin">开招时的真实脚点。</param>
    /// <param name="forward">从起脚指向预定落点的平面方向。</param>
    /// <param name="seed">本次施放的稳定种子。</param>
    internal VoidStepDrawing(Transform root, Vector2 origin, Vector2 forward, int seed)
    {
        this.root = root;
        this.seed = seed;
        direction = new Vector2(forward.x, -forward.y);
        side = new Vector2(-direction.y, direction.x);
        departure = new PixelWorldCanvas(root, "虚步 · 起脚收影", RenderSortingLayerNames.Objects_4,
            -108, Size, Size, PixelsPerTile);
        departure.Place(origin, false);
    }

    /// <summary>实际落脚后才建立短亮面，并直接画第一拍。</summary>
    /// <param name="point">换位后回读到的原人物脚点。</param>
    /// <param name="now">真实落脚的世界时间。</param>
    internal void Arrive(Vector2 point, double now)
    {
        landedAt = now;
        arrival = new PixelWorldCanvas(root, "虚步 · 落脚折片", RenderSortingLayerNames.Objects_4,
            -62, Size, Size, PixelsPerTile);
        lip = new PixelWorldCanvas(root, "虚步 · 脚前亮面", RenderSortingLayerNames.EffectsTop_5,
            1, Size, Size, PixelsPerTile);
        arrival.Place(point, false);
        lip.Place(point, false);
        DrawOrigin(1f, 0f);
        DrawArrival(0f);
    }

    /// <summary>暗面先收向脚底，离点时向后翻成短厚影片，再沿原处收细。</summary>
    /// <param name="load">收身的比例。</param>
    /// <param name="fade">已经消退的比例。</param>
    internal void DrawOrigin(float load, float fade)
    {
        departure.Clear();
        float squeeze = Mathf.SmoothStep(0f, 1f, load);
        float release = arrival == null ? 0f : 1f;
        float trail = Mathf.Clamp01(fade / .76f);
        float reach = Mathf.Lerp(10.2f, 6.8f, squeeze) + release * 1.8f + 2.2f * trail;
        float width = (1f + .16f * release) * (1f - .68f * trail);
        float opacity = Mathf.Lerp(.64f, .94f, squeeze) * (1f - trail);
        Vector2 Edge(float along, float across) => At(along, across * width);

        departure.Disc(Foot, 5.5f - 2.5f * trail, 3.2f - trail, Shadow, opacity * .66f);
        departure.Poly(Shadow, opacity, Edge(-reach, -1.7f), Edge(-reach + 2f, -3.2f),
            Edge(-2.3f, -3.7f), Edge(.6f, -2.3f), Edge(3.5f, .4f), Edge(1.8f, 2.9f),
            Edge(-2.1f, 4.1f), Edge(-reach + 1.5f, 2.7f), Edge(-reach + 3f, .7f));
        departure.Poly(Fold, opacity, Edge(-reach + .7f, -1.8f), Edge(-3.6f, -2.7f),
            Edge(-.5f, -1.9f), Edge(2.2f, .3f), Edge(-.8f, .5f), Edge(-3.7f, 2.2f),
            Edge(-reach + 2.7f, 2.3f), Edge(-reach + 4.1f, -.1f));
        departure.Poly(Violet, opacity * (.42f + .19f * squeeze), Edge(-reach + 1.4f, -1.8f),
            Edge(-3.3f, -2.1f), Edge(.5f, -.6f), Edge(-2.5f, -.3f));
        DrawSeam(departure, false, .42f + .58f * squeeze, trail);
        departure.Publish();
    }

    /// <summary>先压亮脚下的厚折面，再沿来向收掉后缘，让短碎片错开退去。</summary>
    /// <param name="progress">从真实落脚到余势结束的比例。</param>
    private void DrawArrival(float progress)
    {
        arrival.Clear();
        lip.Clear();
        DrawSeam(arrival, true, 1f, progress);
        if (progress < .68f)
        {
            float close = progress / .68f;
            float sweep = PixelMotion.EaseOut(close);
            float heel = -9.5f + 6f * sweep;
            float tip = 8f + 2.5f * sweep;
            float width = 1f - .74f * close;
            float opacity = 1f - .68f * close;
            Vector2 Edge(float along, float across) => At(along, across * width);

            arrival.Disc(Foot, 6.4f - 2.4f * sweep, 4.2f * width, Shadow, opacity * .72f);
            arrival.Poly(Shadow, opacity, Edge(heel, -1.3f), Edge(heel + 2f, -4.3f),
                Edge(0f, -5.2f), Edge(4.2f, -4.8f), Edge(tip, -1.7f), Edge(tip - 2f, .2f),
                Edge(tip + 1f, 1.5f), Edge(4.2f, 4.8f), Edge(-.8f, 5.5f), Edge(heel + 2f, 3.2f),
                Edge(heel + 3.2f, 1.2f));
            arrival.Poly(Fold, opacity, Edge(heel + 1.7f, -1.7f), Edge(-2f, -3.9f),
                Edge(4.1f, -3.9f), Edge(tip - .8f, -1.7f), Edge(4.8f, .4f),
                Edge(tip - .1f, 1.7f), Edge(3.6f, 4.1f), Edge(-.9f, 4.4f), Edge(heel + 3.4f, 2.6f));
            arrival.Poly(Violet, opacity, Edge(heel + 2.7f, -1.5f), Edge(-1.4f, -3.3f),
                Edge(3.4f, -2.9f), Edge(tip - 1.6f, -1.6f), Edge(3.6f, -.4f),
                Edge(tip - 1.3f, 1.7f), Edge(3.2f, 3.7f), Edge(-1.7f, 3.4f), Edge(-.4f, .9f));
            DrawLip(close, sweep, opacity);
        }

        for (int index = 0; index < 3; index++)
        {
            float drift = (progress - .16f - .12f * index) / (.74f - .08f * index);
            if (drift < 0f || drift >= 1f) continue;
            float spread = PixelMotion.EaseOut(drift);
            float along = 3.3f - 2.6f * index + (7f + 2f * PixelMotion.Noise(seed, index)) * spread;
            float across = (index == 1 ? -1f : 1f) * (3.8f + .7f * index + 1.5f * spread);
            float length = 2.7f - 1.6f * drift;
            arrival.Poly(drift < .36f ? Pale : Violet, 1f - drift,
                At(along - length, across), At(along, across - .65f),
                At(along + .7f, across + .3f), At(along - length * .5f, across + 1f));
        }
        arrival.Publish();
        lip.Publish();
    }

    /// <summary>暗缝在起点向内合，亮缝在落点向外翻，人物身前只留脚下的折片。</summary>
    /// <param name="canvas">对应实际脚点的后层画布。</param>
    /// <param name="opening">是否为已经抵达的一侧。</param>
    /// <param name="load">收身时竖起的幅度。</param>
    /// <param name="fade">该处收影的进度。</param>
    private void DrawSeam(PixelWorldCanvas canvas, bool opening, float load, float fade)
    {
        if (fade >= 1f) return;
        float sideSign = (direction.x < 0f ? -1f : 1f) * (opening ? 1f : -1f);
        float close = Mathf.SmoothStep(0f, 1f, fade);
        float lift = load * (1f - close * .65f);
        float width = load * (opening ? 1f + .28f * Mathf.Sin(fade * Mathf.PI) : .86f) * (1f - close);
        float ink = 1f - close;
        Vector2 Edge(float x, float y) => Foot + new Vector2(sideSign * (x * width + y * .16f * lift), -y * lift);
        canvas.Poly(Shadow, ink, Edge(-5f, 0f), Edge(3f, 5f), Edge(6f, 14f), Edge(1f, 23f),
            Edge(9f, 16f), Edge(11f, 9f), Edge(6f, 2f), Edge(0f, -2f));
        canvas.Poly(Violet, ink, Edge(-3f, 0f), Edge(5f, 6f), Edge(7f, 14f), Edge(3f, 20f),
            Edge(9f, 14f), Edge(9f, 9f), Edge(5f, 3f));
        canvas.Poly(opening ? Glint : Pale, ink, Edge(1f, 2f), Edge(6f, 7f), Edge(7f, 15f),
            Edge(8.5f, 10f), Edge(6f, 5f));
        canvas.Poly(Fold, ink, Edge(-7f, 2f), Edge(-10f, 8f), Edge(-6f, 17f),
            Edge(-7f, 9f), Edge(-3f, 4f));
        canvas.Bar(Edge(-8f, 7f), Edge(-7.4f, 12f), .72f, Pale, ink);
    }

    /// <summary>脚前只露出折片的近面，亮芯贴住脚底，较薄的尖端顺着来向压低。</summary>
    /// <param name="close">折面已收束的比例。</param>
    /// <param name="sweep">尖端顺着来向展开的比例。</param>
    /// <param name="opacity">当前画面的不透明度。</param>
    private void DrawLip(float close, float sweep, float opacity)
    {
        float lean = direction.x * (1.2f + 2.4f * sweep);
        float depth = 1f - .82f * close;
        Vector2 Near(float x, float y) => Foot + new Vector2(x + lean * y * .2f, .6f + y * depth);

        lip.Poly(Shadow, opacity, Near(-7.4f, 1.2f), Near(-3.8f, .25f), Near(1.4f, 0f),
            Near(6.8f, .7f), Near(7.7f, 2.9f), Near(4.1f, 5.6f), Near(-.9f, 6.2f),
            Near(-5.6f, 4.4f));
        lip.Poly(Violet, opacity, Near(-6.2f, 1.4f), Near(-2.9f, .7f), Near(1.5f, .4f),
            Near(6.4f, 1.2f), Near(6.7f, 2.8f), Near(2.8f, 4.7f), Near(-2.6f, 4.8f),
            Near(-5.2f, 3.7f));
        lip.Poly(Pale, opacity, Near(-4.3f, 1.7f), Near(-.7f, .8f), Near(3.3f, .8f),
            Near(5.7f, 1.8f), Near(2.3f, 3.2f), Near(-1.8f, 3.6f));
        if (close < .66f)
            lip.Poly(Glint, 1f - close / .66f, Near(-2.5f, 1.6f), Near(.8f, .8f),
                Near(3.4f, 1.45f), Near(1.5f, 2.45f), Near(-1.6f, 2.6f));
    }

    /// <summary>从已经确认的落脚时刻推进，世界暂停时保留画面。</summary>
    /// <param name="time">共用特效时钟的世界时间。</param>
    public override void Update(double time) => age = Mathf.Max(0f, (float)(time - landedAt));

    /// <summary>余势到期后由共用特效入口回收两张画布。</summary>
    public override bool Completed => age >= Tail;

    /// <summary>重画两个真实脚点的独立像素画层。</summary>
    /// <param name="output">共用图元列表，本招使用原版独立画层。</param>
    public override void Draw(List<PixelDraw> output)
    {
        if (age == drawnAt) return;
        drawnAt = age;
        float progress = age / Tail;
        DrawOrigin(1f, progress);
        DrawArrival(progress);
    }

    /// <summary>失败、自然消散或换世界时释放已经创建的画层。</summary>
    public override void Dispose()
    {
        departure.Dispose();
        arrival?.Dispose();
        lip?.Dispose();
    }

    /// <summary>以实际脚点为圆心，沿来向和两侧放置折片的折角。</summary>
    /// <param name="along">沿来向的像素偏移。</param>
    /// <param name="across">向侧边的像素偏移。</param>
    private Vector2 At(float along, float across) => Foot + direction * along + side * across;
}
