using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把收帆的双帆画成两翼逐层折合的巨帆，地影和布面各跟随真实支点。</summary>
internal sealed class FoldSailGrandDrawing : IDisposable
{
    /// <summary>画布尺寸以地块为尺度，折线和帆骨保留独立的像素宽度。</summary>
    private const int Extent = 800, Density = 8;
    private const float MaximumSpan = 16f;
    private static readonly Vector2 Centre = Vector2.one * (Extent * .5f);

    /// <summary>暗色定轮廓，浅色只留给帆肩、缝线和受力的折褶。</summary>
    private const string Hem = "#17323F", Shadow = "#26363D", Cloth = "#DDDEC4",
        DeepCloth = "#87B9BD", Pleat = "#3E6677", Edge = "#F7F1D8";

    /// <summary>地上只画投影，空中另画有厚度的帆。</summary>
    private readonly PixelWorldCanvas ground, sails;

    /// <summary>让原版人物在双帆前面，已经折到背后的帆不遮住人物。</summary>
    /// <param name="root">本次施放的画层根节点。</param>
    internal FoldSailGrandDrawing(Transform root)
    {
        ground = new PixelWorldCanvas(root, "收帆巨相 · 帆影", RenderSortingLayerNames.EffectsBack_3, -24,
            Extent, Extent, Density);
        sails = new PixelWorldCanvas(root, "收帆巨相 · 双帆", RenderSortingLayerNames.EffectsBack_3, -23,
            Extent, Extent, Density);
    }

    /// <summary>沿实际滑向在两侧分层展开。外层帆迟一拍翻卷，露出逐根绷紧的帆骨。</summary>
    /// <param name="foot">原版地影的实际画面锚点。</param>
    /// <param name="body">原版人物离地后的脚点。</param>
    /// <param name="direction">当前的水平滑向。</param>
    /// <param name="extent">当前帆的尺度。</param>
    /// <param name="fold">生效前的收帆进度。</param>
    /// <param name="settle">结算后收尾的进度。</param>
    /// <param name="braked">是否确实完成收帆减速。</param>
    internal void Draw(Vector2 foot, Vector2 body, Vector2 direction, float extent, float fold, float settle, bool braked)
    {
        ground.Place(foot, false);
        sails.Place(body, false);
        ground.Clear();
        sails.Clear();

        float pixels = Min(extent, MaximumSpan) * Density;
        Vector2 back = new(-direction.x, direction.y);
        Vector2 side = new(-direction.y, -direction.x);
        for (int layer = 2; layer >= 0; layer--)
        {
            float retract = SmoothStep(0f, 1f, InverseLerp(.06f + layer * .13f, .72f + layer * .14f, settle));
            float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.62f, 1f, retract));
            if (opacity <= 0f) continue;
            float pressure = braked ? 1f - SmoothStep(0f, 1f, InverseLerp(.13f, .46f, settle)) : 0f;
            float crease = Mathf.Max(fold * .28f, pressure);
            Panel(back, side, pixels, layer, crease, retract, opacity, pressure);
            Panel(back, -side, pixels, layer, crease, retract, opacity, pressure);
        }
        ground.Publish();
        sails.Publish();
    }

    /// <summary>一个帆格从地面投影向上拱起，收尾时沿斜褶伏回自己的帆根。</summary>
    /// <param name="back">逆着滑向的画面方向。</param>
    /// <param name="side">从人物指向这一翼的方向。</param>
    /// <param name="pixels">以当前画布像素表示的帆幅。</param>
    /// <param name="layer">离人物由近到远的帆格。</param>
    /// <param name="fold">帆格折到的程度。</param>
    /// <param name="retract">帆格退向根部的程度。</param>
    /// <param name="opacity">帆格收尾时保留的可见程度。</param>
    /// <param name="pressure">实际减速后逐渐松开的绷力。</param>
    private void Panel(Vector2 back, Vector2 side, float pixels, int layer, float fold, float retract, float opacity,
        float pressure)
    {
        float remaining = 1f - retract;
        float reach = Lerp(1f, .92f, fold) * remaining * pixels;
        float rise = remaining * pixels;
        Vector2 root = Centre + pixels * remaining * (back * (.12f + layer * .12f) + side * layer * .19f);
        Vector2 shoulderGround = root + reach * (-back * (1.22f - layer * .23f) + side * (.24f + layer * .16f));
        Vector2 tipGround = root + reach * (-back * (.82f - layer * .38f) + side * (.78f + layer * .24f));
        Vector2 heel = root + reach * (back * (.94f + layer * .05f) + side * (.37f + layer * .10f));
        Vector2 footCrease = Vector2.Lerp(heel, tipGround, .44f);
        ground.Poly(Shadow, opacity * .52f, root, shoulderGround, tipGround, footCrease, heel);

        // 内翼有更高的帆肩，外翼沿地影把下层展开，装住压风时翻出的暗褶。
        float crest = layer == 2 ? .32f : 1.02f - layer * .33f;
        Vector2 shoulder = shoulderGround + Vector2.down * (rise * crest * Lerp(1f, .78f, fold));
        Vector2 tip = tipGround + Vector2.down * (rise * crest * Lerp(.65f, .52f, fold));
        Vector2 bow = Vector2.Lerp(shoulder, tip, .48f) + Vector2.down * (rise * crest * .12f);
        Vector2 crease = Vector2.Lerp(bow, footCrease, Lerp(.36f, .65f, fold));
        sails.Poly(Hem, opacity, root, shoulder, bow, tip, footCrease, heel);
        sails.Poly(layer == 0 ? Cloth : DeepCloth, opacity,
            Vector2.Lerp(root, shoulder, .1f), Vector2.Lerp(shoulder, heel, .07f), bow, tip, crease);
        sails.Poly(Pleat, opacity, root, crease, tip, footCrease, heel);
        sails.Bar(shoulder, bow, 1.65f + pressure, Edge, opacity);
        sails.Bar(bow, tip, 1.25f + pressure, Edge, opacity * .89f);
        sails.Bar(root, shoulder, 1.20f, DeepCloth, opacity);

        int ribs = Clamp(CeilToInt(reach / 17f), 1, 7);
        for (int rib = 1; rib <= ribs; rib++)
        {
            float at = rib / (ribs + 1f);
            Vector2 hem = Vector2.Lerp(shoulder, tip, at);
            Vector2 seam = Vector2.Lerp(crease, heel, at);
            sails.Bar(hem, seam, .80f, layer == 0 ? Pleat : Edge, opacity * Lerp(.42f, .83f, fold));
        }
    }

    /// <summary>回收两张画布，让收尽的帆影随施放一起退出。</summary>
    public void Dispose()
    {
        sails.Dispose();
        ground.Dispose();
    }
}
