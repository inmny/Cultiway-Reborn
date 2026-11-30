using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先画冷暗的折线，折返时只给沿线退回的一小截镶上实色亮锋。</summary>
internal sealed class ReturnCurrentDrawing : IDisposable
{
    /// <summary>画布边长、每格像素数和固定折点间距。</summary>
    private const int Size = 80, GrandSize = 196;
    private const float Density = 10f, Pitch = .34f;

    /// <summary>暗外弧、暗前迹、回锋中层、亮蓝、乳白和触点暖色。</summary>
    private const string Ink = "#151d47", Trace = "#394d93", Tip = "#5979ae", Cobalt = "#3968d7",
        Azure = "#78c9ff", Milk = "#f8f4db", Amber = "#ffc37f";

    /// <summary>只覆盖这条固定短线的原版画层，以及实际挡格检查。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly Func<Vector2, bool> open;

    /// <summary>画布中心、路线起点、画布内沿线和横向的单位方向。</summary>
    private Vector2 centre, start, axis, side;

    /// <summary>这条短线的投影高度及每个折点的固定图案编号。</summary>
    private float height;
    private readonly int seed;

    /// <summary>巨相的成长设置和实际使用的画布边长。</summary>
    private readonly SpellAppearance appearance;
    private readonly int canvasSize;

    /// <summary>只在出手时摆放画布，后续所有阶段在原地重画。</summary>
    /// <param name="root">共用施放画层。</param>
    /// <param name="origin">出手时锁定的实际起点与高度。</param>
    /// <param name="direction">地面上朝向点选的方向。</param>
    /// <param name="length">点选的原始距离。</param>
    /// <param name="seed">这次施放的图案编号。</param>
    /// <param name="open">像素落在原版墙格内时用来裁剪。</param>
    /// <param name="appearance">巨相的目标幅面与成长节拍。</param>
    internal ReturnCurrentDrawing(Transform root, Vector3 origin, Vector2 direction, float length, int seed,
        Func<Vector2, bool> open, SpellAppearance appearance)
    {
        this.seed = seed;
        this.open = open;
        this.appearance = appearance;
        canvasSize = appearance.Target > 1f ? GrandSize : Size;
        canvas = new PixelWorldCanvas(root, "回电 · 暗线与回锋", RenderSortingLayerNames.EffectsTop_5, 1,
            canvasSize, canvasSize, Density);
        Place(origin, direction, length);
    }

    internal void Place(Vector3 origin, Vector2 direction, float length)
    {
        height = origin.z;
        centre = (Vector2)origin + direction * (length * .5f) +
            Vector2.up * (height + (canvasSize == GrandSize ? 2.5f : 0f));
        start = Screen(origin);
        axis = new Vector2(direction.x, -direction.y);
        side = new Vector2(-axis.y, axis.x);
        canvas.Place(centre, false);
    }

    /// <summary>暗线随出程延伸。回程则逐段擦掉留线，只剩回锋和贴在它身后的短尾。</summary>
    /// <param name="front">这一帧真实前沿离起点的距离。</param>
    /// <param name="end">折返时确定的实际最远距离。</param>
    /// <param name="returning">回锋是否已经从实际终点出发。</param>
    /// <param name="age">当前施放世界时间，用来错开短枝收光。</param>
    /// <param name="sparkAge">从擦地算起的世界秒数，负值表示没有擦地。</param>
    internal void Show(float front, float end, bool returning, float age, float sparkAge = -1f)
    {
        canvas.Clear();
        if (canvasSize == GrandSize)
            DrawGrand(front, end, returning, age);
        Wire(0f, front, front, 1.25f, 1.05f, Ink);
        Wire(0f, front, front, .58f, .55f, Trace);
        Vector2 tip = At(front, front);
        if (returning)
        {
            float tail = Mathf.Min(end, front + 1.32f);
            float shoulder = Mathf.Min(tail, front + .79f);
            Wire(front, tail, front, 2.35f, .72f, Ink);
            Wire(front, tail, front, 1.68f, .49f, Cobalt);
            Wire(front, shoulder, front, 1.23f, .55f, Azure);
            Wire(front, Mathf.Min(shoulder, front + .49f), front, .70f, .52f, Milk);
            canvas.Disc(tip, 1.75f, 1.63f, Ink, 1f);
            canvas.Disc(tip, 1.22f, 1.11f, Azure, 1f);
            canvas.Disc(tip, .78f, .72f, Milk, 1f);

            if (tail - front > .46f)
            {
                float joint = front + .39f;
                float flick = Mathf.Sin(age * 39f + seed) * .48f;
                Vector2 fork = At(joint, front);
                float swing = Bend(joint) < 0f ? -1f : 1f;
                Vector2 elbow = At(Mathf.Min(joint + .19f, tail), front) + side * (2.9f * swing);
                Vector2 spur = At(Mathf.Min(joint + .39f, tail), front) + side * ((3.2f + flick) * swing);
                canvas.Bar(fork, elbow, .94f, Ink);
                canvas.Bar(elbow, spur, .75f, Ink);
                canvas.Bar(fork, elbow, .58f, Azure);
                canvas.Bar(elbow, spur, .49f, Cobalt);
            }
        }
        else
        {
            Wire(Mathf.Max(0f, front - .31f), front, front, .52f, .72f, Tip);
            canvas.Disc(tip, 1.25f, 1.12f, Ink, 1f);
            canvas.Disc(tip, .78f, .71f, Tip, 1f);
        }
        if (sparkAge is >= 0f and < .17f)
        {
            float fade = 1f - sparkAge / .17f;
            Vector2 ground = start + axis * (end * Density) + Vector2.up * (height * Density);
            canvas.Bar(ground, ground + side * 2.4f - axis * 1.1f, .56f, Amber, fade);
            canvas.Bar(ground, ground - side * 2.1f - axis * 1.3f, .54f, Azure, fade);
            canvas.Disc(ground, .74f, .63f, Milk, fade);
        }
        PublishOpenPixels();
    }

    /// <summary>地表伏枝逐节送出，折返后从回锋长起树状高叉，沿真实路线向内收拢。</summary>
    /// <param name="front">当前锋尖在地面的真实沿线距离。</param>
    /// <param name="end">实际折返点所处的沿线距离。</param>
    /// <param name="returning">暗线是否已经翻成回锋。</param>
    /// <param name="age">离开术者后的世界时间。</param>
    private void DrawGrand(float front, float end, bool returning, float age)
    {
        float growth = Mathf.Min(appearance.At(age, appearance.Seconds), 4.6f);
        const float jointGap = .62f;
        for (int joint = 1; joint * jointGap < front; joint++)
        {
            float along = joint * jointGap;
            float spread = Mathf.Clamp01((front - along) * 2.5f) * growth;
            Vector2 foot = start + axis * (along * Density) + Vector2.up * (height * Density);
            float twist = joint % 2 == 0 ? -1f : 1f;
            Vector2 split = foot + side * (twist * spread * 2.2f) - axis * 2f;
            Vector2 heel = split + side * (twist * spread * 1.7f) - axis * 3f;
            canvas.Bar(foot, split, 1.7f, Ink, .86f);
            canvas.Bar(split, heel, 1.2f, Ink, .86f);
            canvas.Bar(foot, split, .77f, Trace);
            canvas.Bar(split, heel, .55f, Trace);
        }

        // 去程前锋很低。折返后，升高的叉脊只跟随真正扫过的回锋及短尾。
        Vector2 tip = At(front, front);
        float rise = Mathf.Clamp01(front * 1.6f) * growth;
        if (returning)
            rise = Mathf.Clamp01((end - front) * 4.5f + .56f) * growth;
        Vector2 knee = tip + axis * (returning ? 3f : -2f) - Vector2.up * (rise * (returning ? 5f : 1.2f));
        Vector2 crown = knee + axis * 4f - Vector2.up * (rise * (returning ? 6.1f : 1.5f));
        Vector2 fork = knee - axis * (rise * 3.4f) - Vector2.up * (rise * 3.2f);
        float width = 1.6f + rise * .95f;
        canvas.Bar(tip, knee, width + 1.4f, Ink);
        canvas.Bar(knee, crown, width, Ink);
        canvas.Bar(knee, fork, width * .72f, Ink);
        canvas.Bar(tip, knee, width, returning ? Cobalt : Trace);
        canvas.Bar(knee, crown, width * .66f, returning ? Azure : Trace);
        canvas.Bar(knee, fork, width * .42f, returning ? Cobalt : Trace);
        if (!returning) return;

        Vector2 lowerFork = Vector2.Lerp(tip, knee, .58f) + side * (rise * 3.7f) + axis * 4f;
        canvas.Bar(Vector2.Lerp(tip, knee, .58f), lowerFork, 1.8f, Cobalt);
        canvas.Bar(tip, knee, width * .4f, Milk);
        canvas.Bar(knee, Vector2.Lerp(knee, crown, .6f), width * .29f, Milk);
    }

    /// <summary>电丝当即消失，只在实际停点甩出两小截断光。</summary>
    /// <param name="point">回锋真实碰到的位置和高度。</param>
    /// <param name="progress">局部退光经过的比例。</param>
    /// <param name="hit">确实碰到了接地敌人。</param>
    internal void Finish(Vector3 point, float progress, bool hit)
    {
        canvas.Clear();
        float age = Mathf.Clamp01(progress);
        float fade = 1f - Mathf.SmoothStep(0f, 1f, age);
        Vector2 at = Screen(point);
        if (fade > 0f)
        {
            if (canvasSize == GrandSize)
            {
                float scatter = 9f + age * 18f;
                for (int branch = -2; branch <= 2; branch++)
                {
                    Vector2 knot = at + axis * (scatter * .42f) + side * (scatter * branch * .27f);
                    float fall = Mathf.Lerp(3.8f, .45f, age);
                    Vector2 tail = knot - Vector2.up * (scatter * (fall - Mathf.Abs(branch) * fall * .2f));
                    canvas.Bar(Vector2.Lerp(at, knot, age), knot, 2.2f * fade, Ink, fade);
                    canvas.Bar(knot, tail, 2.5f * fade, Ink, fade);
                    canvas.Bar(knot, tail, 1.36f * fade, Azure, fade);
                }
            }
            float spread = 1.6f + age * 2.4f;
            Vector2 upper = at + axis * (spread * .78f) + side * spread;
            Vector2 lower = at + axis * (spread * 1.45f) - side * (spread * .72f);
            canvas.Bar(Vector2.Lerp(at, upper, age * .66f), upper, .79f, Cobalt, fade);
            canvas.Bar(Vector2.Lerp(at, lower, age * .77f), lower, .65f, Azure, fade);
            if (age < .42f)
            {
                canvas.Disc(at, 1.6f, 1.48f, Ink, fade);
                canvas.Disc(at, 1.16f, 1.04f, Azure, fade);
                canvas.Disc(at, .8f, .74f, hit ? Milk : Azure, fade);
                if (hit)
                    canvas.Bar(at, at - axis * 1.65f + side * .75f, .63f, Amber, 1f - age / .42f);
            }
        }
        PublishOpenPixels();
    }

    /// <summary>在固定折点之间一段一段铺色，通过局部宽窄保住硬边和折角。</summary>
    /// <param name="from">这一层开始的沿线距离。</param>
    /// <param name="to">这一层结束的沿线距离。</param>
    /// <param name="front">实际前沿点，折线在这里接回实际中心。</param>
    /// <param name="wide">起头的半宽像素。</param>
    /// <param name="narrow">尾端的半宽像素。</param>
    /// <param name="color">当前材料颜色。</param>
    private void Wire(float from, float to, float front, float wide, float narrow, string color)
    {
        if (to - from < .002f) return;
        Vector2 last = At(from, front);
        int knot = Mathf.FloorToInt(from / Pitch) + 1;
        while (true)
        {
            float along = Mathf.Min(knot * Pitch, to);
            Vector2 pixel = At(along, front);
            float width = Mathf.Lerp(wide, narrow, Mathf.InverseLerp(from, to, along));
            canvas.Bar(last, pixel, width, color);
            canvas.Disc(pixel, width, width, color, 1f);
            if (along >= to) break;
            last = pixel;
            knot++;
        }
    }

    /// <summary>实际前沿贴住判定中心，其后的折点留在同一条原位路线上。</summary>
    /// <param name="along">要绘制的路线位置。</param>
    /// <param name="front">这一帧的真实前沿。</param>
    private Vector2 At(float along, float front) =>
        start + axis * (along * Density) + side * (Bend(along) * Mathf.Clamp01(Mathf.Abs(along - front) / .24f));

    /// <summary>相邻折点一强一弱，构成急折和短直线交替的像素形状。</summary>
    /// <param name="along">离固定起点的距离。</param>
    private float Bend(float along)
    {
        float step = along / Pitch;
        int knot = Mathf.FloorToInt(step);
        return Mathf.Lerp(Knot(knot), Knot(knot + 1), step - knot);
    }

    /// <summary>从本次图案编号取固定横向折点。</summary>
    /// <param name="knot">从施术者脚边开始的折点序号。</param>
    private float Knot(int knot) =>
        knot == 0 ? 0f : (knot % 2 == 0 ? -1f : 1f) * (.58f + PixelMotion.Noise(seed, knot) * 1.52f);

    /// <summary>用实际离地高度映射到俯视像素。</summary>
    /// <param name="point">地图位置及离地高度。</param>
    private Vector2 Screen(Vector3 point) =>
        new(canvasSize * .5f + (point.x - centre.x) * Density,
            canvasSize * .5f - (point.y + point.z - centre.y) * Density);

    /// <summary>从画布去掉压在真实墙格上的像素，原版地形保持原样。</summary>
    private void PublishOpenPixels()
    {
        canvas.CutTiles(centre - Vector2.up * height, open);
        canvas.Publish();
    }

    /// <summary>释放本次施放的原版像素画层。</summary>
    public void Dispose() => canvas.Dispose();
}
