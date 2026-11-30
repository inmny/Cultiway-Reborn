using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.MendArmorDrawing;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两列钢片从来路展开，立起折面，真正解除破甲后沿缝咬合。</summary>
internal sealed partial class MendArmorCast
{
    /// <summary>巨相画稿的边长和每格像素数。</summary>
    private const int GrandSize = 512, GrandDensity = 10;

    /// <summary>放在人物后方的远景钢片画层。</summary>
    private PixelWorldCanvas grand;

    /// <summary>使巨相与当前施放一同回收。</summary>
    private void CreateGrandDrawing() => grand = Own(new PixelWorldCanvas(Root, "补甲 · 钢脊",
        RenderSortingLayerNames.Objects_4, -63, GrandSize, GrandSize, GrandDensity));

    /// <summary>钢片飞行时张开，合缝时逐排扣紧，空收时卸开退场。</summary>
    private void DrawGrand()
    {
        Vector2 centre = new(focus.x, focus.y + focus.z);
        grand.Place(centre, false);
        grand.Clear();
        float scale = Clamp(appearance.At(time, appearance.Seconds), 1f, 12f);
        float travel = TravelProgress;
        float age = time - resolvedAt;
        float gather = SmoothStep(0f, 1f, Clamp01(time / GatherTime));
        float opening = Lerp(.16f, .56f, gather) + .44f * SmoothStep(0f, 1f, travel);
        float alpha = Lerp(.2f, .95f, gather);
        if (resolvedAt >= 0f)
        {
            float settle = Clamp01(age / (removed > 0 ? SettleTime : EmptyTime));
            opening = removed > 0 ? Lerp(1f, .76f, settle) : Lerp(1f, .25f, settle);
            alpha = 1f - SmoothStep(.05f, 1f, InverseLerp(.24f, 1f, settle));
        }

        float span = scale * opening;
        int plates = Clamp(CeilToInt(span * .66f), 2, 8);
        for (int row = plates - 1; row >= 0; row--)
        {
            float position = 2f * row / (plates - 1) - 1f;
            float fold = resolvedAt >= 0f && removed > 0
                ? SmoothStep(0f, 1f, Clamp01((age - .22f * Abs(position)) / .20f)) : 0f;
            DrawGrandPlate(-1f, position, span, fold, alpha);
            DrawGrandPlate(1f, position, span, fold, alpha);
        }
        grand.Publish();
    }

    /// <summary>在每一对钢片上保留暗底、立面与接缝的实色折边。</summary>
    /// <param name="side">钢片所在的一侧。</param>
    /// <param name="position">沿来路排开的比例。</param>
    /// <param name="span">当前张开的尺寸。</param>
    /// <param name="fold">钢片在成功合缝后扣紧的进度。</param>
    /// <param name="alpha">当前可见程度。</param>
    private void DrawGrandPlate(float side, float position, float span, float fold, float alpha)
    {
        float distance = Abs(position);
        float along = span * position * Lerp(1.02f, .79f, fold);
        float width = span * Lerp(.46f, .34f, distance);
        float height = span * Lerp(.67f, .22f, distance) * Lerp(1f, .28f, fold);
        float gap = span * Lerp(.21f, .012f, fold);
        float length = .32f + span * .15f;
        Vector2 inner = GrandPoint(along, side * gap, 0f);
        Vector2 outer = GrandPoint(along - length, side * (gap + width), 0f);
        Vector2 heel = GrandPoint(along - length * 1.52f, side * (gap + width * .55f), 0f);
        Vector2 ridge = GrandPoint(along - length * .84f, side * (gap + width * .64f), height);
        Vector2 lip = GrandPoint(along - length * .18f, side * gap, height * .72f);
        grand.Poly(Edge, alpha, inner, outer, heel, ridge, lip);
        grand.Poly(Steel, alpha, inner, outer, ridge, lip);
        grand.Poly(Face, alpha, lip, ridge, Vector2.Lerp(ridge, outer, .48f),
            Vector2.Lerp(lip, inner, .42f));
        grand.Bar(lip, ridge, 1.65f, Brass, alpha);
        if (fold > .65f)
            grand.Bar(inner, lip, 1.2f, Glint, alpha);
    }

    /// <summary>地面按来向排片，钢面高度沿原版画面的竖向投影。</summary>
    /// <param name="along">顺来向的地面距离。</param>
    /// <param name="across">垂直来向的地面距离。</param>
    /// <param name="height">超过触脚高度的距离。</param>
    private Vector2 GrandPoint(float along, float across, float height)
    {
        Vector2 side = new(-direction.y, direction.x);
        Vector2 offset = (direction * along + side * across + Vector2.up * height) * GrandDensity;
        return new Vector2(GrandSize * .5f + offset.x, GrandSize * .5f - offset.y);
    }
}
