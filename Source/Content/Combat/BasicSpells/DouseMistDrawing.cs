using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>俯视下的一次定点拍水。水幕从上往下压，贴地水花向四周散开。</summary>
internal sealed partial class DouseMistDrawing : IDisposable
{
    /// <summary>每格像素数、画布边长和水幕边缘的取样数。</summary>
    private const int Density = 12, Size = 76, RimSamples = 32;

    /// <summary>圆环一周的弧度。</summary>
    private const float Turn = 2f * PI;

    /// <summary>地面预警、泡沫和离地水幕、蒸汽分开画。</summary>
    private readonly PixelWorldCanvas ground, sheet, air;

    /// <summary>固定落点、画布像素中心及本次水花的种子。</summary>
    private Vector2 centre;
    private float widthScale = 1f;
    private readonly Vector2 middle;
    private readonly int seed;

    /// <summary>真实圆面半径和这一幕的巨相曲线。</summary>
    private readonly float radius;
    private readonly SpellAppearance appearance;

    /// <summary>每帧重用的水幕轮廓。</summary>
    private readonly Vector2[] rim = new Vector2[RimSamples];

    /// <summary>两个画层都固定在实际点选的位置。</summary>
    /// <param name="parent">所属世界的画层根。</param>
    /// <param name="centre">实际拍水的地图坐标。</param>
    /// <param name="seed">本次施放固定的形变和飞沫种子。</param>
    /// <param name="radius">真实作用的地面半径。</param>
    /// <param name="appearance">高幕的目标体积和展开时间。</param>
    internal DouseMistDrawing(Transform parent, Vector2 centre, int seed, float radius, SpellAppearance appearance)
    {
        this.centre = centre;
        this.seed = seed;
        this.radius = radius;
        this.appearance = appearance;
        int side = IsGrand || radius != DouseMistCast.Radius ? 256 : Size;
        middle = new Vector2(side * .5f, side * .5f);
        ground = new PixelWorldCanvas(parent, "息火 · 脚下水面", RenderSortingLayerNames.Objects_4, -95,
            side, side, Density);
        sheet = new PixelWorldCanvas(parent, "息火 · 水幕", RenderSortingLayerNames.Objects_4, -82,
            side, side, Density);
        air = new PixelWorldCanvas(parent, "息火 · 水幕与蒸汽", RenderSortingLayerNames.EffectsTop_5, 1,
            side, side, Density);
        ground.Place(centre, false);
        sheet.Place(centre, false);
        air.Place(centre, false);
    }

    /// <summary>按实际位置移动原水幕，离地高度和地面范围分别变化。</summary>
    internal void Place(Vector2 point, float lift, float width, float height)
    {
        centre = point;
        widthScale = width;
        ground.Place(point, false);
        ground.SetWorldScale(width);
        sheet.Place(point + Vector2.up * lift, false);
        air.Place(point + Vector2.up * lift, false);
        sheet.SetWorldScale(width, height);
        air.SetWorldScale(width, height);
    }

    /// <summary>先画脚下范围，再画落水或贴地散开的碎沫，最后让真实熄火点冒汽。</summary>
    /// <param name="drop">水幕下降的进度。</param>
    /// <param name="after">拍地后经过的世界秒数，负值表示尚未拍地。</param>
    /// <param name="extinguished">实际熄灭的地块中心。</param>
    internal void Draw(float drop, float after, IReadOnlyList<Vector2> extinguished)
    {
        ground.Clear();
        sheet.Clear();
        air.Clear();
        if (IsGrand)
        {
            if (after < 0f)
            {
                DrawGrandFall(drop);
                DrawGroundEdge(radius, .52f, false);
            }
            else DrawGrandBreak(after, extinguished);
        }
        else if (after < 0f)
        {
            DrawGroundEdge(radius, .24f + .25f * drop, false);
            DrawFallingSheet(drop, -1f);
        }
        else
        {
            float spread = PixelMotion.EaseOut(after / .22f);
            float wet = 1f - InverseLerp(.07f, .42f, after);
            if (wet > 0f)
            {
                float reach = radius * Lerp(.76f, .96f, spread);
                ground.Disc(middle, reach * Density, reach * Density, "#3b8193", .36f * wet);
                DrawGroundEdge(reach, wet, true);
                DrawSpray(after);
            }
            if (after < .14f) DrawFallingSheet(1f, after);
            for (int index = 0; index < extinguished.Count; index++)
                DrawSteam((extinguished[index] - centre) / widthScale, index, after);
        }
        ground.Publish();
        sheet.Publish();
        air.Publish();
    }

    /// <summary>给地面圆边留缺口，让最亮的水色集中在落水后。</summary>
    /// <param name="reach">当前圆边的半径。</param>
    /// <param name="opacity">地上颜色的可见程度。</param>
    /// <param name="splash">是否已经拍地并翻出水沫。</param>
    private void DrawGroundEdge(float reach, float opacity, bool splash)
    {
        for (int segment = 0; segment < RimSamples; segment++)
        {
            if (segment % 8 >= 5) continue;
            float near = segment * Turn / RimSamples, next = (segment + 1) * Turn / RimSamples;
            float wobble = splash ? .05f * Sin(near * 6f) : 0f;
            Vector2 start = PixelAt(Radial(near) * (reach + wobble), 0f);
            Vector2 end = PixelAt(Radial(next) * (reach + wobble), 0f);
            ground.Bar(start, end, 1f, "#254b60", opacity);
            ground.Bar(start, end, .46f, splash ? "#8edcdb" : "#70b7bd", opacity);
        }
    }

    /// <summary>用深水托住水幕，压下时铺宽亮面，随后切碎边沿。</summary>
    /// <param name="drop">水幕下降的进度。</param>
    /// <param name="after">实际拍地后经过的世界秒数。</param>
    private void DrawFallingSheet(float drop, float after)
    {
        float flatten = PixelMotion.EaseOut(after / .14f);
        float reach = radius * (Lerp(.37f, .81f, drop) + .07f * flatten);
        float depth = Lerp(.72f, 1f, drop);
        float height = .98f * (1f - drop * drop);
        float opacity = Lerp(.45f, 1f, drop) * (1f - flatten);

        FillSheet(reach, depth, height - .14f * (1f - flatten), drop, "#245168", opacity);
        FillSheet(reach * .96f, depth, height, drop, "#438eac", opacity);
        FillSheet(reach * .75f, depth, height + .04f, drop, "#68c2d2", .83f * opacity);

        // 人物前方只留下翻动的水唇与破碎的反光。
        for (int i = 0; i < rim.Length; i++)
        {
            float shine = Sin(i * .78f + drop * 7);
            if (shine > .16f) air.Bar(rim[i], rim[(i + 1) % rim.Length], .67f, "#c2fff4", shine * opacity);
        }
        for (int gleam = 0; gleam < 6; gleam++)
        {
            float angle = (gleam + .22f * PixelMotion.Noise(seed, gleam)) * Turn / 6f;
            Vector2 lip = Radial(angle);
            lip.y *= depth;
            Vector2 end = PixelAt(lip * (reach * .89f), height + .055f);
            Vector2 start = PixelAt(lip * (reach * Lerp(.31f, .69f, flatten)), height + .12f);
            air.Bar(start, end, Lerp(.55f, 1.2f, drop), "#b9f4ec", opacity);
        }
    }

    /// <summary>在同一片水幕上铺一层带起伏的实色。</summary>
    /// <param name="reach">当前水体半径。</param>
    /// <param name="depth">水幕表面朝镜头的深度比例。</param>
    /// <param name="height">离地高度。</param>
    /// <param name="drop">下降进度，用来推动边缘翻动。</param>
    /// <param name="colour">这一层的水色。</param>
    /// <param name="opacity">这一层的可见程度。</param>
    private void FillSheet(float reach, float depth, float height, float drop, string colour, float opacity)
    {
        for (int sample = 0; sample < rim.Length; sample++)
        {
            float angle = sample * Turn / rim.Length;
            float scallop = 1f + .065f * Sin(angle * 5f + drop * 3f) + .035f * Cos(angle * 9f - drop * 2f);
            Vector2 edge = Radial(angle) * (reach * scallop);
            edge.y *= depth;
            rim[sample] = PixelAt(edge, height);
        }
        sheet.Poly(colour, opacity, rim);
    }

    /// <summary>一圈错开起落的短水花从水幕边缘散出并落回地面。</summary>
    /// <param name="after">实际拍地后经过的世界秒数。</param>
    private void DrawSpray(float after)
    {
        for (int drop = 0; drop < 16; drop++)
        {
            float variation = PixelMotion.Noise(seed, drop + 12);
            float life = InverseLerp(0f, Lerp(.19f, .32f, variation), after - .035f * variation);
            if (after < .035f * variation || life >= 1f) continue;

            float angle = (drop + .65f * variation) * Turn / 16f;
            float reach = radius * Lerp(.69f + .10f * variation, .98f, PixelMotion.EaseOut(life));
            float lift = (1f - life) * life * Lerp(1.15f, 2.35f, variation);
            Vector2 point = PixelAt(Radial(angle) * reach, lift);
            air.Disc(point, Lerp(1.65f, .65f, life), Lerp(1.25f, .65f, life), "#4c9fb8", 1f - life);
            if (life < .70f)
                air.Box(point.x, point.y - 1f, 1f, 1f, "#d8fff4", 1f - life);
        }
    }

    /// <summary>每个熄火点的短汽从脚下拔起，稍稍侧弯后散成浅色小块。</summary>
    /// <param name="offset">已灭火块中心相对落点的位置。</param>
    /// <param name="index">本次熄火点的稳定次序。</param>
    /// <param name="after">实际拍地后经过的世界秒数。</param>
    private void DrawSteam(Vector2 offset, int index, float after)
    {
        float phase = PixelMotion.Noise(seed, index + 32);
        float age = (after - Lerp(.035f, .085f, phase)) / Lerp(.43f, .55f, phase);
        if (age <= 0f || age >= 1f) return;

        float drift = Lerp(-.30f, .30f, phase);
        float fade = SmoothStep(0f, 1f, age / .16f) * (1f - SmoothStep(0f, 1f, (age - .50f) / .50f));
        for (int puff = 0; puff < 3; puff++)
        {
            float lift = age * (.49f + .22f * puff) + .09f * puff;
            float bend = drift * lift + .08f * Sin(age * 4f + .9f * puff);
            Vector2 point = PixelAt(offset + Vector2.right * bend, lift);
            float width = Lerp(1.2f, 2.6f, age) * (1f - .12f * puff);
            air.Disc(point, width, width * .66f, "#779ba6", .68f * fade);
            air.Disc(point + new Vector2(0f, -1f), width * .72f, width * .48f, "#e3ede8", .86f * fade);
        }
    }

    /// <summary>取得一个指向圆边的地图方向。</summary>
    /// <param name="angle">以弧度表示的方向。</param>
    private static Vector2 Radial(float angle) => new(Cos(angle), Sin(angle));

    /// <summary>把地面位置换成画布像素，离地高度只沿屏幕向上。</summary>
    /// <param name="offset">相对水幕落点的地图位置。</param>
    /// <param name="height">画面的离地高度。</param>
    private Vector2 PixelAt(Vector2 offset, float height) =>
        middle + new Vector2(offset.x, -offset.y - height) * Density;

    /// <summary>施放结束时回收这次水幕的两个画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        sheet.Dispose();
        air.Dispose();
    }
}
