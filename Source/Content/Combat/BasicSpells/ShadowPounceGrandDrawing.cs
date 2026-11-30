using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>四瓣巨影沿地面分开，随后沿各自的折棱立起并压回影心。</summary>
internal sealed class ShadowPounceGrandDrawing : IDisposable
{
    /// <summary>保持原版像素密度，每瓣分成七段，折边在相邻段相接。</summary>
    private const int Density = 10, Panels = 7;

    /// <summary>影根、深折面、朝外的折面、折脊和压合亮口。</summary>
    private const string Edge = "#171326", Shade = "#2e2347", Face = "#69528a",
        Rim = "#af93ca", Flash = "#e3c6ef";

    /// <summary>地面在角色脚下，只有朝向镜头的立面在角色前方。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>画布中心与实际作用半径，单位为像素。</summary>
    private readonly Vector2 foot;
    private readonly float span;

    /// <summary>从原点舒展的实际离地生长曲线。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>创建脚下和人物前方的两张画布。</summary>
    /// <param name="root">施放所属的世界根。</param>
    /// <param name="centre">本阵位实际锁定的地面点。</param>
    /// <param name="radius">真实伤害半径。</param>
    /// <param name="appearance">外观倍率和增长时长。</param>
    internal ShadowPounceGrandDrawing(Transform root, Vector2 centre, float radius, SpellAppearance appearance)
    {
        span = radius * Density;
        this.appearance = appearance;
        int half = CeilToInt(span + 8f * CrestScale(appearance.Target) + 6f);
        foot = Vector2.one * half;
        ground = new PixelWorldCanvas(root, "蚀影 · 影根", RenderSortingLayerNames.Objects_4, -107,
            half * 2, half * 2, Density);
        front = new PixelWorldCanvas(root, "蚀影 · 叠幕", RenderSortingLayerNames.EffectsTop_5, 1,
            half * 2, half * 2, Density);
        Place(centre);
    }

    internal void Place(Vector3 centre)
    {
        ground.Place(centre, false);
        front.Place((Vector2)centre + Vector2.up * centre.z, false);
    }

    /// <summary>按设定倍率计算折棱的离地尺度，最多展开十倍高度。</summary>
    /// <param name="factor">当前外观倍率。</param>
    private static float CrestScale(float factor) => Clamp(factor, 1f, 10f);

    /// <summary>从实际影心露底，沿四周亮出外沿，再立幕、合拢、散回。</summary>
    /// <param name="time">从本次起手起经过的秒数。</param>
    /// <param name="age">从本次实际合拢起经过的秒数，预警时为负。</param>
    internal void Draw(float time, float age)
    {
        ground.Clear();
        front.Clear();
        float spread = SmoothStep(.13f, 1f, InverseLerp(0f, ShadowPounceCast.RiseAt, time));
        float close = age < 0f ? InverseLerp(ShadowPounceCast.RiseAt, ShadowPounceCast.CloseAt, time) : 1f;
        float crest = CrestScale(appearance.At(time, appearance.Seconds));
        for (int petal = 0; petal < 4; petal++)
        {
            float fold = InverseLerp(petal * .055f, 1f, close);
            float peel = InverseLerp(ShadowPounceCast.PeelAfter + petal * .022f, ShadowPounceCast.FadeAfter, age);
            DrawPetal(petal, spread, fold, peel, crest, age);
        }
        ground.Publish();
        front.Publish();
    }

    /// <summary>沿同一条弧铺开暗根和压合亮口，每段折棱各有高低。</summary>
    /// <param name="petal">从东南面开始排列的瓣号。</param>
    /// <param name="spread">影根向外铺开的进度。</param>
    /// <param name="fold">从外缘向中心压合的进度。</param>
    /// <param name="peel">贴地散回的进度。</param>
    /// <param name="crest">折棱高度倍率。</param>
    /// <param name="age">合拢后经过的秒数，预警时为负。</param>
    private void DrawPetal(int petal, float spread, float fold, float peel, float crest, float age)
    {
        float opacity = 1f - SmoothStep(0f, 1f, peel);
        if (opacity <= 0f) return;
        float rootRadius = span * Lerp(spread * .97f, .29f, peel);
        float lipRadius = span * Lerp(spread * Lerp(.70f, .09f, fold * fold), .20f, peel);
        float drop = SmoothStep(0f, 1f, InverseLerp(0f, .20f + petal * .018f, age));
        float height = (Sin(fold * PI * .78f) * 7f + fold) * crest * (1f - drop);
        float axis = (.25f + petal * .5f) * PI;
        PixelWorldCanvas layer = Sin(axis) > 0f && height > 2f ? front : ground;
        Vector2 previousRoot = default, previousLip = default, previousRidge = default;
        for (int panel = 0; panel <= Panels; panel++)
        {
            float at = panel / (float)Panels;
            float angle = axis + (at - .5f) * (1.13f + petal * .078f);
            Vector2 ray = new(Cos(angle), Sin(angle));
            float edge = Sin(at * PI);
            float creaseHeight = height * Lerp(.12f, 1f, edge) * (panel % 2 == 0 ? .78f : 1f);
            Vector2 root = foot + ray * rootRadius;
            Vector2 lip = foot + ray * lipRadius;
            Vector2 ridge = Vector2.Lerp(root, lip, .58f) + Vector2.down * creaseHeight;
            if (panel > 0)
            {
                if (fold < .6f)
                {
                    float vein = opacity * (1f - InverseLerp(.24f, .6f, fold));
                    Vector2 rootMiddle = Vector2.Lerp(previousRoot, root, .5f);
                    Vector2 hinge = Vector2.Lerp(foot, rootMiddle, .42f);
                    Vector2 shoulder = Vector2.Lerp(previousLip, lip, .5f);
                    ground.Poly(Shade, vein * .72f, foot, hinge + (lip - previousLip) * .27f,
                        shoulder, hinge - (lip - previousLip) * .27f);
                    if (panel % 2 == 0)
                        ground.Bar(hinge, shoulder, .75f, Rim, vein * .53f);
                }
                ground.Poly(Edge, opacity * .86f, previousRoot, root, lip, previousLip);
                layer.Poly(Shade, opacity, previousRoot, root, ridge, previousRidge);
                layer.Poly(panel % 2 == 0 ? Face : Shade, opacity, previousRidge, ridge, lip, previousLip);
                if (height > 3f)
                {
                    layer.Bar(previousRidge, ridge, .85f, Rim, opacity * .78f);
                    layer.Bar(ridge, lip, .55f, Rim, opacity * .42f);
                }
                if (age is >= 0f and < .16f)
                    front.Bar(previousLip, lip, 1.7f, Flash, 1f - age / .16f);
            }
            (previousRoot, previousLip, previousRidge) = (root, lip, ridge);
        }
    }

    /// <summary>释放两张临时画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
