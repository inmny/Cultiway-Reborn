using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画短水滴的深背、亮肩，以及触身后相连的两片水膜。</summary>
internal sealed class ManaDewDrawing : IDisposable
{
    /// <summary>每格像素数、画布宽高以及实际露尖在画布上的位置。</summary>
    private const int Density = 16, Size = 40;
    private const int CanopySize = 672;
    private readonly Vector2 center;

    /// <summary>轮廓、厚水、翻开的水面、浅青亮肩和最亮的一小块反光。</summary>
    private const string Edge = "#102D50", Deep = "#1B4978", Water = "#287CA6",
        Glass = "#4DBCD1", Shoulder = "#85DFE1", Glint = "#CEFAF0";

    /// <summary>后一层承载投影和远侧水膜，前一层承载露滴和贴身的近侧水膜。</summary>
    private readonly PixelWorldCanvas back, front;

    /// <summary>给本次施放准备两张随结束一起回收的画布。</summary>
    /// <param name="root">当前世界的施放画层根。</param>
    /// <param name="grand">是否需要容纳远景水膜。</param>
    internal ManaDewDrawing(Transform root, bool grand)
    {
        int size = grand ? CanopySize : Size;
        center = Vector2.one * (size * .5f);
        back = new PixelWorldCanvas(root, "润息 · 水背", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        front = new PixelWorldCanvas(root, "润息 · 露肩", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>沿露尖的实际运动画一枚短实滴，下坠时拉长，临身时压扁翻肩。</summary>
    /// <param name="tip">露尖在实际地图上的位置和高度。</param>
    /// <param name="projected">露尖对应的原版显示位置。</param>
    /// <param name="heading">露尖在画布上的实际行进方向。</param>
    /// <param name="gather">掌前聚拢进度。</param>
    /// <param name="travel">离手后沿短弧前进的进度。</param>
    /// <param name="fade">空收时的收束进度。</param>
    /// <param name="sizeScale">露滴随时间生长到当前的大小。</param>
    internal void DrawDew(Vector3 tip, Vector2 projected, Vector2 heading, float gather, float travel, float fade,
        float sizeScale)
    {
        back.Place(tip, false);
        front.Place(projected, false);
        back.Clear();
        front.Clear();

        float size = Lerp(.37f, 1f, PixelMotion.EaseOut(gather)) * Lerp(1f, .38f, fade) * sizeScale;
        float opacity = Lerp(.62f, 1f, gather) * (1f - fade);
        float fold = InverseLerp(.68f, .98f, travel);
        float stretch = InverseLerp(.32f, .72f, travel);
        float length = (7.1f + 2.8f * stretch - 3.3f * fold) * size;
        float width = (3.5f - .65f * stretch + 1.55f * fold) * size;
        Vector2 across = new(-heading.y, heading.x);
        Vector2 nose = center - heading * (1.7f * fade) + Vector2.down * (3f * fade);
        Vector2 At(float along, float cross) => nose - heading * (along * length) + across * (cross * width);

        back.Disc(center, 3.2f * size, 1.35f * size, Edge, opacity * Lerp(.36f, .17f, Clamp01(tip.z)));
        front.Poly(Edge, opacity, At(0f, .04f), At(.14f, -.63f), At(.38f, -1f), At(.65f, -.88f),
            At(.86f, -.48f), At(1f, .08f - .24f * fold), At(.75f, .45f), At(.51f, .78f), At(.24f, .74f));
        front.Poly(Deep, opacity, At(.08f, .05f), At(.26f, -.64f), At(.53f, -.77f), At(.91f, .03f),
            At(.65f, .33f), At(.47f, .62f), At(.23f, .53f));
        front.Poly(Water, opacity, At(.05f, .09f), At(.23f, -.60f), At(.43f, -.82f),
            At(.71f - .15f * fold, -.57f), At(.60f, -.18f), At(.33f, .19f + .19f * fold), At(.15f, .34f));
        front.Poly(Glass, opacity, At(.10f, -.03f), At(.27f, -.63f), At(.44f, -.70f),
            At(.52f - .12f * fold, -.41f), At(.34f, -.12f + .23f * fold), At(.20f, .08f));
        front.Bar(At(.23f, -.36f), At(.39f - .07f * fold, -.58f + .24f * fold), .72f * size,
            Shoulder, opacity);
        front.Bar(At(.16f, .23f), At(.40f, .49f), .6f * size, Glass, opacity * fold);
        float ribs = Clamp01(sizeScale - 1f) * opacity;
        if (ribs > 0f)
        {
            front.Bar(At(.40f, -.14f), At(.56f, -.34f), size, Glass, ribs);
            front.Bar(At(.55f, -.12f), At(.72f, -.25f), .62f * size, Glint, ribs * stretch);
        }
        back.Publish();
        front.Publish();
    }

    /// <summary>从触点翻开相连的两片短水膜，亮面偏向实际身侧，再错时变窄。</summary>
    /// <param name="projected">首次触身位置在原版画面上的落点。</param>
    /// <param name="side">按实际来向选定的身侧。</param>
    /// <param name="progress">从实际接触开始的收势进度。</param>
    internal void DrawContact(Vector2 projected, float side, float progress)
    {
        back.Place(projected, false);
        front.Place(projected, false);
        back.Clear();
        front.Clear();

        float turn = PixelMotion.EaseOut(InverseLerp(0f, .51f, progress));
        float nearClose = InverseLerp(.39f, 1f, progress);
        float farClose = InverseLerp(.24f, .84f, progress);
        Vector2 seam = center + new Vector2(side * (1f + 1.8f * turn), 1.05f * nearClose);
        Vector2 farLip = new Vector2(side * Lerp(-.94f, -.64f, turn), Lerp(-.32f, -.77f, turn)).normalized;
        Vector2 nearLip = new Vector2(side * Lerp(-.86f, .99f, turn), Lerp(.51f, .24f, turn)).normalized;
        DrawFilm(back, seam, farLip, Lerp(6.4f, 8.2f, turn) * Lerp(1f, .22f, farClose),
            Lerp(2.35f, .64f, farClose), 1f - farClose, .36f + .36f * turn, false, side);
        DrawFilm(front, seam, nearLip, Lerp(5.7f, 7.6f, turn) * Lerp(1f, .18f, nearClose),
            Lerp(2.5f, .63f, nearClose), 1f - nearClose, .23f + .56f * turn, true, side);

        if (progress < .62f)
        {
            float join = 1f - InverseLerp(.28f, .62f, progress);
            front.Bar(center, seam, Lerp(1.38f, .53f, turn), Deep, join);
            front.Box(seam.x - .85f, seam.y - .8f, 1.7f, 1.45f, Shoulder, join);
        }

        back.Publish();
        front.Publish();
    }

    /// <summary>实补后，触点两侧翻开水幕；地面的水影先铺横向，上卷的厚边再升离地面。</summary>
    /// <param name="tip">用于地面水影的实际触点。</param>
    /// <param name="projected">触点在人物画面中的位置。</param>
    /// <param name="side">实际来向决定靠人物哪一侧先翻。</param>
    /// <param name="size">当前增长倍率。</param>
    /// <param name="progress">触身以来的收势进度。</param>
    internal void DrawCanopy(Vector3 tip, Vector2 projected, float side, float size, float progress)
    {
        back.Place(tip, false);
        front.Place(projected, false);
        back.Clear();
        front.Clear();

        float reach = size * Lerp(.12f, 1f, PixelMotion.EaseOut(InverseLerp(0f, .32f, progress)));
        float settle = SmoothStep(0f, 1f, InverseLerp(.55f, 1f, progress));
        float alpha = 1f - settle;
        back.Disc(center, 12.8f * reach, 3.8f * reach, Edge, .68f * alpha);
        back.Disc(center + Vector2.up * reach, 10.7f * reach, 1.45f * reach, Water, .76f * alpha);
        back.Bar(center - Vector2.right * 9.8f * reach, center + Vector2.right * 9.8f * reach,
            .16f * reach, Shoulder, .65f * alpha);
        for (int wing = 0; wing < 2; wing++)
        {
            float turn = PixelMotion.EaseOut(InverseLerp(wing * .12f, .46f + wing * .1f, progress));
            float lateral = reach * Lerp(3.2f, 12.2f, turn) * Lerp(1f, .62f, settle);
            float lift = reach * Lerp(2.2f, 10.8f - wing * 4.4f, turn) * Lerp(1f, .08f, settle);
            float sign = side * (wing == 0 ? 1f : -1f);
            Vector2 At(float x, float y) => center + new Vector2(sign * lateral * x, lift * y);
            front.Poly(Edge, alpha, At(0f, 0f), At(.16f, .42f), At(.45f, .87f), At(.69f, 1f),
                At(.88f, .86f), At(1f, .62f), At(.82f, .59f), At(.61f, .67f), At(.34f, .45f), At(.12f, -.08f));
            front.Poly(wing == 0 ? Water : Deep, alpha, At(.09f, .13f), At(.48f, .82f), At(.68f, .93f),
                At(.85f, .80f), At(.93f, .66f), At(.81f, .64f), At(.60f, .75f), At(.32f, .47f));
            front.Bar(At(.55f, .86f), At(.71f, .95f), .48f * reach, Shoulder, alpha * turn);
            front.Bar(At(.71f, .95f), At(.87f, .78f), .38f * reach, Glint, alpha * turn);
            front.Bar(At(.22f, .37f), At(.49f, .69f), .39f * reach, Glass, alpha);
            front.Poly(Glass, .83f * alpha * turn, At(.29f, .49f), At(.51f, .79f), At(.69f, .90f),
                At(.84f, .78f), At(.68f, .81f), At(.54f, .70f));
            front.Poly(Deep, .76f * alpha, At(.08f, .08f), At(.35f, .43f), At(.60f, .66f),
                At(.80f, .59f), At(.58f, .54f), At(.35f, .30f));
            for (int drop = 0; drop < 4; drop++)
            {
                float drain = InverseLerp(.22f + .06f * drop, .85f, progress);
                float x = .47f + .12f * drop;
                Vector2 splash = At(x, (1f - drain * drain) * (.86f - .08f * drop));
                float bead = (.28f + .09f * (drop % 2)) * reach;
                front.Disc(splash, bead, bead * (1.25f + drain), Shoulder, turn * alpha);
            }
        }
        back.Publish();
        front.Publish();
    }

    /// <summary>画一段有厚背的弯水膜，让反光沿卷边由膜根移到外侧。</summary>
    /// <param name="layer">水膜所在的前后画层。</param>
    /// <param name="seam">两片相连的实际触点附近。</param>
    /// <param name="axis">水膜从接缝翻开的方向。</param>
    /// <param name="length">当前长度。</param>
    /// <param name="width">当前半宽。</param>
    /// <param name="alpha">这片水膜的可见程度。</param>
    /// <param name="shine">亮面沿卷边行进的进度。</param>
    /// <param name="near">是否为有较亮迎光面的近片。</param>
    /// <param name="side">人物所在一侧的画面方向。</param>
    private static void DrawFilm(PixelWorldCanvas layer, Vector2 seam, Vector2 axis, float length, float width,
        float alpha, float shine, bool near, float side)
    {
        Vector2 rib = new(-axis.y * side, axis.x * side);
        Vector2 At(float along, float across) => seam + axis * (along * length) + rib * (across * width);
        layer.Poly(Edge, alpha, At(-.15f, -.40f), At(.20f, -.91f), At(.51f, -1.13f), At(.81f, -.72f),
            At(1f, .05f), At(.82f, .61f), At(.52f, .55f), At(.34f, .24f), At(-.10f, .44f));
        layer.Poly(near ? Water : Deep, alpha, At(-.03f, -.13f), At(.23f, -.63f), At(.51f, -.94f),
            At(.80f, -.47f), At(.92f, .09f), At(.63f, .30f), At(.42f, -.10f), At(.04f, .25f));
        layer.Poly(near ? Glass : Water, alpha, At(.16f, -.22f), At(.44f, -.81f), At(.60f, -.75f),
            At(.81f, -.34f), At(.60f, -.40f), At(.43f, -.37f));
        layer.Bar(At(shine - .19f, -.43f), At(shine, -.68f + .39f * shine), near ? .76f : .57f,
            near && shine < .68f ? Glint : Shoulder, alpha);
    }

    /// <summary>本次施放结束后释放前后两层。</summary>
    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }
}
