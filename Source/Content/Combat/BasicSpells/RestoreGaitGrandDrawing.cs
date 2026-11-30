using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.RestoreGaitDrawing;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把续步的双折带展开成有脚影、立面与折痕的暖金护跟长带。</summary>
internal sealed partial class RestoreGaitCast
{
    /// <summary>远景留出两侧铺展与竖面翻起的画幅。</summary>
    private const int GrandSize = 320, GrandDensity = 10, GrandSections = 5;

    /// <summary>分别限制折带的横向展开和竖面大小。</summary>
    private const float MaxGrandReach = 8.6f, MaxRidgeReach = 6.2f;

    /// <summary>远侧折带和投影用后景，近侧折带用前景。</summary>
    private void CreateGrandDrawing()
    {
        back = Own(new PixelWorldCanvas(Root, "续步巨相 · 跟后", RenderSortingLayerNames.Objects_4, -62,
            GrandSize, GrandSize, GrandDensity));
        front = Own(new PixelWorldCanvas(Root, "续步巨相 · 跟前", RenderSortingLayerNames.EffectsTop_5, 1,
            GrandSize, GrandSize, GrandDensity));
    }

    /// <summary>先贴地铺宽，再逐节立起，向脚跟压合后把立面卷回地面。</summary>
    private void DrawGrand()
    {
        Vector2 anchor = new(Round(heel.x * GrandDensity) / GrandDensity,
            Round(heel.y * GrandDensity) / GrandDensity);
        back.Place(anchor, false);
        front.Place(anchor, false);
        back.Clear();
        front.Clear();

        float reach = Min(MaxGrandReach, appearance.At(Min(time, ContactTime), appearance.Seconds));
        float retreat = settledAt < 0f ? 0f : Clamp01((time - settledAt) / RetreatTime);
        if (settledAt < 0f) DrawGroundFeed(anchor);
        DrawGrandFold(back, -1f, closing, retreat, reach);
        DrawGrandFold(front, 1f, Clamp01((closing - .12f) / .88f), retreat, reach);
        back.Publish();
        front.Publish();
    }

    /// <summary>从施术者实际脚点铺出短暂的地面送带线。</summary>
    /// <param name="anchor">画布在地图上的脚跟中心。</param>
    private void DrawGroundFeed(Vector2 anchor)
    {
        Vector2 delta = (Vector2)Source.current_position - anchor;
        Vector2 centre = Vector2.one * (GrandSize * .5f);
        Vector2 source = centre + new Vector2(delta.x, -delta.y) * GrandDensity;
        float feed = SmoothStep(0f, 1f, closing * 3f);
        if (feed <= 0f) return;
        Vector2 tip = Vector2.Lerp(source, centre, feed);
        float ink = 1f - SmoothStep(.15f, .96f, closing);
        Vector2 across = new Vector2(-delta.y, -delta.x).normalized * (2f + 2.8f * feed);
        back.Poly(Edge, ink * .82f, source - across * .6f, source + across * .6f,
            tip + across, tip - across);
        back.Bar(source, tip, 1.8f, Gold, ink);
    }

    /// <summary>用同一组折面端点画实体、暗褶和分段脚影，合拢只发生在受术者脚跟附近。</summary>
    /// <param name="layer">折带所在的远层或近层。</param>
    /// <param name="side">折带从脚跟哪侧展开。</param>
    /// <param name="close">从铺地到合拢的进度。</param>
    /// <param name="retreat">结算后逐节卷回的进度。</param>
    /// <param name="reach">当前画法的幅度。</param>
    private void DrawGrandFold(PixelWorldCanvas layer, float side, float close, float retreat, float reach)
    {
        float run = reach * Lerp(.48f, 1.35f, SmoothStep(0f, 1f, close * 2.4f));
        float gap = reach * Lerp(.36f, .018f, SmoothStep(0f, 1f, close));
        float level = side > 0f ? -.85f : .65f;
        float ridgeReach = Min(reach, MaxRidgeReach);
        float loft = Sin(PI * close * .73f) * ridgeReach * (side > 0f ? .83f : 1.10f);
        float flash = restored ? 1f - InverseLerp(.03f, .16f, time - settledAt) : 0f;
        for (int section = GrandSections - 1; section >= 0; section--)
        {
            float start = (float)section / GrandSections;
            float end = (float)(section + 1) / GrandSections;
            float roll = InverseLerp(start * .43f, .56f + start * .50f, retreat);
            float ink = InverseLerp(start * .10f, .14f + start * .25f, close) * (1f - roll);
            if (ink <= 0f) continue;

            float inner = gap + run * start + roll * .25f;
            float outer = gap + run * end - roll * run * .17f;
            if (outer <= inner) continue;

            float nearDeck = ridgeReach * (.15f + .21f * Sin(PI * start));
            float farDeck = ridgeReach * (.15f + .21f * Sin(PI * end));
            float lifted = heel.z * (1f - roll);
            Vector2 near = GrandPoint(side * inner, level * start, lifted);
            Vector2 far = GrandPoint(side * outer, level * end, lifted);
            Vector2 nearCrest = GrandPoint(side * inner, level * start + nearDeck * .25f,
                lifted + Crest(start, loft, retreat));
            Vector2 farCrest = GrandPoint(side * outer, level * end + farDeck * .25f,
                lifted + Crest(end, loft, retreat));
            Vector2 nearHem = GrandPoint(side * inner, level * start - nearDeck, lifted);
            Vector2 farHem = GrandPoint(side * outer, level * end - farDeck, lifted);

            back.Poly(Edge, ink * .42f,
                GrandPoint(side * inner, level * start + nearDeck * .48f, 0f),
                GrandPoint(side * outer, level * end + farDeck * .48f, 0f),
                GrandPoint(side * outer, level * end - farDeck * 1.34f, 0f),
                GrandPoint(side * inner, level * start - nearDeck * 1.34f, 0f));
            layer.Poly(Edge, ink, nearCrest, farCrest, farHem, nearHem);
            layer.Poly(Fold, ink, near, far, farHem, nearHem);
            layer.Poly(Gold, ink, nearCrest, farCrest, far, near);
            layer.Poly(Fold, ink, nearCrest, Vector2.Lerp(nearCrest, farCrest, .24f), far, near);
            layer.Bar(nearCrest, farCrest, Lerp(1.15f, 1.8f, flash), White, ink * .92f);
            layer.Bar(Vector2.Lerp(near, nearCrest, .23f), Vector2.Lerp(near, nearCrest, .82f),
                1.05f, Edge, ink * .80f);
            Vector2 stitch = Vector2.Lerp(Vector2.Lerp(near, far, .62f), Vector2.Lerp(nearCrest, farCrest, .62f), .37f);
            if (section > 0) layer.Bar(stitch, stitch + new Vector2(side * facing * 3f, -3f), .9f, White, ink * .85f);
            if (section == 0 && flash > 0f)
                layer.Bar(GrandPoint(0f, 0f, heel.z), Vector2.Lerp(near, nearCrest, .52f), 2.15f, Glint, flash);
        }
    }

    /// <summary>相邻的立面共用一条连续折脊，收势向外逐节伏下。</summary>
    /// <param name="along">从跟内到带梢的位置。</param>
    /// <param name="loft">本拍折脊的最高位置。</param>
    /// <param name="retreat">结算后的卷收进度。</param>
    private static float Crest(float along, float loft, float retreat) =>
        loft * Sin(PI * (along * .86f + .025f)) * (1f - InverseLerp(along * .43f, .56f + along * .50f, retreat));

    /// <summary>把受术者脚跟附近的平面位置和离地高度投到画布。</summary>
    /// <param name="across">沿脚跟与脚尖的地面方向。</param>
    /// <param name="ground">离脚跟地面的前后距离。</param>
    /// <param name="height">原版俯视画面里的离地高度。</param>
    private Vector2 GrandPoint(float across, float ground, float height) =>
        new(GrandSize * .5f + across * GrandDensity * facing, GrandSize * .5f - (ground + height) * GrandDensity);
}
