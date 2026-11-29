using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>每个真实脚点掀起一横片裂甲。相邻阵位的投影相接，错拍翻起的断面保留各自的生效点。</summary>
internal sealed class ArmorFadeGrandDrawing : IDisposable
{
    /// <summary>以脚点为原点的像素密度和画布大小。</summary>
    private const int Density = 8, Width = 224, Height = 160;
    /// <summary>地面投影和人物后方的翻折面。</summary>
    private readonly PixelWorldCanvas ground, raised;

    /// <summary>建立巨相的地面与立面画布。</summary>
    /// <param name="parent">本次蚀甲的根物件。</param>
    internal ArmorFadeGrandDrawing(Transform parent)
    {
        ground = new PixelWorldCanvas(parent, "蚀甲巨相 · 连甲影", RenderSortingLayerNames.Objects_4, -107, Width, Height, Density);
        raised = new PixelWorldCanvas(parent, "蚀甲巨相 · 横裂面", RenderSortingLayerNames.Objects_4, -64, Width, Height, Density);
    }

    /// <summary>暗甲从脚边展宽，先形成投影与折痕。确认破甲后，裂纹才从脚点推到两边。</summary>
    /// <param name="foot">实际受术者脚点和离地高度。</param>
    /// <param name="side">原术靠近受术者的身侧。</param>
    /// <param name="scale">词条在当前时刻给出的巨相大小。</param>
    /// <param name="rise">实际折起的进度。</param>
    /// <param name="statusAge">确认破甲后的时间，负值表示尚未生效。</param>
    /// <param name="retract">实际收影的进度。</param>
    internal void Draw(Vector3 foot, float side, float scale, float rise, float statusAge, float retract)
    {
        ground.Place(foot, false);
        raised.Place((Vector2)foot + Vector2.up * foot.z, false);
        ground.Clear();
        raised.Clear();
        Vector2 centre = new(Width * .5f, Height * .5f);
        float close = SmoothStep(0f, 1f, retract);
        float scaleProgress = InverseLerp(1f, 8f, scale);
        float settle = InverseLerp(.36f, .98f, statusAge);
        float fold = SmoothStep(0f, 1f, rise) * (1f - close) * Lerp(1f, .64f, settle);
        float spread = Lerp(1f, .14f, close) * Lerp(1f, .75f, settle);
        float halfSpan = Density * Lerp(.44f, 11.8f, scaleProgress) * spread;
        float depth = Density * Lerp(.13f, 1.6f, Sqrt(scaleProgress)) * spread;
        float lift = Density * Lerp(.32f, 7.1f, scaleProgress) * fold;
        float opacity = (1f - close) * Lerp(.99f, .69f, settle);
        float fracture = SmoothStep(0f, 1f, InverseLerp(0f, .31f, statusAge));
        float spark = (1f - InverseLerp(.46f, .88f, statusAge)) * (1f - close);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            float span = halfSpan * (wing == side ? 1.04f : .88f);
            Vector2 At(float x, float y) => centre + new Vector2(wing * span * x, y);
            ground.Poly("#271638", opacity * .82f, At(0f, -depth), At(.44f, -depth * 1.12f),
                At(.91f, -depth * .56f), At(1f, depth * .12f), At(.75f, depth * .81f),
                At(.25f, depth * .94f), At(0f, depth));
            ground.Poly("#69437f", opacity * .74f, At(0f, depth * .19f), At(.42f, -depth * .72f),
                At(.91f, -depth * .56f), At(.73f, depth * .43f), At(.18f, depth * .79f), At(0f, depth * .75f));

            if (fold <= 0f) continue;
            float opening = depth * fracture * (wing == side ? 1.14f : .72f);
            Vector2 root = At(0f, opening * .16f + depth * .12f);
            Vector2 elbow = At(.34f, -lift * .51f - depth * .35f + opening * .3f);
            Vector2 crest = At(.71f, -lift - depth * .28f + opening * .48f);
            Vector2 edge = At(.99f, -lift * .56f - depth * .18f + opening * .7f);
            Vector2 heel = At(.78f, -lift * .18f + depth * .61f + opening);
            Vector2 inner = At(.22f, depth * .5f + opening * .73f);
            raised.Poly("#261535", opacity, root, elbow, crest, edge, heel, inner);
            raised.Poly("#925bb2", opacity, root, elbow, crest, edge, At(.58f, -lift * .27f), inner);
            raised.Poly("#d591e2", opacity, elbow, crest, edge, At(.71f, -lift * .62f), At(.49f, -lift * .36f));
            raised.Poly("#573268", opacity, inner, At(.58f, -lift * .27f), edge, heel);
            raised.Bar(elbow, crest, Max(1f, depth * .2f), "#edb9ef", opacity * .94f);
            raised.Bar(crest, edge, Max(1f, depth * .15f), "#bc84cf", opacity * .91f);

            // 裂口从实际脚点穿过低折面，沿片上错位的折痕向外长。
            if (fracture > 0f)
            {
                Vector2 a = At(.27f, -lift * .06f + opening * .38f);
                Vector2 b = At(.56f, -lift * .35f + opening * .42f);
                Vector2 c = At(.76f, -lift * .29f + opening * .60f);
                Vector2 d = At(.99f, -lift * .50f + opening * .73f);
                float seam = Max(1f, depth * .28f);
                DrawCrack(root, a, fracture * 4f, seam, spark);
                DrawCrack(a, b, fracture * 4f - 1f, seam * .83f, spark);
                DrawCrack(b, c, fracture * 4f - 2f, seam * .74f, spark);
                DrawCrack(c, d, fracture * 4f - 3f, seam * .62f, spark);
            }
        }
        ground.Publish();
        raised.Publish();
    }

    /// <summary>画出带厚暗边的亮裂纹，始终从较近折点向远折点增长。</summary>
    /// <param name="from">近折点。</param>
    /// <param name="to">远折点。</param>
    /// <param name="progress">本段裂纹的推进量。</param>
    /// <param name="width">本段裂口宽度。</param>
    /// <param name="opacity">破甲亮面强度。</param>
    private void DrawCrack(Vector2 from, Vector2 to, float progress, float width, float opacity)
    {
        if (progress <= 0f || opacity <= 0f) return;
        Vector2 tip = Vector2.Lerp(from, to, Clamp01(progress));
        raised.Bar(from, tip, width * 1.8f, "#2b163c", opacity);
        raised.Bar(from, tip, width, "#ffe1fa", opacity);
    }

    /// <summary>归还巨相使用的画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        raised.Dispose();
    }
}
