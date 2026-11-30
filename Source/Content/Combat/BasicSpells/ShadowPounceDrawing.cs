using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用几片贴地的深色薄影表现拉伸、折面合拢和原路回落。</summary>
internal sealed class ShadowPounceDrawing : IDisposable
{
    /// <summary>每地块像素数。</summary>
    private const int Density = 10;

    /// <summary>实色暗边、暗面、翻起的本色、反光面与合拢瞬间的亮唇。</summary>
    private const string Edge = "#171326", Shade = "#2e2347", Face = "#594279",
        Rim = "#9378b3", Flash = "#d7bde9";

    /// <summary>画布中心对应选定的地面点，绘图纵坐标向下。</summary>
    private readonly Vector2 foot;

    /// <summary>实际作用半径换算成像素，以及宽影片额外翻起的高度。</summary>
    private readonly float span, extraLift;

    /// <summary>四片薄影的方向、宽窄、长度和折边朝向。短片和宽片交错散开。</summary>
    private static readonly (float Angle, float Width, float Reach, float Bend)[] Shapes =
        [(-2.92f, 1.09f, .91f, -1f), (-1.49f, .73f, .76f, 1f), (.29f, 1.25f, .94f, 1f), (2.16f, .92f, .86f, -1f)];

    /// <summary>各片固定的方向和时差，回落沿各自来路错开一小拍。</summary>
    private readonly (Vector2 Axis, float Delay)[] sheets = new (Vector2, float)[Shapes.Length];

    /// <summary>地表和远侧在人物脚下，只有近侧翻起的末梢盖过脚边。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>为同一落点创建整像素画层。</summary>
    /// <param name="parent">本次施放所属的世界根。</param>
    /// <param name="centre">实际选定的地面坐标。</param>
    /// <param name="seed">本次施放固定的画法种子。</param>
    /// <param name="radius">本次作用范围的实际半径。</param>
    internal ShadowPounceDrawing(Transform parent, Vector2 centre, int seed, float radius)
    {
        span = radius * Density;
        extraLift = Max(0f, radius - ShadowPounceCast.Radius) * 3f;
        int side = 2 * CeilToInt(span + 6f + extraLift);
        foot = new Vector2(side * .5f, side * .5f);
        ground = new PixelWorldCanvas(parent, "蚀影 · 地表", RenderSortingLayerNames.Objects_4, -107,
            side, side, Density);
        front = new PixelWorldCanvas(parent, "蚀影 · 近侧影片", RenderSortingLayerNames.EffectsTop_5, 1,
            side, side, Density);
        Place(centre);

        for (int index = 0; index < sheets.Length; index++)
        {
            float angle = Shapes[index].Angle + Lerp(-.12f, .12f, PixelMotion.Noise(seed, index * 2));
            sheets[index] = (new Vector2(Cos(angle), Sin(angle)),
                Lerp(0f, .16f, PixelMotion.Noise(seed, index * 2 + 1)));
        }
    }

    internal void Place(Vector3 centre)
    {
        ground.Place(centre, false);
        front.Place((Vector2)centre + Vector2.up * centre.z, false);
    }

    /// <summary>先画原地的暗底与预警外缘，再画薄影的拉伸、翻面和收回。</summary>
    /// <param name="time">从受理起经过的世界秒数。</param>
    /// <param name="age">从实际合拢起经过的秒数，预警时为负。</param>
    internal void Draw(float time, float age)
    {
        ground.Clear();
        front.Clear();
        if (age >= ShadowPounceCast.FadeAfter)
        {
            ground.Publish();
            front.Publish();
            return;
        }

        float stretch = SmoothStep(0f, 1f, time / ShadowPounceCast.RiseAt);
        float close = age >= 0f ? 1f : InverseLerp(ShadowPounceCast.RiseAt, ShadowPounceCast.CloseAt, time);
        float fade = InverseLerp(ShadowPounceCast.PeelAfter, ShadowPounceCast.FadeAfter, age);
        float opacity = 1f - SmoothStep(0f, 1f, fade);
        float peak = age >= 0f ? 1f - InverseLerp(0f, .09f, age) : 0f;
        float flick = Sin(time * 23f) * .85f * (1f - stretch);

        ground.Poly(Edge, .82f * opacity, foot + new Vector2(-6f + flick, 1f),
            foot + new Vector2(-3f, -3f), foot + new Vector2(2f + flick, -3f),
            foot + new Vector2(6f, -1f), foot + new Vector2(4f - flick, 3f), foot + new Vector2(-2f, 4f));
        ground.Bar(foot + new Vector2(-3f + flick, -1f), foot + new Vector2(2f, -2f + flick),
            .58f, Face, opacity * (.58f - .32f * stretch));

        float warning = InverseLerp(.22f, .8f, stretch) * (1f - InverseLerp(0f, .13f, age));
        for (int index = 0; index < sheets.Length; index++)
        {
            var sheet = sheets[index];
            var shape = Shapes[index];
            Vector2 side = new Vector2(-sheet.Axis.y, sheet.Axis.x) * shape.Bend;
            if (warning > 0f)
                MarkEdge(sheet.Axis, side, warning, shape.Width);

            float fold = InverseLerp(sheet.Delay, 1f, close);
            float press = fold * fold;
            float peel = InverseLerp(ShadowPounceCast.PeelAfter + sheet.Delay * .5f, ShadowPounceCast.FadeAfter, age);
            float recoil = PixelMotion.EaseOut(InverseLerp(0f, .46f, peel));
            float sink = SmoothStep(0f, 1f, InverseLerp(.20f, 1f, peel));
            float outer = Lerp(.29f, .60f, stretch) + (shape.Reach - .60f) * PixelMotion.EaseOut(fold);
            outer = Lerp(outer, .13f, sink);
            float inner = Lerp(.07f, .18f, stretch);
            inner = Lerp(inner, -.11f, press);
            inner = Lerp(Lerp(inner, shape.Reach * .49f, recoil), .03f, sink);
            float width = Lerp(2f + stretch * .5f, 5.9f + extraLift * .45f, fold) * shape.Width;
            width *= Lerp(1f, .22f, peel);
            float lift = (Sin(fold * PI) * (5f + extraLift) + press * 1.55f) * (1f - recoil);
            float turn = SmoothStep(0f, 1f, InverseLerp(.30f, .90f, fold)) * (1f - recoil);
            float sway = (flick + Sin(time * 17f + index * 1.7f) * 1.25f) * (1f - press) + (2f - index) * recoil;
            DrawSheet(sheet.Axis, side, outer, inner, width, lift, turn, peak, sway, opacity);
        }

        ground.Publish();
        front.Publish();
    }

    /// <summary>在实际范围的外沿留下几处短暗缘，彼此间保留裸地。</summary>
    /// <param name="axis">指向本段外沿的方向。</param>
    /// <param name="side">沿外沿横向展开的方向。</param>
    /// <param name="opacity">预警外缘的可见程度。</param>
    /// <param name="width">本段宽窄的比例。</param>
    private void MarkEdge(Vector2 axis, Vector2 side, float opacity, float width)
    {
        Vector2 edge = foot + axis * (span - 1f);
        ground.Poly(Edge, opacity * .87f, edge - axis * 2f - side * 4f * width, edge - side * 1.8f,
            edge + side * 2f, edge - axis * 1.4f + side * 4f * width, edge - axis * 2.8f);
        ground.Bar(edge - axis + side * .3f, edge - axis * 1.2f + side * 2.8f, .63f, Rim, opacity * .67f);
    }

    /// <summary>先画脚下的拖影与根部，再画带折线的宽头。亮面从侧边连续翻到压合的内缘。</summary>
    /// <param name="axis">薄影向外拉出的方向。</param>
    /// <param name="side">薄影的横向。</param>
    /// <param name="outer">根部离中心的距离，占作用半径的比例。</param>
    /// <param name="inner">前缘离中心的距离，占作用半径的比例。</param>
    /// <param name="width">薄影最宽处的半宽，单位为像素。</param>
    /// <param name="lift">折面离地的投影高度，单位为像素。</param>
    /// <param name="turn">亮面由侧边翻向前缘的程度。</param>
    /// <param name="peak">只在实际合拢的一拍短促加亮。</param>
    /// <param name="sway">横向扯动的像素数。</param>
    /// <param name="opacity">散回地面后剩余的可见程度。</param>
    private void DrawSheet(Vector2 axis, Vector2 side, float outer, float inner, float width,
        float lift, float turn, float peak, float sway, float opacity)
    {
        Vector2 root = foot + axis * (outer * span);
        Vector2 tip = foot + axis * (inner * span) + side * sway;
        Vector2 raised = Vector2.down * lift;
        Vector2 heel = root - side * (width * .40f);
        Vector2 toe = root - axis * 1.6f + side * (width * .55f);
        Vector2 left = Vector2.Lerp(root, tip, .48f) - side * width;
        Vector2 right = Vector2.Lerp(root, tip, .62f) + side * (width * .88f);
        Vector2 lipLeft = tip + axis * 1.6f - side * (width * .58f);
        Vector2 lipRight = tip + axis * .85f + side * (width * .66f);
        Vector2 lip = tip - axis * .85f + side * (width * .19f);

        ground.Poly(Edge, .53f * opacity, heel, left, lipLeft, lip, lipRight, right, toe);
        left += raised * .39f;
        right += raised * .58f;
        Vector2 crease = Vector2.Lerp(left, right, .44f) - axis * .75f;
        ground.Poly(Edge, opacity, heel, left, right, toe);
        ground.Poly(Shade, opacity, heel - axis * .80f, left, crease, right);

        lipLeft += raised * .83f;
        lip += raised * .70f;
        lipRight += raised;
        PixelWorldCanvas layer = axis.y > .2f && lift > 1f ? front : ground;
        layer.Poly(Edge, opacity, left, lipLeft, lip, lipRight, right);
        layer.Poly(Shade, opacity, left, lipLeft, lip, crease);
        layer.Poly(Face, opacity, crease, lip, lipRight, Vector2.Lerp(right, lipRight, .34f));
        if (extraLift > 0f && lift > 4f)
        {
            Vector2 ridge = Vector2.Lerp(crease, lipRight, .55f);
            layer.Poly(Shade, opacity, crease, ridge, Vector2.Lerp(lip, lipRight, .7f));
            layer.Bar(ridge, Vector2.Lerp(lip, lipRight, .7f), .58f, Rim, opacity * .55f);
        }

        Vector2 glintStart = Vector2.Lerp(Vector2.Lerp(right, lipRight, .26f), lip, turn);
        Vector2 glintEnd = Vector2.Lerp(lipRight, lipLeft, turn * .80f);
        Vector2 glintIn = Vector2.Lerp(Vector2.Lerp(glintStart, glintEnd, .58f), crease, .39f);
        layer.Poly(Rim, opacity * Lerp(.50f, .91f, turn), glintStart, glintEnd, glintIn);
        if (peak > 0f)
            layer.Bar(Vector2.Lerp(lip, lipRight, .48f), Vector2.Lerp(lip, lipLeft, .56f), .60f, Flash, opacity * peak);
    }

    /// <summary>归还本次施放的两张临时画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
