using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在整身背后画两片沿来风折下的小帆，地面和空中采用各自的原版位置。</summary>
internal sealed class FoldSailDrawing : IDisposable
{
    /// <summary>两张随人物移动的小像素画布。</summary>
    private const int Extent = 56, Density = 16;
    private static readonly Vector2 Center = Vector2.one * (Extent * .5f);
    private readonly PixelWorldCanvas ground, sails;

    /// <summary>暗缝、冷布、折起的亮面、透风边和贴地投影。</summary>
    private const string Hem = "#293D50", FarCloth = "#56798A", Cloth = "#76A7B4",
        Pleat = "#416477", Rim = "#BEDFE0", Gleam = "#E1F2EA", Shadow = "#222B36";

    /// <summary>两层都在原版整身之后。</summary>
    /// <param name="root">共用原版画层的根节点。</param>
    internal FoldSailDrawing(Transform root)
    {
        ground = new PixelWorldCanvas(root, "收帆 · 脚下", RenderSortingLayerNames.EffectsBack_3, -24,
            Extent, Extent, Density);
        sails = new PixelWorldCanvas(root, "收帆 · 双帆", RenderSortingLayerNames.EffectsBack_3, -23,
            Extent, Extent, Density);
    }

    /// <summary>帆片先露出鼓起的布面，再错时沿反向压平和收走。投影随折势变窄。</summary>
    /// <param name="shadowAnchor">原版地影所在的实际平面坐标。</param>
    /// <param name="bodyAnchor">原版人物在画面上的实际脚点。</param>
    /// <param name="height">当前真实离地高度。</param>
    /// <param name="direction">收拢时读到的实际水平滑向。</param>
    /// <param name="size">从完整人物外形读到的尺度。</param>
    /// <param name="fold">收拢进度。</param>
    /// <param name="settle">生效或提前落地之后的退场进度。</param>
    internal void Draw(Vector2 shadowAnchor, Vector2 bodyAnchor, float height, Vector2 direction,
        float size, float fold, float settle)
    {
        ground.Place(shadowAnchor, false);
        sails.Place(bodyAnchor, false);
        ground.Clear();
        sails.Clear();

        Vector2 back = new(-direction.x, direction.y * .55f);
        Vector2 side = new(-direction.y, -direction.x * .13f);
        float pixels = size * Density;
        float fade = 1f - SmoothStep(0f, 1f, settle);
        float tight = SmoothStep(0f, 1f, InverseLerp(.22f, 1f, fold));
        float reach = Lerp(.87f, 1.16f, tight) * Lerp(1f, .58f, settle);

        if (height > 0f)
        {
            Vector2 mark = Center + back * (pixels * reach * .32f);
            ground.Disc(mark, pixels * Lerp(.34f, .20f, tight), pixels * .12f, Shadow,
                fade * Lerp(.46f, .19f, InverseLerp(0f, 2.2f, height)));
        }

        float farFold = SmoothStep(0f, 1f, InverseLerp(.37f, 1f, fold));
        Sail(back, side, pixels, reach * .83f, farFold, settle, fade, true);
        Sail(back, side, pixels, reach, tight, settle, fade, false);
        ground.Publish();
        sails.Publish();
    }

    /// <summary>以弯起的帆肩、凹收的下缘和一条斜折褶画出转过去的布面。</summary>
    /// <param name="back">逆着滑向的屏幕方向。</param>
    /// <param name="side">横跨滑向的屏幕方向。</param>
    /// <param name="pixels">人物身高所占的画布像素。</param>
    /// <param name="reach">帆片向后伸展的程度。</param>
    /// <param name="fold">这一片帆实际折到的程度。</param>
    /// <param name="settle">这次收尾的进度。</param>
    /// <param name="fade">外部薄风边的可见程度。</param>
    /// <param name="far">靠远侧且略晚收折的一片。</param>
    private void Sail(Vector2 back, Vector2 side, float pixels, float reach, float fold, float settle,
        float fade, bool far)
    {
        Vector2 root = Center + pixels * (back * (far ? .32f : .20f) +
            side * (far ? -.30f : .27f) + Vector2.down * (far ? .78f : .26f));
        float lift = Lerp(far ? .43f : .45f, .21f, fold) * Lerp(1f, .54f, settle);
        float billow = (far ? -.32f : .36f) * Lerp(1f, .54f, fold);
        Vector2 At(float sweep, float rise) => root + pixels * (back * (sweep * reach) +
            Vector2.down * (rise * lift) + side * ((rise - sweep * .45f) * billow));

        Vector2 head = At(.08f, .88f);
        Vector2 shoulder = At(.39f, .99f);
        Vector2 tip = At(.83f, Lerp(.58f, .24f, fold));
        Vector2 notch = At(.54f, .31f);
        Vector2 heel = At(.23f, .20f);
        Vector2 crease = At(Lerp(.33f, .42f, fold), .64f);

        if (settle < (far ? .74f : .63f))
        {
            sails.Poly(Hem, 1f, root, head, shoulder, tip, notch, heel);
            sails.Poly(far || settle > .38f ? FarCloth : Cloth, 1f,
                Vector2.Lerp(head, heel, .20f), Vector2.Lerp(shoulder, crease, .23f),
                Vector2.Lerp(tip, crease, .17f), notch, Vector2.Lerp(root, crease, .27f));
            sails.Poly(Pleat, 1f, Vector2.Lerp(root, head, .14f), crease, notch, heel);
        }

        Vector2 edge = Vector2.Lerp(shoulder, tip, Lerp(.28f, .72f, fold));
        sails.Bar(head, shoulder, .57f, Rim, fade);
        sails.Bar(shoulder, edge, .48f, fold > .70f && settle < .20f ? Gleam : Rim, fade);
        sails.Bar(edge, tip + back * (pixels * .11f), .46f, Rim, fade * .53f);
    }

    /// <summary>回收地影和双帆画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        sails.Dispose();
    }
}
