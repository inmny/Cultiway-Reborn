using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class VenomMistDrawing
{
    /// <summary>共享画层的虚拟边长。显卡只画落入镜头的部分。</summary>
    private const int GrowthSide = 8192;

    /// <summary>本阵位的巨相画稿、终点倍率和可在雾缘停下前用来增长的时间。</summary>
    private readonly PixelWorldCanvas[] growthLayers;
    private readonly SpellAppearance appearance;
    private readonly float growthDuration;

    /// <summary>由地面到离地高卷安排画层，共用原有雾色与卷边纹理。</summary>
    /// <param name="parent">施放的画层根。</param>
    private static PixelWorldCanvas[] CreateGrowthLayers(Transform parent) =>
    [
        new(parent, "蚀雾巨相 · 雾底", RenderSortingLayerNames.Objects_4, -107, GrowthSide, GrowthSide, Density),
        new(parent, "蚀雾巨相 · 低层", RenderSortingLayerNames.Objects_4, -96, GrowthSide, GrowthSide, Density),
        new(parent, "蚀雾巨相 · 卷层", RenderSortingLayerNames.Objects_4, -92, GrowthSide, GrowthSide, Density),
        new(parent, "蚀雾巨相 · 高层", RenderSortingLayerNames.EffectsTop_5, 0, GrowthSide, GrowthSide, Density),
    ];

    /// <summary>聚雾时在实际作用边缘留一圈细小的断纹。</summary>
    /// <param name="progress">短蓄已完成的比例。</param>
    private void PaintWarning(float progress)
    {
        const int count = 16;
        float edge = radius * Density - .8f;
        Vector2 origin = Vector2.one * (side * .5f);
        for (int index = 0; index < count; index++)
        {
            float angle = index * 2f * PI / count;
            Vector2 start = origin + new Vector2(Cos(angle), Sin(angle)) * edge;
            float end = angle + .13f;
            Vector2 finish = origin + new Vector2(Cos(end), Sin(end)) * edge;
            ground.Bar(start, finish, .8f, "#80598c", Lerp(.40f, .82f, progress));
        }
    }

    /// <summary>贴地雾沿前缘铺开。各股离地雾错时抬升，在最后一拍从高处先散。</summary>
    /// <param name="clock">出手后的世界秒数。</param>
    /// <param name="front">当前真实伤害前缘半径。</param>
    /// <param name="fade">散场已完成的比例。</param>
    /// <param name="opacity">当前雾层成形的程度。</param>
    /// <returns>可见雾底半径和最高可见雾层中心的离地高度。</returns>
    private (float GroundRadius, float Height) PaintGrowth(float clock, float front, float fade, float opacity)
    {
        float size = appearance.At(clock, growthDuration);
        float spread = front * (size - 1f);
        float amount = Remaining(opacity, fade) * SmoothStep(0f, 1f, InverseLerp(1f, 1.8f, size));
        if (spread <= 0f || amount <= 0f)
        {
            foreach (PixelWorldCanvas layer in growthLayers) layer.Hide();
            return default;
        }

        float groundRadius = front + spread * Lerp(1f, .68f, SmoothStep(0f, 1f, fade));
        PaintGrowthLayer(growthLayers[0], centre, groundRadius, clock, fade, amount * .78f, seed, 0f);

        float highest = 0f;
        for (int index = 1; index < growthLayers.Length; index++)
        {
            float level = index / (growthLayers.Length - 1f);
            float age = clock - .20f * level;
            float rise = SmoothStep(0f, 1f, InverseLerp(0f, .46f, age));
            float scatter = SmoothStep(0f, 1f, InverseLerp(.25f * (1f - level), 1f - .34f * level, fade));
            float cover = amount * rise * (1f - scatter);
            PixelWorldCanvas layer = growthLayers[index];
            if (cover <= 0f)
            {
                layer.Hide();
                continue;
            }

            float height = spread * 1.25f * level * rise * (1f - .8f * scatter);
            float breadth = groundRadius * Lerp(.96f, .54f, level) * Lerp(.69f, 1f, rise);
            float drift = Sin(age * 3f + index * 1.7f) * breadth * (.07f + .08f * level);
            PaintGrowthLayer(layer, centre + new Vector2(drift, height), breadth, age, fade,
                cover * Lerp(.59f, .44f, level), unchecked(seed - index * 173), index * 1.9f);
            highest = Max(highest, height);
        }
        return (groundRadius, highest);
    }

    /// <summary>用同一块世界像素的大小描画雾色与雾卷。装饰雾底的外沿保持稀薄。</summary>
    /// <param name="layer">当前的共享画布。</param>
    /// <param name="position">相对地面抬起后，这层雾的屏幕投影中心。</param>
    /// <param name="reach">这层描绘的半径。</param>
    /// <param name="clock">这层开始翻卷后经过的时间。</param>
    /// <param name="fade">散场已完成的比例。</param>
    /// <param name="opacity">当前层的可见程度。</param>
    /// <param name="layerSeed">这一层雾纹使用的固定种子。</param>
    /// <param name="rollPhase">雾卷的方向偏移。贴地薄雾不另画卷边。</param>
    private void PaintGrowthLayer(PixelWorldCanvas layer, Vector2 position, float reach, float clock, float fade,
        float opacity, int layerSeed, float rollPhase)
    {
        float pixelsPerTile = Min(Density, (GrowthSide - 8f) / (2f * reach));
        layer.Place(position, false);
        layer.SetWorldScale(Density / pixelsPerTile);
        layer.Clear();
        layer.SpellInk(PixelSpellInk.VenomMist, MistBounds(GrowthSide, reach * pixelsPerTile),
            new Vector4(GrowthSide, pixelsPerTile, reach, layerSeed), new Vector4(clock, fade, opacity, 0f),
            new Vector4(0f, 1f));
        if (rollPhase > 0f)
            PaintRolls(layer, new Vector2(GrowthSide, pixelsPerTile), clock, reach, fade, opacity, rollPhase);
        layer.Publish();
    }
}
