using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>薄地面预告、冷蓝雷头和沿已走折线暗下的旧电共用真实路点。</summary>
internal sealed partial class BentVoltDrawing : IDisposable
{
    /// <summary>以原版人物为尺，整条路线与少量短叉可放在同一块画布。</summary>
    private const int Size = 88, Density = 12;

    /// <summary>巨相留出折脊向上翻起和向两边展开的画布空间。</summary>
    private readonly int size;
    private readonly SpellAppearance appearance;

    /// <summary>暗蓝外边、冷蓝实色、冰蓝内面与白色短芯。</summary>
    private const string Deep = "#182C57", Blue = "#3565D8", Ice = "#77C6FF", White = "#EFFBFF";

    /// <summary>贴地预告与高过人物脚部的雷光独立排层。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>两个画层各自使用的世界中心。</summary>
    private Vector2 centre;
    private Vector2 raisedCentre;

    /// <summary>创建本次原版施放所用的两个透明画层。</summary>
    /// <param name="root">当前世界的画层根。</param>
    /// <param name="appearance">本阵位的目标外观和生长时长。</param>
    internal BentVoltDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        size = appearance.Target > 1f ? 384 : Size;
        ground = new PixelWorldCanvas(root, "弯雷 · 折线预告", RenderSortingLayerNames.EffectsBack_3, 1, size, size, Density);
        air = new PixelWorldCanvas(root, "弯雷 · 电头和余线", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>开头先给出一条可读的暗折线，接着亮点向预告末端走，身前同时收紧冷光。</summary>
    /// <param name="path">出手后将沿用的折线。</param>
    /// <param name="limit">预告被真实挡面裁到的长度。</param>
    /// <param name="progress">蓄电经过的比例。</param>
    internal void Preview(BentVoltPath path, float limit, float progress)
    {
        Begin(path);
        float alpha = Mathf.Lerp(.48f, .86f, progress);
        if (appearance.Target > 1f)
            DrawGrandPreview(path, limit, progress);
        Ribbon(ground, path, 0f, limit, .94f, Deep, alpha);
        for (float mark = .12f; mark < limit; mark += .32f)
        {
            float light = .5f + .46f * Mathf.Clamp01(1f - Mathf.Abs(mark - limit * progress) * 1.33f);
            Ribbon(ground, path, mark, Mathf.Min(limit, mark + .18f), .48f, Ice, light * alpha);
        }
        Vector2 end = OnGround(path.At(limit));
        ground.Disc(end, 1.34f, .93f, Ice, alpha);
        Vector2 hand = OnAir(path.Knots[0]), axis = ToScreen(path.DirectionAt(0f)), side = new(-axis.y, axis.x);
        float gap = Mathf.Lerp(2.9f, .45f, progress);
        air.Bar(hand - 3.1f * axis + side * gap, hand, 1f, Blue, alpha);
        air.Bar(hand - 1.8f * axis - side * gap, hand, .62f, Ice, alpha);
        Head(hand, axis, .44f + progress * .32f, alpha);
        Publish();
    }

    /// <summary>两三步内的实色折棱逐段降亮，白芯与短叉随唯一的头走。</summary>
    /// <param name="path">实际飞行的折线。</param>
    /// <param name="distance">电头已沿路走过的距离。</param>
    /// <param name="age">离手后经过的世界秒数。</param>
    internal void Travel(BentVoltPath path, float distance, float age)
    {
        Begin(path);
        if (appearance.Target > 1f)
            DrawGrandWake(path, distance, age, 0f);
        Wake(path, distance, 1f, 1f);
        Vector2 head = OnAir(path.At(distance)), axis = ToScreen(path.DirectionAt(distance));
        float stretch = .88f + .12f * Mathf.Sin(age * 49f);
        if (distance > .25f)
        {
            Vector2 side = new(-axis.y, axis.x);
            Fork(OnAir(path.At(distance - .24f)), axis, side, 1f + stretch, .84f);
            if (distance > .44f)
                Fork(OnAir(path.At(distance - .41f)), axis, -side, 1.4f + (1f - stretch) * 2f, .60f);
        }
        Head(head, axis, stretch, 1f);
        Publish();
    }

    /// <summary>旧折线沿原路退暗，触点只向来侧收光，空走末端直接熄灭。</summary>
    /// <param name="path">已经走过的路线。</param>
    /// <param name="distance">停止时电头在路上的位置。</param>
    /// <param name="point">真正接触的表面位置或空走末端。</param>
    /// <param name="direction">停住前的飞行朝向。</param>
    /// <param name="flightAge">实际行进了多少世界秒。</param>
    /// <param name="age">停止后经过的世界时间。</param>
    /// <param name="ending">敌人、挡面或空收。</param>
    internal void Finish(BentVoltPath path, float distance, Vector3 point, Vector2 direction, float flightAge, float age,
        BentVoltCast.Ending ending)
    {
        Begin(path);
        float trace = 1f - Mathf.SmoothStep(0f, 1f, age / .24f);
        float flash = 1f - Mathf.SmoothStep(0f, 1f, age / .125f);
        if (appearance.Target > 1f)
        {
            DrawGrandWake(path, distance, flightAge, age);
            DrawGrandStop(point, direction, age, ending);
        }
        Wake(path, distance, trace * .72f, flash * .62f);
        if (flash > 0f)
        {
            Vector2 incoming = ToScreen(direction);
            Vector2 hit = OnAir(point);
            if (ending == BentVoltCast.Ending.Empty)
                Head(hit, incoming, .54f * flash, .75f * flash);
            else
            {
                Vector2 head = OnAir(path.At(distance));
                Vector2 toward = (hit - head).normalized;
                if (toward == Vector2.zero) toward = incoming;
                Vector2 across = new(-toward.y, toward.x);
                air.Poly(Blue, flash, hit, head + across * 1.75f * flash - toward * 1.8f,
                    head - toward * 4f * flash, head - across * 1.5f * flash - toward * 1.5f);
                air.Poly(age < .05f ? White : Ice, flash, hit,
                    hit - toward * 3.1f * flash + across * .78f, hit - toward * 3.9f * flash - across * .48f);
                Vector2 root = hit - toward * 1.6f;
                Fork(root, toward, across, 2.3f * flash, flash * .90f);
                if (ending == BentVoltCast.Ending.Enemy)
                    Fork(root, toward, -across, 2.9f * flash, flash);
            }
        }
        Publish();
    }

    /// <summary>用带缺口的宽电头托住短白芯，尖端落在当前实际位置。</summary>
    /// <param name="tip">当前实际电头位置。</param>
    /// <param name="axis">当前折线的来向。</param>
    /// <param name="scale">头部当前的伸缩。</param>
    /// <param name="alpha">这一拍的亮度。</param>
    private void Head(Vector2 tip, Vector2 axis, float scale, float alpha)
    {
        Vector2 along = axis * scale, side = new Vector2(-axis.y, axis.x) * scale;
        air.Poly(Deep, alpha, tip, tip - 2f * along + 2.45f * side, tip - 5.7f * along + 1.65f * side,
            tip - 4.3f * along + .4f * side, tip - 7.4f * along - .43f * side, tip - 3.3f * along - 2.35f * side);
        air.Poly(Blue, alpha, tip, tip - 2.25f * along + 1.8f * side, tip - 5.5f * along + .65f * side,
            tip - 6.3f * along - .48f * side, tip - 3.05f * along - 1.63f * side);
        air.Poly(Ice, alpha, tip, tip - 2.45f * along + 1.23f * side, tip - 4.55f * along - .35f * side,
            tip - 2.72f * along - 1.02f * side);
        air.Poly(White, alpha, tip, tip - 2.22f * along + .67f * side, tip - 3.2f * along - .25f * side,
            tip - 1.56f * along - .46f * side);
    }

    /// <summary>短叉从贴近前端的真路线分出，始终向后倾。</summary>
    /// <param name="root">分叉接在电头后方的位置。</param>
    /// <param name="axis">电头当前推进方向。</param>
    /// <param name="side">叉尖偏向的一侧。</param>
    /// <param name="length">这一拍的侧向伸展。</param>
    /// <param name="alpha">这支的可见亮度。</param>
    private void Fork(Vector2 root, Vector2 axis, Vector2 side, float length, float alpha)
    {
        Vector2 elbow = root - axis * 1.55f + side * length;
        air.Bar(root, elbow, .65f, Ice, alpha);
        air.Bar(elbow, elbow - axis * 2.13f + side * .72f, .48f, Blue, alpha);
    }

    /// <summary>旧段留在原有折线，三个亮度分界随电头向前移。</summary>
    /// <param name="path">本次真实路线。</param>
    /// <param name="head">已走到的沿路距离。</param>
    /// <param name="trace">旧电当前剩余的亮度。</param>
    /// <param name="light">靠近头部的局部光强。</param>
    private void Wake(BentVoltPath path, float head, float trace, float light)
    {
        float old = Mathf.Max(0f, head - 3.9f);
        float mid = Mathf.Max(0f, head - 2.45f);
        float bright = Mathf.Max(0f, head - .93f);
        Ribbon(air, path, old, mid, .66f, Blue, trace * .41f);
        Ribbon(air, path, mid, bright, 1.35f, Deep, trace);
        Ribbon(air, path, mid, bright, .84f, Blue, trace * .85f);
        Ribbon(air, path, bright, head, 1.73f, Deep, trace);
        Ribbon(air, path, bright, head, 1.16f, Blue, trace);
        Ribbon(air, path, Mathf.Max(0f, head - .77f), head, .66f, Ice, light);
    }

    /// <summary>分段画出一截真实路线，折点连缀处不横切到另一边。</summary>
    /// <param name="canvas">地面或人物上方的画布。</param>
    /// <param name="path">共用折线。</param>
    /// <param name="from">本层线段的起始距离。</param>
    /// <param name="to">本层线段的结束距离。</param>
    /// <param name="width">线条半宽，单位为像素。</param>
    /// <param name="color">该层颜色。</param>
    /// <param name="alpha">该层透明度。</param>
    private void Ribbon(PixelWorldCanvas canvas, BentVoltPath path, float from, float to, float width, string color, float alpha)
    {
        if (to <= from || alpha <= 0f) return;
        bool onGround = canvas == ground;
        for (int leg = 0; leg < BentVoltPath.LegCount; leg++)
        {
            float start = Mathf.Max(from, path.Marks[leg]), end = Mathf.Min(to, path.Marks[leg + 1]);
            if (end <= start) continue;
            Vector3 first = path.At(start), last = path.At(end);
            Vector2 startPixel = onGround ? OnGround(first) : OnAir(first);
            canvas.Bar(startPixel, onGround ? OnGround(last) : OnAir(last), width, color, alpha);
            if (start > from) canvas.Disc(startPixel, width, width, color, alpha);
        }
    }

    /// <summary>画布固定在路线中央，区分投影到地面与按原版体高上移的像素。</summary>
    /// <param name="path">此次预告和飞行共用的路线。</param>
    private void Begin(BentVoltPath path)
    {
        Vector3 middle = (path.Knots[0] + path.Knots[BentVoltPath.LegCount]) * .5f;
        centre = middle;
        raisedCentre = new Vector2(middle.x, middle.y + middle.z);
        ground.Place(centre, false);
        air.Place(raisedCentre, false);
        ground.Clear();
        air.Clear();
    }

    /// <summary>从原版地图方向换为画布从上到下的方向。</summary>
    /// <param name="direction">地图上的方向。</param>
    private static Vector2 ToScreen(Vector2 direction) => new(direction.x, -direction.y);

    /// <summary>取地图地面像素。</summary>
    /// <param name="point">实际地图位置。</param>
    private Vector2 OnGround(Vector3 point) =>
        Vector2.one * (size * .5f) + ToScreen((Vector2)point - centre) * Density;

    /// <summary>取原版人物高度投影后的像素。</summary>
    /// <param name="point">实际地图位置和离地高度。</param>
    private Vector2 OnAir(Vector3 point) =>
        Vector2.one * (size * .5f) + ToScreen(new Vector2(point.x, point.y + point.z) - raisedCentre) * Density;

    /// <summary>把两块透明画布交给原版相机。</summary>
    private void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>施放退出时归还两层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
