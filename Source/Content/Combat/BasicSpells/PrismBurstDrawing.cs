using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在脚下画一枚暖白亮结，爆开时把光拆成四支沿实际射线拉开的亮块。</summary>
internal sealed class PrismBurstDrawing : IDisposable
{
    /// <summary>贴地画布的大小、每格像素数和单像素宽度。</summary>
    private const int DefaultSize = 44, Density = 16;
    private const float Pixel = 1f / Density;

    /// <summary>与实地脚位共用的画层、固定中心、碎末种子和地图许可。</summary>
    private readonly PixelWorldCanvas ground;
    private readonly int size;
    private Vector2 centre;
    private readonly int seed;
    private readonly Func<Vector2, bool> isOpen;
    private readonly List<Vector2> glintPositions = new();
    private readonly bool[] knotOpen = new bool[64];
    private readonly Vector2[] knotMask = new Vector2[2];

    /// <summary>创建位于原版整身贴图背后的贴地画层。</summary>
    /// <param name="root">当前施放的原版画布父级。</param>
    /// <param name="centre">施放锁定的亮结。</param>
    /// <param name="seed">本次施放独有的光末种子。</param>
    /// <param name="isOpen">亮结附近可见的地面范围。</param>
    /// <param name="rayLength">本次最长光束需要的画布空间。</param>
    internal PrismBurstDrawing(Transform root, Vector2 centre, int seed, Func<Vector2, bool> isOpen, float rayLength)
    {
        this.seed = seed;
        this.isOpen = isOpen;
        size = Max(DefaultSize, 2 * CeilToInt((rayLength + .1f) * Density));
        ground = new PixelWorldCanvas(root, "迸光 · 贴地", RenderSortingLayerNames.Objects_4, -102,
            size, size, Density);
        Place(centre);
    }

    internal void Place(Vector2 position)
    {
        centre = position;
        ground.Place(position, false);
    }

    /// <summary>四支光都画在实查长度和半宽内，最后用小实色亮结盖住它们在中央的交接。</summary>
    /// <param name="time">受理后经过的世界秒数。</param>
    /// <param name="age">真实爆开后经过的秒数，负值表示仍在蓄光。</param>
    /// <param name="rays">本次各支射线的实际方向与范围。</param>
    /// <param name="glints">爆开当拍采到的触脚及挡点。</param>
    internal void Draw(float time, float age, IReadOnlyList<PrismBurstCast.Ray> rays,
        IReadOnlyList<PrismBurstCast.Glint> glints)
    {
        ground.Clear();
        DrawOnGpu(time, age, rays, glints);
        ground.Publish();
    }

    /// <summary>每束光使用实际挡点和触点，光结只从亮结脚下的开放小块显示。</summary>
    private void DrawOnGpu(float time, float age, IReadOnlyList<PrismBurstCast.Ray> rays,
        IReadOnlyList<PrismBurstCast.Glint> glints)
    {
        Vector2 middle = Vector2.one * (size * .5f);
        for (int index = 0; index < rays.Count; index++)
        {
            PrismBurstCast.Ray ray = rays[index];
            if (ray.Reach <= 0f) continue;
            Vector2 tip = middle + new Vector2(ray.Direction.x, -ray.Direction.y) * (ray.Reach * Density);
            Vector2 pad = Vector2.one * (ray.HalfWidth * Density);
            Vector2 low = Vector2.Min(middle, tip) - pad, high = Vector2.Max(middle, tip) + pad;
            glintPositions.Clear();
            if (age >= 0f && age < .069f)
                foreach (PrismBurstCast.Glint glint in glints)
                    if (glint.RayIndex == index) glintPositions.Add(glint.Offset);
            ground.SpellInk(PixelSpellInk.PrismRay, Rect.MinMaxRect(low.x, low.y, high.x, high.y),
                new Vector4(ray.Direction.x, ray.Direction.y, ray.Reach, ray.HalfWidth),
                new Vector4(time, age, PixelMotion.Noise(seed, index), PrismBurstCast.GatherFor),
                new Vector4(size, Density, PrismBurstCast.FadeFor), glintPositions);
        }
        if (age >= .068f) return;
        int start = size / 2 - 4;
        float gather = SmoothStep(0f, 1f, time / PrismBurstCast.GatherFor);
        float collapse = InverseLerp(0f, .068f, age);
        float radius = age < 0f ? Lerp(.115f, .184f, gather) : Lerp(.205f, .035f, collapse);
        for (int row = 0; row < 8; row++)
        for (int column = 0; column < 8; column++)
            knotOpen[row * 8 + column] = isOpen(centre + OffsetAt(start + column, start + row));
        PixelWorldCanvas.PackMask(knotOpen, knotMask);
        ground.SpellInk(PixelSpellInk.PrismKnot, new Rect(start, start, 8, 8),
            new Vector4(start, radius, age, collapse), new Vector4(size, Density), data: knotMask);
    }

    /// <summary>把自下而上排列的像素中心换成相对亮结的地图位置。</summary>
    /// <param name="column">像素所在列。</param>
    /// <param name="row">像素从底部数起的行数。</param>
    private Vector2 OffsetAt(int column, int row) =>
        new((column + .5f - size * .5f) * Pixel, (row + .5f - size * .5f) * Pixel);

    /// <summary>回收本次施放的贴地画层。</summary>
    public void Dispose() => ground.Dispose();
}
