using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>起手处张开几折厚影，沿各自的地面暗褶起立，再逐折叠回地面。</summary>
internal sealed class VeilSelfGrandDrawing : IDisposable
{
    /// <summary>以同一像素密度绘制脚下暗褶和竖起的影幕。</summary>
    private const int Density = 8;
    private const int Folds = 11;
    internal const float FoldTime = .52f;
    private const float MaximumSize = 2.5f;
    private const string Dark = "#251A32", Plum = "#553356", Mauve = "#966889", Clay = "#CA9C89";

    /// <summary>两层共用起手点和每一折的形状。</summary>
    private readonly PixelWorldCanvas ground, curtain;
    private readonly SpellAppearance appearance;
    private readonly Vector2 centre;
    private readonly Vector2 entry;
    private readonly int seed;

    /// <summary>以人物开始藏影的脚点为幕心，分别分配地面和空中的画层。</summary>
    /// <param name="root">本次演出的画根。</param>
    /// <param name="origin">取得隐匿时的实际脚点。</param>
    /// <param name="appearance">影幕最终大小与生长时间。</param>
    /// <param name="seed">每一折的纹路种子。</param>
    internal VeilSelfGrandDrawing(Transform root, Vector2 origin, SpellAppearance appearance, int seed)
    {
        this.appearance = appearance;
        this.seed = seed;
        entry = origin;
        int side = 2 * Mathf.CeilToInt(12f * Density * Mathf.Min(MaximumSize, appearance.Target / 4f));
        centre = Vector2.one * (side * .5f);
        ground = new PixelWorldCanvas(root, "藏影 · 地面暗褶", RenderSortingLayerNames.Objects_4, -108,
            side, side, Density);
        curtain = new PixelWorldCanvas(root, "藏影 · 千褶影幕", RenderSortingLayerNames.EffectsTop_5, 0,
            side, side, Density);
        ground.Place(origin, false);
        curtain.Place(origin, false);
    }

    /// <summary>向两侧展幕，沿真实解除状态的时点开始最后一轮折收。</summary>
    /// <param name="foot">施术者这一拍的实际脚点。</param>
    /// <param name="age">取得隐匿后的世界秒数。</param>
    /// <param name="returnAt">实际回现时点，仍隐匿时为负数。</param>
    internal void Draw(Vector2 foot, float age, float returnAt)
    {
        ground.Clear();
        curtain.Clear();
        float size = Mathf.Min(MaximumSize, appearance.At(age, appearance.Seconds) / 4f) * Density;
        Vector2 drift = Vector2.ClampMagnitude((foot - entry) * (.55f * Density), size * 2f);
        for (int index = 0; index < Folds; index++)
        {
            float lateral = index - (Folds - 1) * .5f;
            float distance = Mathf.Abs(lateral);
            float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.045f * distance, .42f + .088f * distance, age));
            float close = returnAt < 0f ? 0f : Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.045f * (5f - distance), FoldTime - .032f * distance, age - returnAt));
            if (open <= 0f || close >= 1f) continue;

            float jagged = PixelMotion.Noise(seed, index * 13);
            float half = size * (1.03f + .19f * jagged) * open;
            float curl = Mathf.Sin(age * 5f + index * .71f) * .21f;
            float height = size * (4.25f + 1.5f * jagged - .24f * distance + curl) * open * (1f - close);
            Vector2 root = centre + drift + size * open * new Vector2(1.62f * lateral * (1f - close * .55f),
                -.095f * lateral * lateral + .27f * (index % 2));
            DrawFold(root, half, height, size, lateral, close, open);
        }
        ground.Publish();
        curtain.Publish();
    }

    /// <summary>同一个折口在地面留下宽暗纹，竖面折成两片错开的厚色面。</summary>
    /// <param name="root">该折的地面接点。</param>
    /// <param name="half">该折的半宽，单位为像素。</param>
    /// <param name="height">这一拍展开的可见高度，单位为像素。</param>
    /// <param name="size">场面当前的生长尺寸，单位为像素。</param>
    /// <param name="lateral">从中央数开的横向位置。</param>
    /// <param name="close">向地面收拢的进度。</param>
    /// <param name="open">展开进度。</param>
    private void DrawFold(Vector2 root, float half, float height, float size, float lateral, float close, float open)
    {
        float alpha = open * (1f - close);
        float slant = Mathf.Sign(lateral == 0f ? 1f : lateral);
        Vector2 lip = root + new Vector2(.64f * half * slant, size * (1.05f + .32f * close));
        Vector2 left = root + new Vector2(-half, .18f * size);
        Vector2 right = root + new Vector2(half, -.24f * size);
        Vector2 ridge = root + new Vector2(half * slant * .12f, -height);
        Vector2 outer = ridge + new Vector2(half * .65f * slant, height * .32f);
        Vector2 inner = ridge + new Vector2(-half * .56f * slant, height * .24f);

        ground.Poly(Dark, .78f * alpha, left, root - Vector2.up * size * .58f, right, lip);
        ground.Bar(root, lip, Mathf.Max(1f, half * .16f), Clay, .52f * alpha);
        curtain.Poly(Dark, .96f * alpha, left, inner, ridge, outer, right, root + Vector2.up * half * .32f);
        curtain.Poly(Plum, .94f * alpha, root, inner + Vector2.up * half * .12f, ridge, outer, right);
        curtain.Poly(Mauve, .91f * alpha, root, ridge, outer, root + new Vector2(half * .61f * slant, -height * .39f));
        curtain.Bar(Vector2.Lerp(root, ridge, .48f), Vector2.Lerp(root, ridge, .94f),
            Mathf.Max(1f, half * .08f), Clay, .78f * alpha);
        for (int stitch = 1; stitch <= 3; stitch++)
        {
            Vector2 seam = Vector2.Lerp(root, ridge, .22f * stitch);
            curtain.Bar(seam, seam + new Vector2(half * .42f * slant, -height * .075f), 1f, Dark, .61f * alpha);
        }
    }

    /// <summary>退出藏影演出时归还两张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        curtain.Dispose();
    }
}
