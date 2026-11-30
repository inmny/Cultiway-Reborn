using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.UncurseTouchCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class UncurseTouchDrawing : IDisposable
{
    /// <summary>在胸口重画的一小层，沿用原版人物附近的像素尺度。</summary>
    private const int Density = 16, Extent = 96;

    /// <summary>承载本次折片的游戏画层。</summary>
    private readonly PixelWorldCanvas sheet;
    private readonly Transform parent;

    /// <summary>暗底、背面、折面、亮边与触点暖白。</summary>
    private const string Ink = "#443035", Back = "#8e5446", Amber = "#cb8455",
        Fold = "#edb27a", Rim = "#f7d29b", White = "#fff0cd";

    /// <summary>在原版人物前方放置一层局部折片。</summary>
    internal UncurseTouchDrawing(Transform parent)
    {
        this.parent = parent;
        sheet = new PixelWorldCanvas(parent, "散咒 · 前胸折片",
            RenderSortingLayerNames.EffectsTop_5, 1, Extent, Extent, Density);
    }

    /// <summary>来片朝胸口压平；碰合后两条短边先后转向，空收仅卷回原片。</summary>
    internal void Draw(Vector3 chest, Vector2 source, float facing, float scale, float closing,
        float age, bool cleared, bool mended, float targetScale, float shownScale, bool live = false)
    {
        sheet.Place(new Vector2(chest.x, chest.y + chest.z), false);
        sheet.Clear();
        Vector2 touch = Vector2.one * (Extent * .5f);
        Vector2 outside = Vector2.right * facing;
        float size = scale * Density;
        if (!cleared)
        {
            float retreat = age < 0f ? 0f : Clamp01(age / EmptyTime);
            float travel = closing * (2f - closing);
            Vector2 tip = touch + size * (outside * (.88f * (1f - travel) + .32f * retreat)
                + Vector2.down * (.18f * (1f - travel) + .08f * retreat));
            Vector2 fold = tip + size * (outside * Lerp(.24f, .61f, travel)
                + Vector2.up * Lerp(.11f, .045f, travel)) * (1f - .48f * retreat);
            DrawSheet(tip, fold, outside, size * Lerp(.14f, .28f, travel) * (1f - .78f * retreat),
                (1f - retreat) * Lerp(.72f, 1f, Clamp01(closing * 5f)));
        }
        else
        {
            if (age < PeelTime)
            {
                DrawPeel(touch, outside, size, age, -1);
                DrawPeel(touch, outside, size, age, 1);
                if (mended) DrawMendingStitch(touch, outside, size, age);
            }
            if (age < .052f)
            {
                sheet.Bar(touch - outside * .6f, touch + outside * (size * .20f) + Vector2.up * .7f,
                    1f, White, 1f - .30f * (age / .052f));
            }
        }
        sheet.Publish();
        if (targetScale > 1f) DrawGrandFold(chest, source, facing, closing, age, cleared,
            live ? shownScale : Min(12f, shownScale));
    }

    public void Dispose()
    {
        sheet.Dispose();
        grandGround?.Dispose();
        grandVolume?.Dispose();
    }

    /// <summary>确实补回生命时，两条短线在翻开的折片之间缝合，从胸口向上收掉。</summary>
    /// <param name="touch">实际散咒触点。</param>
    /// <param name="outside">人物胸口朝外的方向。</param>
    /// <param name="size">随人物大小确定的绘制尺度。</param>
    /// <param name="age">补伤后经过的世界秒数。</param>
    private void DrawMendingStitch(Vector2 touch, Vector2 outside, float size, float age)
    {
        float progress = Clamp01(age / PeelTime);
        float close = SmoothStep(0f, 1f, Clamp01(progress * 2f));
        float alpha = 1f - progress * progress;
        Vector2 top = touch + Vector2.up * size * (.17f + .32f * progress);
        Vector2 seam = top - Vector2.up * size * (.25f * (1f - progress));
        Vector2 end = seam + outside * (size * Lerp(.34f, .04f, close));
        Vector2 start = seam - outside * (size * Lerp(.26f, .04f, close));
        sheet.Bar(start, top, 1.7f, Ink, alpha);
        sheet.Bar(top, end, 1.7f, Ink, alpha);
        sheet.Bar(start, top, .8f, Rim, alpha);
        sheet.Bar(top, end, .8f, White, alpha);
    }

    /// <summary>画出带不对称折面的扁片，让前缘清楚地指向胸口。</summary>
    /// <param name="tip">靠胸口的前尖。</param>
    /// <param name="fold">正在展平的背折。</param>
    /// <param name="outside">从胸口朝外的方向。</param>
    /// <param name="wide">相对人物大小的折面宽度。</param>
    /// <param name="ink">当前画片的实色程度。</param>
    private void DrawSheet(Vector2 tip, Vector2 fold, Vector2 outside, float wide, float ink)
    {
        Vector2 middle = Vector2.Lerp(tip, fold, .55f);
        Vector2 high = middle + Vector2.up * wide * .70f;
        Vector2 low = Vector2.Lerp(tip, fold, .73f) - Vector2.up * wide * .58f;
        Vector2 lip = fold + outside * (wide * .60f) - Vector2.up * (wide * .19f);
        sheet.Poly(Ink, ink, tip, high, fold - Vector2.up * wide * .03f, lip, low);
        sheet.Poly(Back, ink, tip + outside * .7f, middle, fold, lip - outside * .8f,
            low + Vector2.up * .7f);
        sheet.Poly(Fold, ink, tip + outside * .7f, high - Vector2.up * .7f, fold, middle);
        sheet.Poly(Amber, ink, middle, fold, low + Vector2.up, Vector2.Lerp(tip, low, .60f));
        sheet.Bar(Vector2.Lerp(tip, high, .32f), Vector2.Lerp(high, fold, .46f), .52f, Rim, ink);
    }

    /// <summary>从原碰合点沿翻面后的短路径退去，亮面逐段露出暗背。</summary>
    /// <param name="touch">本次真实的前胸触点。</param>
    /// <param name="outside">从接触点向外的方向。</param>
    /// <param name="size">当前人物对应的像素尺度。</param>
    /// <param name="age">解除后经过的世界秒数。</param>
    /// <param name="side">先落下的近边或稍后翻起的远边。</param>
    private void DrawPeel(Vector2 touch, Vector2 outside, float size, float age, int side)
    {
        float drift = side < 0 ? InverseLerp(0f, .19f, age) : InverseLerp(.025f, PeelTime, age);
        float ink = 1f - drift * drift;
        Vector2 tip = touch + size * (outside * (drift * (.16f + .55f * drift))
            + Vector2.up * (side * drift * (.08f + .44f * drift)));
        Vector2 tail = tip + size * (1f - .66f * drift) *
            (outside * (side < 0 ? .56f : .66f) + Vector2.up * (side * (.15f + drift * .47f)));
        Vector2 middle = Vector2.Lerp(tip, tail, .56f);
        Vector2 rib = middle + Vector2.up * (side * size * .14f * (1f - drift));
        sheet.Poly(Ink, ink, tip, rib + Vector2.down * side, tail, middle - Vector2.up * side * .8f);
        sheet.Poly(Back, ink, tip + outside * .7f, rib, tail - outside * .8f, middle);
        sheet.Poly(side > 0 ? Fold : Amber, ink * (1f - drift), tip + outside * 1.15f, rib,
            Vector2.Lerp(middle, tail, .72f));
    }
}
