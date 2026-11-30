using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一片低斜的侧风画成暗腹、亮脊和分开的尾梢，削血后从枝边抖开少量碎叶。</summary>
internal sealed class WindPruneDrawing : IDisposable
{
    /// <summary>使用接近原版人物的像素大小，小画布紧跟实际刃尖。</summary>
    private const int Size = 44, Density = 8;
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);

    /// <summary>同一片风由暗腹、本色、迎风面和窄高光组成。</summary>
    private const string Shade = "#294a4c", Dark = "#365c5c", Body = "#6ba39a",
        Face = "#a8d4bd", Edge = "#e3f0cb", LeafDark = "#3d5c32",
        LeafLight = "#c1d07b", LeafFold = "#7f9d56";

    /// <summary>地面压影、可被原版物件遮住的风片，以及树冠近面的飞叶。</summary>
    private readonly PixelWorldCanvas ground, back, front, nearLeaves;

    /// <summary>用本次施放编号给几片碎叶分配不同的翻转节奏。</summary>
    private readonly int seed;

    /// <summary>建立原版地图的透明画层。</summary>
    /// <param name="parent">本次施放的画层根节点。</param>
    /// <param name="seed">本次施放的稳定编号。</param>
    internal WindPruneDrawing(Transform parent, int seed)
    {
        this.seed = seed & 15;
        ground = new PixelWorldCanvas(parent, "裁枝 · 风压", RenderSortingLayerNames.EffectsBack_3, 0,
            Size, Size, Density);
        back = new PixelWorldCanvas(parent, "裁枝 · 风腹", RenderSortingLayerNames.Objects_4, -1,
            Size, Size, Density);
        front = new PixelWorldCanvas(parent, "裁枝 · 迎风面", RenderSortingLayerNames.Objects_4, 0,
            Size, Size, Density);
        nearLeaves = new PixelWorldCanvas(parent, "裁枝 · 树冠近侧飞叶", RenderSortingLayerNames.EffectsTop_5, 0,
            Size, Size, Density);
    }

    /// <summary>以实际刃尖作画，空收时只折回沿途风片，实触枝边才抖落飞叶。</summary>
    /// <param name="tip">当前刃尖的平面位置及高度。</param>
    /// <param name="forward">实际沿途的方向。</param>
    /// <param name="time">本次施放已经经过的时间。</param>
    /// <param name="released">本次是否已经出手。</param>
    /// <param name="travelled">刃尖已经实际走过的距离。</param>
    /// <param name="age">实际停下后经过的时间，飞行期间为负值。</param>
    /// <param name="contact">经扫掠确认的表面触点。</param>
    /// <param name="outward">表面朝向来路的方向。</param>
    /// <param name="pruned">是否已回读到树木掉血。</param>
    /// <param name="blocked">是否碰到了实体挡面。</param>
    internal void Draw(Vector3 tip, Vector2 forward, float time, bool released, float travelled,
        float age, Vector3 contact, Vector2 outward, bool pruned, bool blocked, float size = 1f)
    {
        Vector2 centre = (Vector2)tip + Vector2.up * (tip.z * .5f);
        ground.Place(centre, false);
        back.Place(centre, false);
        front.Place(centre, false);
        ground.Clear();
        back.Clear();
        front.Clear();

        float gather = SmoothStep(0f, 1f, InverseLerp(.018f, .10f, time));
        float fold = SmoothStep(0f, 1f, InverseLerp(0f, pruned ? .14f : .11f, age));
        float stretch = released ? InverseLerp(0f, 1.15f, travelled) : gather * .16f;
        float open = Sin(stretch * PI * .85f);
        float length = Lerp(.35f, 1.56f, stretch) * Lerp(1f, .26f, fold) * size;
        float width = (.16f + .30f * open + .14f * SmoothStep(0f, 1f, stretch)) * Lerp(1f, .28f, fold) * size;
        float opacity = (released ? 1f : gather * .64f) * (1f - fold);
        Vector3 lead = pruned || blocked ? contact : tip;
        Vector2 along = ToRaster(forward);
        if (opacity > 0f)
        {
            Vector2 point = Project(centre, lead - (Vector3)(forward * (.18f * fold)));
            Vector2 shadow = Project(centre, new Vector3(tip.x, tip.y, 0f));
            ground.Bar(shadow - along * (length * Density * .78f), shadow,
                .62f + open * .35f, Shade, opacity * .37f);
            Blade(point, along, length * Density, width * Density, open, fold, opacity);
        }

        if (pruned)
        {
            bool near = outward.y <= .05f;
            PixelWorldCanvas leaves = near ? nearLeaves : front;
            if (near)
            {
                leaves.Place(centre, false);
                leaves.Clear();
            }
            Leaves(leaves, Project(centre, contact), along, ToRaster(outward), age);
            if (near) leaves.Publish();
        }
        else if (blocked && age < .105f)
        {
            Vector2 face = Project(centre, contact);
            Vector2 away = ToRaster(outward);
            front.Bar(face + away * .45f, face + away * (2.1f + age * 19f), .58f,
                Face, 1f - age / .105f);
        }

        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>弯曲的暗腹先张开，迎风面翻亮，尾尖比主脊稍晚收窄。</summary>
    /// <param name="tip">在像素画布上的真实前沿。</param>
    /// <param name="along">像素画布中的行进方向。</param>
    /// <param name="length">从刃尖向后的长度。</param>
    /// <param name="width">风腹宽度。</param>
    /// <param name="open">当前翻开的程度。</param>
    /// <param name="fold">当前收窄的程度。</param>
    /// <param name="opacity">当前可见程度。</param>
    private void Blade(Vector2 tip, Vector2 along, float length, float width, float open, float fold, float opacity)
    {
        Vector2 across = new(along.y, -along.x);
        Vector2 inner = along * length, cross = across * width;
        Vector2 corner = tip - inner * .29f + cross * (.51f + .32f * open);
        Vector2 shoulder = tip - inner * .58f + cross * (.04f + .32f * open);
        Vector2 tail = tip - inner - cross * (.19f + .35f * open);
        Vector2 waist = tip - inner * .50f - cross * .32f;
        Vector2 heel = tip - inner * .30f - cross * .55f;
        back.Poly(Dark, opacity * .93f, tip, corner, shoulder, tail, waist, heel);

        Vector2 ridge = tip - inner * .33f + cross * (.24f + .31f * open);
        Vector2 lip = tip - inner * .55f + cross * .03f;
        front.Poly(Body, opacity, tip, corner, shoulder, tail, lip, heel);
        front.Poly(Face, opacity, tip, corner, shoulder, lip, ridge, tip - inner * .15f - cross * .14f);
        front.Bar(tip - inner * .045f, corner - cross * .11f, .54f, Edge,
            opacity * (.81f + open * .19f));
        back.Poly(Body, opacity * (.53f + fold * .23f), waist - cross * .28f, heel - cross * .24f,
            tip - inner * .76f - cross * (.67f + .31f * open), tip - inner * .93f - cross * .56f);
    }

    /// <summary>几片小叶从同一枝边错时飞出，在离开后翻面与落低。</summary>
    /// <param name="canvas">朝镜头的接触边露在树冠前，远侧仍可被树遮挡。</param>
    /// <param name="point">已经确认削血的枝边。</param>
    /// <param name="along">画布中的来向。</param>
    /// <param name="outward">画布中的树边朝外方向。</param>
    /// <param name="age">接触后经过的世界秒数。</param>
    private void Leaves(PixelWorldCanvas canvas, Vector2 point, Vector2 along, Vector2 outward, float age)
    {
        if (outward.sqrMagnitude < .001f) outward = -along;
        Vector2 across = new(outward.y, -outward.x);
        for (int index = 0; index < 4; index++)
        {
            float flight = (age - index * .019f) / (.21f + index * .013f);
            if (flight < 0f || flight >= 1f) continue;
            float fall = flight * flight;
            float glide = 1f - (1f - flight) * (1f - flight);
            Vector2 at = point + (outward * (4.4f + index * .78f) +
                across * ((index - 1.4f) * 2.45f)) * glide +
                new Vector2(0f, 4.5f * fall - (3.2f + .39f * index) * flight);
            float turn = seed * .7f + index * 1.72f + flight * 6.5f;
            Vector2 longSide = new Vector2(Cos(turn), Sin(turn)) * (index == 0 ? 1.65f : 1.23f);
            Vector2 shortSide = new Vector2(longSide.y, -longSide.x) * (.28f + .34f * Abs(Cos(turn)));
            float visible = 1f - InverseLerp(.65f, 1f, flight);
            canvas.Poly(LeafDark, visible, at - longSide, at + shortSide, at + longSide, at - shortSide);
            canvas.Bar(at - longSide * .38f, at + longSide * .75f, .52f,
                Cos(turn) > 0f ? LeafLight : LeafFold, visible);
        }
    }

    /// <summary>将实际地图点和离地高度投影到原版俯视画布。</summary>
    /// <param name="centre">画布中心的屏幕平面坐标。</param>
    /// <param name="point">地图位置及离地高度。</param>
    private static Vector2 Project(Vector2 centre, Vector3 point) =>
        Middle + ToRaster((Vector2)point + Vector2.up * point.z - centre) * Density;

    /// <summary>保持水平分量，把向上的地图坐标换成向下数行的像素坐标。</summary>
    /// <param name="point">原版地图的平面坐标。</param>
    private static Vector2 ToRaster(Vector2 point) => new(point.x, -point.y);

    /// <summary>施放结束后回收本次画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
        nearLeaves.Dispose();
    }
}
