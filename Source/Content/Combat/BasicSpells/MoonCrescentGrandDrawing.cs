using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿伏月的贴地弯带竖起错落的厚折面，再将月棱压回原来的地纹。</summary>
internal sealed class MoonCrescentGrandDrawing : IDisposable
{
    /// <summary>让高处月棱折回地面的世界秒数。</summary>
    internal const float FadeFor = .68f;

    /// <summary>折面的数量和每格像素数。</summary>
    private const int Segments = 40, Density = 10;

    /// <summary>真实弯带、外观和墙面检查。</summary>
    private MoonCrescentShape shape;
    private readonly SpellAppearance appearance;
    private readonly Func<Vector2, bool> isExposed;

    /// <summary>地面和抬升折面分层绘制。每段记录能否在实际地面露出。</summary>
    private readonly PixelWorldCanvas ground, air;
    private readonly bool[] open = new bool[Segments];
    private readonly Vector2 groundMiddle, airMiddle;
    private readonly float layerLift;
    /// <summary>实际扣血的脚点，用来画出合亮时翻起的月片。</summary>
    private readonly List<Vector2> hits = new();

    /// <summary>在确认扣血后留下真实的受击脚点。</summary>
    /// <param name="foot">受击时的地面脚点。</param>
    internal void MarkHit(Vector2 foot) => hits.Add(foot);

    /// <summary>从弯带及最高的月棱计算两层画布的大小。</summary>
    /// <param name="root">本次施放的画根。</param>
    /// <param name="shape">与实际伤害共用的弯带。</param>
    /// <param name="appearance">外观尺寸和增长时间。</param>
    /// <param name="isExposed">地面通路的真实遮挡检查。</param>
    internal MoonCrescentGrandDrawing(Transform root, MoonCrescentShape shape,
        SpellAppearance appearance, Func<Vector2, bool> isExposed)
    {
        this.appearance = appearance;
        this.isExposed = isExposed;
        float reach = MoonCrescentShape.Reach * shape.Scale;
        int size = Mathf.CeilToInt((reach * 2f + 1f) * Density);
        int lift = Mathf.CeilToInt((MaxHeight(Mathf.Max(1f, appearance.Target)) + .5f) * Density);
        groundMiddle = Vector2.one * (size * .5f);
        airMiddle = groundMiddle + Vector2.up * lift;
        ground = new PixelWorldCanvas(root, "伏月 · 月影", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        air = new PixelWorldCanvas(root, "伏月 · 叠月棱", RenderSortingLayerNames.Objects_4, -94, size, size + lift, Density);
        layerLift = lift / (2f * Density);
        Place(shape, 0f);
    }

    internal void Place(MoonCrescentShape next, float height)
    {
        shape = next;
        Vector2 centre = shape.Centre + Vector2.up * height;
        ground.Place(centre, false);
        air.Place(centre + Vector2.up * layerLift, false);
    }

    /// <summary>逐段剪去隔墙或落不到实地的月棱。</summary>
    internal void Refresh()
    {
        for (int i = 0; i < Segments; i++)
        {
            float along = Along(i + .5f);
            open[i] = isExposed(shape.Edge(along, -.7f)) && isExposed(shape.Edge(along, .7f));
        }
    }

    /// <summary>先存地面暗弯，再从两端竖起冷紫厚面，合亮后向地面逐段折回。</summary>
    /// <param name="gather">来自真实起手时钟的进度。</param>
    /// <param name="age">合亮后的世界时间。</param>
    internal void Draw(float gather, float age)
    {
        ground.Clear();
        air.Clear();
        float clock = age < 0f ? gather * MoonCrescentCast.PulseAt : MoonCrescentCast.PulseAt + age;
        float size = Mathf.Max(1f, appearance.At(clock, appearance.Seconds));
        float retreat = Mathf.InverseLerp(.06f, FadeFor, age);
        float fade = 1f - Mathf.SmoothStep(0f, 1f, retreat);
        float flash = age < 0f ? 0f : 1f - Mathf.InverseLerp(.02f, .13f, age);
        for (int i = 0; i < Segments; i++)
        {
            if (!open[i]) continue;
            float left = Along(i), right = Along(i + 1);
            float bend = Mathf.Abs((left + right) * .5f);
            float reached = Mathf.Clamp01((gather - (1f - bend) * .72f) * 4f);
            Vector2 innerLeft = Pixel(left, -1f, groundMiddle), innerRight = Pixel(right, -1f, groundMiddle);
            Vector2 outerLeft = Pixel(left, 1f, groundMiddle), outerRight = Pixel(right, 1f, groundMiddle);
            ground.Poly("#251b39", fade * .92f, innerLeft, innerRight, outerRight, outerLeft);
            ground.Poly("#cdb2ff", fade * (.43f + flash * .53f) * reached,
                innerLeft, innerRight, Vector2.Lerp(innerRight, outerRight, .43f), Vector2.Lerp(innerLeft, outerLeft, .43f));
            if (reached <= 0f || fade <= 0f) continue;

            float foldBack = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(retreat * 1.25f - (1f - bend) * .25f));
            float rise = MaxHeight(size) * foldBack * reached * Mathf.Lerp(1f, .2f, bend * bend);
            Vector2 baseLeft = Pixel(left, -.53f, airMiddle), baseRight = Pixel(right, -.53f, airMiddle);
            Vector2 topLeft = Crest(left, rise), topRight = Crest(right, rise);
            Vector2 foldLeft = Vector2.Lerp(baseLeft, topLeft, .56f), foldRight = Vector2.Lerp(baseRight, topRight, .56f);
            air.Poly("#46266a", fade * .99f, baseLeft, baseRight, foldRight, foldLeft);
            string face = (i / 3) % 2 == 0 ? "#b58de6" : "#8060be";
            air.Poly(face, fade * .99f, foldLeft, foldRight, topRight, topLeft);
            air.Bar(topLeft, topRight, 1.8f + flash * 2.5f, "#f1dbff", fade * (.78f + .21f * flash));
            if (i % 5 == 0)
                air.Bar(baseLeft, topLeft, 1.1f, "#b799dc", fade * .77f);
        }
        DrawHits(size, age);
        ground.Publish();
        air.Publish();
    }

    /// <summary>从实际扣血点翻出三片月屑，升起后各自折回。</summary>
    /// <param name="size">当前外观倍率。</param>
    /// <param name="age">合亮后的世界时间。</param>
    private void DrawHits(float size, float age)
    {
        float progress = Mathf.InverseLerp(0f, .38f, age);
        if (progress >= 1f) return;
        float weight = 1f - progress;
        foreach (Vector2 hit in hits)
        {
            Vector2 offset = hit - shape.Centre;
            Vector2 root = airMiddle + new Vector2(offset.x, -offset.y) * Density;
            for (int shard = -1; shard <= 1; shard++)
            {
                Vector2 tip = root + new Vector2(shard * (1.5f + 7f * progress),
                    -size * (4f + 6f * Mathf.Sin(progress * Mathf.PI)) * (1f - .19f * Mathf.Abs(shard)));
                air.Poly(shard == 0 ? "#fff1ff" : "#d8b1ff", weight,
                    root + Vector2.left * 3f * weight, tip, root + Vector2.right * 3f * weight);
            }
        }
    }

    /// <summary>在月棱顶部保留高低错落的折角和内卷。</summary>
    /// <param name="along">沿弯带的有向比例。</param>
    /// <param name="rise">这一段实际抬起的高度。</param>
    private Vector2 Crest(float along, float rise) => Pixel(along, .53f, airMiddle) +
        Vector2.down * (rise * (.88f + .12f * Mathf.Cos(along * 20f)) * Density);

    /// <summary>将地面的真实内外边界换成画布坐标。</summary>
    /// <param name="along">沿弯带的有向比例。</param>
    /// <param name="across">从弯脊向两侧量出的半宽倍数。</param>
    /// <param name="middle">圆心在当前层的位置。</param>
    private Vector2 Pixel(float along, float across, Vector2 middle)
    {
        Vector2 offset = shape.Edge(along, across) - shape.Centre;
        return middle + new Vector2(offset.x, -offset.y) * Density;
    }

    /// <summary>将折面编号换成从负弯尖到正弯尖的位置。</summary>
    /// <param name="index">从一端走过的折面数。</param>
    private static float Along(float index) => index * (2f / Segments) - 1f;

    /// <summary>通常的弯带贴地，巨相随外观倍率竖起，但保留明显的地面暗根。</summary>
    /// <param name="size">当前外观倍率。</param>
    private static float MaxHeight(float size) => .18f + (size - 1f) * 1.45f;

    /// <summary>弯带退尽后回收两层画布。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
