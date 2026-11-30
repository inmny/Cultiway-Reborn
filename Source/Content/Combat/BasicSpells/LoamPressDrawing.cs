using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在一格画布内画两片翻泥、湿断面和贴地散开的砂尘。</summary>
internal sealed class LoamPressDrawing : IDisposable
{
    /// <summary>画布的边长与格心，单位为像素。</summary>
    private const int Size = 24;
    private const float Mid = Size * .5f;

    /// <summary>泥片的背光面、干硬顶皮、湿断面及少量碎砂。</summary>
    private const string Shadow = "#34231C", Crust = "#73452E", DryRidge = "#A36C40",
        DryFleck = "#C39560", Wet = "#613224", WetEdge = "#9E5940", WetCrease = "#3D251F",
        Sand = "#F7E898", SandShade = "#C9A56B", Dust = "#A7835E";

    /// <summary>摊平时左右泥片的宽度和近侧高度。</summary>
    private const float LeftWidth = 8.45f, RightWidth = 8.75f, LeftFace = 3.55f, RightFace = 3.7f;

    /// <summary>本次画布和碎粒的固定种子。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly int seed;

    /// <summary>在人物下方建立一格大小的透明画布。</summary>
    /// <param name="parent">当前施放的世界根节点。</param>
    /// <param name="centre">选中格子的中心。</param>
    /// <param name="seed">让每次施放的砂粒走不同的小轨迹。</param>
    internal LoamPressDrawing(Transform parent, Vector2 centre, int seed)
    {
        this.seed = seed;
        canvas = new PixelWorldCanvas(parent, "培土 · 合泥", RenderSortingLayerNames.Objects_4, -94, Size, Size, Size);
        canvas.Place(centre, false);
    }

    /// <summary>把两片原画土片放到编排的当前位置。</summary>
    internal void Place(Vector3 point, Vector3 size)
    {
        canvas.Place((Vector2)point + Vector2.up * point.z, false);
        canvas.SetWorldScale(size.x, size.y);
    }

    /// <summary>左片先拢起落定，右片稍后合缝。中断时由最后的实际形状原地退掉。</summary>
    /// <param name="time">形体最后推进过的世界秒数。</param>
    /// <param name="opacity">画层当前的可见程度。</param>
    internal void Approach(float time, float opacity = 1f)
    {
        canvas.Clear();
        Turn(-1, InverseLerp(0f, LoamPressCast.FirstLanding, time), opacity);
        Turn(1, InverseLerp(.09f, LoamPressCast.ContactTime, time), opacity);
        canvas.Publish();
    }

    /// <summary>照合缝结果画湿泥压扁和被挤出的干砂，最后露回原版地表。</summary>
    /// <param name="age">原版裸土确认后经过的世界秒数。</param>
    internal void Settle(float age)
    {
        canvas.Clear();
        float crush = PixelMotion.EaseOut(InverseLerp(0f, .095f, age));
        float vanish = SmoothStep(0f, 1f, InverseLerp(.10f, .33f, age));
        float cover = 1f - vanish;
        if (cover > 0f)
        {
            Slab(-1, -.3f, Lerp(LeftWidth, 4.5f, vanish), 0f, Lerp(LeftFace, 1.25f, crush), cover);
            Slab(1, -.3f, Lerp(RightWidth, 4.1f, vanish), 0f, Lerp(RightFace, 1.4f, crush), cover);
        }
        DrawSand(age);
        canvas.Publish();
    }

    /// <summary>泥片先抬外沿；过了立起的那一拍，合缝的速度迅速增加。</summary>
    /// <param name="side">泥片所在的一侧，左负右正。</param>
    /// <param name="progress">该块泥片从聚起到落地的进度。</param>
    /// <param name="opacity">空收时沿用的透明程度。</param>
    private void Turn(int side, float progress, float opacity)
    {
        if (progress <= 0f) return;
        float gather = SmoothStep(0f, 1f, InverseLerp(0f, .39f, progress));
        float fall = InverseLerp(.43f, 1f, progress);
        float weight = fall * fall;
        float angle = .98f * gather * (1f - weight);
        float gap = Lerp(5.4f, -.25f, Lerp(.12f, 1f, weight));
        Slab(side, gap, Lerp(3.2f, side < 0 ? LeftWidth : RightWidth, gather), angle,
            Lerp(.75f, side < 0 ? LeftFace : RightFace, gather), opacity * gather);
    }

    /// <summary>由泥片的实际角度投影出硬顶皮和近处湿断面，纹理跟着泥片一起转。</summary>
    /// <param name="side">泥片所在的一侧，左负右正。</param>
    /// <param name="gap">泥片内侧到中缝的像素距离。</param>
    /// <param name="width">摊平后的泥片宽度。</param>
    /// <param name="angle">泥片外沿的翻起角度。</param>
    /// <param name="thickness">露在近处的断面厚度。</param>
    /// <param name="alpha">泥片的可见程度。</param>
    private void Slab(int side, float gap, float width, float angle, float thickness, float alpha)
    {
        float flatWidth = width * Cos(angle);
        float liftedEdge = width * Sin(angle) * .84f;
        float rowOffset = side < 0 ? -.85f : 1.15f;
        Vector2 Point(float across, float row) =>
            new(Mid + side * (gap + across * flatWidth), Mid + rowOffset + row - across * liftedEdge);

        Vector2 innerBack = Point(.05f, -5.5f);
        Vector2 back = Point(.66f, side < 0 ? -7f : -6.1f);
        Vector2 shoulder = Point(.94f, -4.7f);
        Vector2 corner = Point(1f, 1.25f);
        Vector2 nose = Point(.62f, side < 0 ? 5.2f : 5.9f);
        Vector2 lip = Point(.25f, 4.25f);
        Vector2 seam = Point(0f, 2.3f);
        Vector2 face = Vector2.up * thickness;

        canvas.Disc(new Vector2(Mid + side * (gap + flatWidth * .49f), Mid + rowOffset + 2.8f),
            flatWidth * .5f, 4.7f, Shadow, .23f * alpha);
        canvas.Poly(WetCrease, alpha, innerBack, back, shoulder, corner, nose, lip, seam,
            seam + face, lip + face, nose + face, corner + face, shoulder + face);
        canvas.Poly(Wet, alpha, seam, lip, nose, corner, corner + face * .73f,
            nose + face, lip + face * .64f, seam + face * .76f);
        canvas.Poly(Crust, alpha, innerBack, back, shoulder, corner, nose, lip, seam);
        canvas.Poly(DryRidge, alpha, Point(.10f, -4.4f), Point(.64f, -5.9f),
            Point(.81f, -3.8f), Point(.63f, -.65f), Point(.20f, .65f));
        canvas.Bar(Point(.31f, -3.3f), Point(.59f, -3.8f), .47f, DryFleck, alpha);
        canvas.Bar(Point(.49f, 1.6f), Point(.86f, .2f), .43f, Shadow, alpha * .9f);
        canvas.Poly(WetEdge, alpha, lip + face * .21f, nose + face * .19f, corner + face * .17f,
            nose + face * .55f, lip + face * .48f);
    }

    /// <summary>合缝只挤出几颗亮砂，细尘贴住格边横着散掉。</summary>
    /// <param name="age">实际合缝后经过的世界秒数。</param>
    private void DrawSand(float age)
    {
        for (int index = 0; index < 7; index++)
        {
            float noise = PixelMotion.Noise(seed, index);
            float drift = PixelMotion.Noise(seed, index + 7);
            float life = (age - index * .008f) / Lerp(.20f, .37f, noise);
            if (life < 0f || life >= 1f) continue;

            float side = index % 2 == 0 ? -1f : 1f;
            float travel = PixelMotion.EaseOut(life);
            float column = Mid + side * Lerp(2.2f, Lerp(8.1f, 10.9f, noise), travel);
            float row = Mid + Lerp(-3.7f, 6.7f, drift) + side * travel - 2f * Sin(PI * life);
            float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(.45f, 1f, life));
            canvas.Box(Round(column), Round(row + 1f), 1f, 1f, SandShade, alpha * .82f);
            canvas.Box(Round(column), Round(row), 1f, 1f, Sand, alpha);
        }

        for (int index = 0; index < 4; index++)
        {
            float life = (age - .06f - index * .026f) / .35f;
            if (life <= 0f || life >= 1f) continue;

            float side = index % 2 == 0 ? -1f : 1f;
            float shift = PixelMotion.EaseOut(life);
            Vector2 at = new(Mid + side * Lerp(5f, 10.1f, shift), Mid + (index < 2 ? -2f : 5f) + side * shift);
            float opacity = .76f * Sin(PI * life) * (1f - life);
            canvas.Disc(at, Lerp(1.1f, 3.4f, shift), Lerp(1.45f, .67f, shift), Dust, opacity);
        }
    }

    /// <summary>清掉临时画层，最后只看见原版地面。</summary>
    public void Dispose() => canvas.Dispose();
}
