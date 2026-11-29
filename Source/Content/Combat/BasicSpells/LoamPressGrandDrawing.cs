using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在实际改地格两侧画开裂的大泥脊。平面投影先向中缝推进，卷起的脊面随后压低。</summary>
internal sealed class LoamPressGrandDrawing : System.IDisposable
{
    /// <summary>绘制密度以及横纵半边长，分别以每格像素和像素为单位。</summary>
    private const int Density = 8, MidX = 336, MidY = 176;

    /// <summary>横向展开远端泥层，保留格心附近最后合缝的细动作。</summary>
    private const float SpreadAcross = 2.35f;

    /// <summary>泥层从地影、湿断面到干硬表皮的颜色。</summary>
    private const string Shadow = "#35251F", Cut = "#522D20", Clay = "#865039", Top = "#B47B49",
        Ridge = "#D49F62", Sand = "#EDCD87";

    /// <summary>固定在落点的画布及碎片的种子。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly int seed;

    /// <summary>建立落点附近的大画布。</summary>
    /// <param name="parent">本阵位的绘制根节点。</param>
    /// <param name="centre">实际选中的格心。</param>
    /// <param name="seed">固定各块泥片的断面变化。</param>
    internal LoamPressGrandDrawing(Transform parent, Vector2 centre, int seed)
    {
        this.seed = seed;
        canvas = new PixelWorldCanvas(parent, "培土 · 双脊翻泥", RenderSortingLayerNames.Objects_4,
            -95, MidX * 2, MidY * 2, Density);
        canvas.Place(centre, false);
    }

    /// <summary>分别画两脊从外侧破土、卷起、闭合。地影留在平面，高处另算投影。</summary>
    /// <param name="time">实际推进到的时间。</param>
    /// <param name="scale">这拍的巨相尺寸。</param>
    /// <param name="opacity">失效时沿最后一拍原地退掉。</param>
    internal void Approach(float time, float scale, float opacity = 1f)
    {
        canvas.Clear();
        for (int row = 0; row < 5; row++)
        {
            LoamShelf(row, time, opacity);
            Turn(-1, row, time, scale, opacity);
            Turn(1, row, time, scale, opacity);
        }
        canvas.Publish();
    }

    /// <summary>先让两侧宽厚的泥底从外端显形，留下能一直认出的中缝。</summary>
    /// <param name="row">泥层在画面前后的位置。</param>
    /// <param name="time">当前动作拍。</param>
    /// <param name="opacity">空收时的退场程度。</param>
    private void LoamShelf(int row, float time, float opacity)
    {
        float spread = SmoothStep(0f, 1f, InverseLerp(.015f * row, .14f + .012f * row, time));
        float fade = opacity * spread * (1f - InverseLerp(.23f, LoamPressCast.ContactTime, time));
        if (fade <= 0f) return;
        float near = (row - 2.5f) * 2.15f;
        float far = near + 1.95f;
        float reach = (9.4f - Abs(row - 2) * 1.05f) * Lerp(.28f, 1f, spread);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 inner = Point(side * 1.5f, near, 0f);
            Vector2 outside = Point(side * reach, near + .45f, 0f);
            Vector2 outerTip = Point(side * (reach - .65f), far, 0f);
            Vector2 innerTip = Point(side * 1.18f, far - .26f, 0f);
            canvas.Poly(Shadow, .83f * fade, inner, outside, outerTip, innerTip);
            canvas.Poly(Clay, .88f * fade, inner, outside, outerTip, Vector2.Lerp(innerTip, outerTip, .2f));
            canvas.Bar(Vector2.Lerp(inner, outside, .42f), outside, 2f, Ridge, .7f * fade);
            Vector2 fissure = Vector2.Lerp(inner, outside, .71f);
            canvas.Bar(fissure, Vector2.Lerp(innerTip, outerTip, .59f), 3f, Cut, .72f * fade);
        }
    }

    /// <summary>确认格子改变后，两脊从外端开始断落，残片向实际中缝滑落。</summary>
    /// <param name="age">读回裸土后的秒数。</param>
    /// <param name="scale">接触前最后一拍的巨相尺寸。</param>
    internal void Collapse(float age, float scale)
    {
        canvas.Clear();
        for (int row = 0; row < 5; row++)
        for (int side = -1; side <= 1; side += 2)
        {
            float slide = InverseLerp(.016f * (2 - Abs(row - 2)), .35f, age);
            float scaleNow = Lerp(scale, .6f, PixelMotion.EaseOut(slide));
            if (slide < 1f)
                Bank(side, row, scaleNow, 0f, 0f, 1f - slide);
        }
        for (int index = 0; index < 36; index++)
        {
            float offset = PixelMotion.Noise(seed, index);
            float travel = InverseLerp(offset * .08f, .49f - .08f * offset, age);
            if (travel is <= 0f or >= 1f) continue;
            float side = index % 2 == 0 ? -1f : 1f;
            float along = PixelMotion.Noise(seed, index + 23) * 2f - 1f;
            float hop = Sin(PI * travel) * offset * 1.6f;
            Vector2 at = Point(side * (.4f + .8f * travel) * scale * offset, along * scale * .65f * travel, hop);
            canvas.Box(at.x, at.y, offset > .6f ? 4f : 2f, offset > .6f ? 2f : 1f,
                index % 4 == 0 ? Sand : Clay, 1f - travel);
        }
        canvas.Publish();
    }

    /// <summary>各段从近到远微错，卷起后以更快的速度向中缝翻落。</summary>
    /// <param name="side">西脊为负，东脊为正。</param>
    /// <param name="row">泥片从画面前缘起的位置。</param>
    /// <param name="time">当前招式时间。</param>
    /// <param name="scale">当前巨相尺寸。</param>
    /// <param name="opacity">这一拍的可见程度。</param>
    private void Turn(int side, int row, float time, float scale, float opacity)
    {
        float opens = (side < 0 ? 0f : .08f) + .010f * row;
        float closes = (side < 0 ? LoamPressCast.FirstLanding : LoamPressCast.ContactTime) - .009f * (4 - row);
        float phase = InverseLerp(opens, closes, time);
        if (phase <= 0f) return;
        float lift = Sin(PI * SmoothStep(0f, 1f, phase));
        float distance = .58f * scale * (1f - phase * phase);
        Bank(side, row, scale * Lerp(.36f, 1f, SmoothStep(0f, 1f, phase)), distance, lift,
            opacity * InverseLerp(0f, .21f, phase));
    }

    /// <summary>把泥脊的一段画成有底边、湿断面和凸脊的多面块，裂隙随局部弯折开合。</summary>
    /// <param name="side">泥片所在的一侧。</param>
    /// <param name="row">该段的位置。</param>
    /// <param name="size">该段在地面的大小。</param>
    /// <param name="gap">内缘与实际改地格的距离。</param>
    /// <param name="lift">抬起程度，零为压平。</param>
    /// <param name="alpha">不透明程度。</param>
    private void Bank(int side, int row, float size, float gap, float lift, float alpha)
    {
        float irregular = PixelMotion.Noise(seed, row + (side < 0 ? 0 : 5));
        float start = (row - 2.5f) * .23f * size;
        float end = start + (.205f + .022f * irregular) * size;
        float edge = .39f - .075f * Abs(row - 2);
        float width = size * (edge + .085f * irregular) * Lerp(1f, .63f, lift);
        float inner = gap + .028f * size * irregular;
        float shoulder = size * (.045f + .09f * lift);
        float crest = size * (.11f + (.55f + .08f * irregular) * lift);
        Vector2 A(float across, float along, float z = 0f) => Point(side * (inner + across * width), along, z);
        Vector2 a = A(0f, start), b = A(.84f, start), c = A(1f, end), d = A(.09f, end);
        Vector2 rimA = A(.1f, start, shoulder), rimB = A(.64f, start, crest * .88f);
        Vector2 rimC = A(.94f, end, crest), rimD = A(.04f, end, shoulder);
        Vector2 fold = A(.43f, Lerp(start, end, .62f), crest * .67f);
        canvas.Poly(Shadow, .41f * alpha, a, b, c, d);
        canvas.Poly(Cut, alpha, d, c, rimC, rimD);
        canvas.Poly(Clay, alpha, b, c, rimC, rimB);
        canvas.Poly(Top, alpha, rimA, rimB, rimC, fold, rimD);
        canvas.Poly(Ridge, .9f * alpha, rimB, rimC, fold, A(.51f, Lerp(start, end, .24f), crest * .77f));
        canvas.Bar(Vector2.Lerp(d, c, .29f), Vector2.Lerp(rimD, rimC, .57f), 1f, Clay, .87f * alpha);
        for (int layer = 1; layer <= 3; layer++)
        {
            float band = layer * .22f;
            Vector2 seam = Vector2.Lerp(d, rimD, band);
            Vector2 edgeLine = Vector2.Lerp(c, rimC, band);
            canvas.Bar(Vector2.Lerp(seam, edgeLine, .25f + .12f * irregular), edgeLine, 2f,
                layer == 2 ? Clay : Ridge, .66f * alpha);
        }
    }

    /// <summary>用地块位置和独立高度得到画布像素。</summary>
    /// <param name="x">离格心的横向距离。</param>
    /// <param name="y">离格心的纵向距离。</param>
    /// <param name="height">抬离地面的高度。</param>
    private static Vector2 Point(float x, float y, float height)
    {
        float across = Sign(x) * (Abs(x) + Max(0f, Abs(x) - .65f) * (SpreadAcross - 1f));
        return new Vector2(MidX + across * Density, MidY + (y - height) * Density);
    }

    /// <summary>回收巨相画层。</summary>
    public void Dispose() => canvas.Dispose();
}
