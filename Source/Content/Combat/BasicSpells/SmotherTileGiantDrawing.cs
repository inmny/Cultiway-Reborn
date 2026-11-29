using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把两片湿土盖画成分层抬升的土崖。真正落地的格心仍由原土盖标出。</summary>
internal sealed class SmotherTileGiantDrawing : IDisposable
{
    /// <summary>按固定像素密度容纳左右土崖和最高的崖顶。</summary>
    private const int Size = 448;
    private const float Density = 8f;
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);

    /// <summary>湿土的地影、深褶、厚侧、亮顶和浅色泥屑。</summary>
    private const string Shadow = "#2d241d", Root = "#573d30", Dark = "#63402e",
        Clay = "#95664b", Face = "#bd8862", Rim = "#deae7e", Silt = "#eeb786";

    /// <summary>贴地和土崖各用一张共用画布。</summary>
    private readonly PixelWorldCanvas ground, shelves;

    /// <summary>词条控制生长大小，种子固定每片土层的厚薄。</summary>
    private readonly SpellAppearance appearance;
    private readonly int seed;

    /// <summary>把贴地土褶和离地土崖各自放在真实火点上。</summary>
    /// <param name="parent">本次施放的画根。</param>
    /// <param name="centre">实际受作用的格心。</param>
    /// <param name="seed">土块厚度与表面纹理的种子。</param>
    /// <param name="appearance">这份土盖的最大外观和生长时间。</param>
    internal SmotherTileGiantDrawing(Transform parent, Vector2 centre, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        ground = new PixelWorldCanvas(parent, "压熄 · 土崖地褶", RenderSortingLayerNames.Objects_4, -96, Size, Size, Density);
        shelves = new PixelWorldCanvas(parent, "压熄 · 湿土崖面", RenderSortingLayerNames.Objects_4, -93, Size, Size, Density);
        ground.Place(centre, false);
        shelves.Place(centre, false);
    }

    /// <summary>地褶先向两边展开，露出高低不齐的土层，最后从两边向同一格合拢。</summary>
    /// <param name="age">本份土盖的蓄势时间。</param>
    /// <param name="press">原术的触地时间。</param>
    internal void Gather(float age, float press)
    {
        float progress = Clamp01(age / press);
        float growth = SizeOf(appearance.At(age, Min(appearance.Seconds, press)));
        float footprint = Max(growth, SizeOf(appearance.Target) * .58f * SmoothStep(0f, 1f, InverseLerp(0f, .22f, progress)));
        float closure = SmoothStep(0f, 1f, InverseLerp(.55f, 1f, progress));
        float ridge = SmoothStep(0f, 1f, InverseLerp(.13f, .65f, progress));
        Draw(footprint, closure, ridge * (1f - .44f * closure), 0f, 0f,
            SmoothStep(0f, 1f, InverseLerp(0f, .2f, progress)));
    }

    /// <summary>真实熄火后，土崖由近火点向外塌回地面，接缝挤出少量热屑和泥粒。</summary>
    /// <param name="age">真正扑灭地火后经过的世界秒数。</param>
    internal void Settle(float age)
    {
        float progress = Clamp01(age / SmotherTileDrawing.SettleTime);
        float retreat = SmoothStep(0f, 1f, InverseLerp(.16f, 1f, progress));
        float collapse = SmoothStep(0f, 1f, InverseLerp(0f, .58f, progress));
        float shock = 1f - SmoothStep(0f, 1f, InverseLerp(.05f, .5f, progress));
        Draw(SizeOf(appearance.Target), 1f - .69f * retreat, .56f * (1f - collapse), retreat, shock,
            1f - SmoothStep(0f, 1f, InverseLerp(.42f, 1f, progress)));
    }

    /// <summary>让有上限的真实画布容得下所有正式外观倍率。</summary>
    /// <param name="scale">当前外观倍率。</param>
    /// <returns>画布可以容纳的土崖大小比例。</returns>
    private static float SizeOf(float scale) => Min(1f, Sqrt(Max(0f, scale - 1f)) / 3f);

    /// <summary>按三层错开的土带绘制地褶、厚侧和崖面，接触后再绘真实火点抛出的碎块。</summary>
    /// <param name="scale">土崖当前大小。</param>
    /// <param name="closure">两侧压向中心的程度。</param>
    /// <param name="ridge">崖面已经抬起的比例。</param>
    /// <param name="retreat">落地后的退散比例。</param>
    /// <param name="shock">熄火瞬间沿土褶压亮的程度。</param>
    /// <param name="opacity">当前可见度。</param>
    private void Draw(float scale, float closure, float ridge, float retreat, float shock, float opacity)
    {
        ground.Clear();
        shelves.Clear();
        for (int row = -1; row <= 1; row++)
        for (int side = -1; side <= 1; side += 2)
        {
            float texture = PixelMotion.Noise(seed, row * 2 + side + 3);
            float depth = scale * Lerp(112f, 143f, texture) * (1f - .37f * retreat);
            float height = scale * ridge * Lerp(60f, 91f, texture) * (1f - .19f * Abs(row));
            float span = scale * Lerp(11f, 17f, texture);
            float gap = 4.5f + scale * (1f - closure) * (26f + 4f * Abs(row));
            Vector2 front = Middle + new Vector2(side * gap, row * scale * 20f);
            Vector2 outwards = Vector2.right * side;
            Vector2 heel = front + outwards * depth;
            ground.Disc(Vector2.Lerp(front, heel, .58f), Max(1f, depth * .63f), Max(1f, span), Shadow, .69f * opacity);
            ground.Bar(front + Vector2.up * span, heel + Vector2.up * (span * .63f),
                Max(2f, scale * 4f), Root, .91f * opacity);
            ground.Bar(front + Vector2.up * (.78f * span), Vector2.Lerp(front, heel, .82f),
                Max(1f, scale * 2.4f), Rim, opacity * (.56f + .4f * shock));
            DrawShelf(front, outwards, depth, span, height, opacity);
        }
        if (retreat > 0f) DrawChips(scale, retreat, opacity);
        ground.Publish();
        shelves.Publish();
    }

    /// <summary>给每条土崖画出较亮斜顶、露出的厚侧及顺着受力方向裂开的湿土纹。</summary>
    /// <param name="front">这一条土带的内侧落脚点。</param>
    /// <param name="outwards">土带延向外侧的方向。</param>
    /// <param name="depth">从内侧到坡脚的像素距离。</param>
    /// <param name="span">土带宽度的一半。</param>
    /// <param name="height">土带的离地高度。</param>
    /// <param name="opacity">当前可见度。</param>
    private void DrawShelf(Vector2 front, Vector2 outwards, float depth, float span, float height, float opacity)
    {
        Vector2 heel = front + outwards * depth;
        Vector2 lower = front + Vector2.up * span;
        Vector2 flank = heel + Vector2.up * (.58f * span);
        Vector2 tip = front + outwards * (.16f * depth) + Vector2.down * (.83f * height);
        Vector2 crest = front + outwards * (.52f * depth) + Vector2.down * height;
        Vector2 shoulder = crest + Vector2.up * (.78f * span);
        Vector2 lip = tip + Vector2.up * (.75f * span);
        Vector2 terrace = heel - outwards * (.11f * depth) + Vector2.down * (.35f * height);
        Vector2 terraceEdge = terrace + Vector2.up * (.44f * span);

        shelves.Poly(Dark, opacity, lower, flank, terraceEdge, shoulder, lip);
        shelves.Poly(Clay, opacity, front - Vector2.up * span, lower, lip, tip);
        shelves.Poly(Face, opacity, tip, lip, shoulder, crest);
        shelves.Poly(Clay, opacity, crest, shoulder, terraceEdge, terrace);
        shelves.Bar(tip, crest, 1.45f, Rim, .95f * opacity);
        shelves.Bar(crest, terrace, 1.75f, Rim, .78f * opacity);
        shelves.Bar(Vector2.Lerp(lower, lip, .52f), Vector2.Lerp(flank, shoulder, .47f), 1.2f, Clay, .95f * opacity);
        Vector2 seam = Vector2.Lerp(lip, shoulder, .44f);
        shelves.Bar(seam, Vector2.Lerp(tip, crest, .63f), .9f, Root, .79f * opacity);
    }

    /// <summary>从确认熄灭的格心向两侧抛出泥屑，随土崖退开落回地表。</summary>
    /// <param name="scale">土崖大小。</param>
    /// <param name="retreat">碎屑落回地面的进度。</param>
    /// <param name="opacity">当前可见度。</param>
    private void DrawChips(float scale, float retreat, float opacity)
    {
        for (int index = 0; index < 12; index++)
        {
            float texture = PixelMotion.Noise(seed, index + 10);
            float side = index % 2 == 0 ? -1f : 1f;
            float x = side * retreat * scale * Lerp(25f, 59f, texture);
            float y = scale * Lerp(-15f, 18f, texture) * retreat - Sin(retreat * PI) * scale * (13f + 20f * texture);
            float size = Lerp(3.6f, 1.2f, retreat) * (.4f + scale);
            Vector2 point = Middle + new Vector2(x, y);
            shelves.Box(Round(point.x), Round(point.y), size, size * .74f, index < 3 ? Silt : Clay, opacity);
        }
    }

    /// <summary>任一土盖收尽后隐藏巨相，原术的守火小土片可以继续留场。</summary>
    internal void Hide()
    {
        ground.Hide();
        shelves.Hide();
    }

    /// <summary>结束、空收或换世界都收回两张共用画层的画稿。</summary>
    public void Dispose()
    {
        ground.Dispose();
        shelves.Dispose();
    }
}
