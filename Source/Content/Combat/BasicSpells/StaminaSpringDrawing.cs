using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>依次绘制聚拢的水芽、压扁的浅池，以及朝脚背抬起的青亮水面。</summary>
internal sealed class StaminaSpringDrawing : IDisposable
{
    /// <summary>每格像素数、画布尺寸以及对应实际脚位的像素坐标。</summary>
    private const int Density = 16, Size = 48;
    private const float FootX = Size * .5f, FootY = Size * .5f;

    /// <summary>深边、背水、透水、迎光和短促的泡沫色。</summary>
    private const string Edge = "#103842", Deep = "#1D5B66", Water = "#238F96",
        Glass = "#53C9BE", Crest = "#8BE7D8", Foam = "#DCFFF0";

    /// <summary>蓄池从脚下穿过，只有上抬的水舌和前侧碎珠能盖住脚尖。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>本次施放独立的碎珠种子。</summary>
    private readonly int seed;

    /// <summary>绘制水舌时使用的实际触脚高度。</summary>
    private readonly float reachHeight;

    /// <summary>准备跟随本次施放的两层像素画布。</summary>
    /// <param name="root">游戏内施放画布的根节点。</param>
    /// <param name="seed">确定少量碎珠方向的施放种子。</param>
    /// <param name="reachHeight">水舌能实际触及的高度。</param>
    internal StaminaSpringDrawing(Transform root, int seed, float reachHeight)
    {
        this.seed = seed;
        this.reachHeight = reachHeight;
        ground = new PixelWorldCanvas(root, "饮泉 · 浅池", RenderSortingLayerNames.Objects_4, -108,
            Size, Size, Density);
        front = new PixelWorldCanvas(root, "饮泉 · 水舌", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
    }

    /// <summary>先铺贴地的小池，再画抬起、翻落或缩退的水体。</summary>
    /// <param name="foot">当前脚位，结算后固定在实际停水的位置。</param>
    /// <param name="mirror">是否让水从脚边另一侧抬起。</param>
    /// <param name="gather">水芽聚拢进度。</param>
    /// <param name="rise">水面抬向脚尖的进度。</param>
    /// <param name="drain">成功翻落或空收的进度。</param>
    /// <param name="recovered">是否有了实际的体力增量。</param>
    internal void PlaceSize(Vector3 size)
    {
        ground.SetWorldScale(size.x, size.y);
        front.SetWorldScale(size.x, size.y);
    }

    internal void Draw(Vector3 foot, bool mirror, float gather, float rise, float drain, bool recovered, float travelHeight = 0f)
    {
        Vector2 point = (Vector2)foot + Vector2.up * travelHeight;
        ground.Place(point, mirror);
        front.Place(point, mirror);
        ground.Clear();
        front.Clear();

        float fade = 1f - InverseLerp(.38f, 1f, drain);
        DrawBasin(gather, rise, drain, recovered, fade);
        if (gather < 1f) DrawSprouts(gather, fade);
        if (rise > 0f && drain < .76f) DrawCrest(rise, drain, recovered);
        if (recovered) DrawDroplets(foot.z, drain);

        ground.Publish();
        front.Publish();
    }

    /// <summary>以压扁的不对称实色水块表示俯视池面，让正面有可见的深色厚边。</summary>
    /// <param name="gather">水芽聚拢进度。</param>
    /// <param name="rise">水面上抬进度。</param>
    /// <param name="drain">退水进度。</param>
    /// <param name="recovered">是否出现成功后向两侧摊开的余势。</param>
    /// <param name="fade">临近结束时水池的可见程度。</param>
    private void DrawBasin(float gather, float rise, float drain, bool recovered, float fade)
    {
        float spread = PixelMotion.EaseOut(gather);
        float runoff = recovered ? Sin(PI * drain) : 0f;
        float width = Lerp(2.7f, 10.8f, spread) * Lerp(1f, .37f, drain) + 4f * runoff;
        float depth = Lerp(1.5f, 5.4f, spread) * Lerp(1f, .25f, drain);
        float centerX = FootX - 3.5f + 1.3f * rise;
        float centerY = FootY + 3.7f + 1.4f * drain;
        Vector2 At(float x, float y) => new(centerX + x * width, centerY + y * depth);
        ground.Poly(Edge, fade, At(-1, .04f), At(-.76f, -.60f), At(-.33f, -.95f), At(.32f, -.88f),
            At(.83f, -.49f), At(1, .21f), At(.68f, .74f), At(.08f, 1), At(-.59f, .82f));
        ground.Poly(Deep, fade, At(-.91f, .02f), At(-.61f, -.55f), At(-.24f, -.76f), At(.28f, -.72f),
            At(.75f, -.38f), At(.90f, .13f), At(.60f, .51f), At(.03f, .72f), At(-.53f, .55f));
        ground.Poly(Water, fade, At(-.79f, -.02f), At(-.52f, -.52f), At(.02f, -.65f), At(.42f, -.42f),
            At(.70f, -.06f), At(.48f, .29f), At(.11f, .45f), At(-.48f, .40f));
        if (gather < .28f || drain > .76f) return;

        ground.Poly(Glass, fade, At(-.78f, -.08f), At(-.54f, -.46f), At(-.18f, -.57f), At(.04f, -.46f),
            At(-.20f, -.33f), At(-.49f, -.31f), At(-.57f, -.10f));
        ground.Poly(recovered ? Crest : Glass, fade, At(.05f, .33f), At(.43f, .18f), At(.66f, -.03f),
            At(.73f, .15f), At(.48f, .41f), At(.19f, .53f));
    }

    /// <summary>让三个矮水芽先后并进暗色池底。</summary>
    /// <param name="gather">水芽聚拢进度。</param>
    /// <param name="fade">空收时水芽的可见程度。</param>
    private void DrawSprouts(float gather, float fade)
    {
        for (int index = 0; index < 3; index++)
        {
            float phase = Clamp01((gather - index * .14f) / .63f);
            if (phase <= 0f || phase >= 1f) continue;
            float join = PixelMotion.EaseOut(phase);
            Vector2 point = new(FootX + Lerp(-12f + index * 8f, -3.5f, join),
                FootY + Lerp(6f + index % 2 * 3f, 3.7f, join) - 2f * Sin(PI * phase));
            ground.Disc(point, 2.2f - .8f * join, 1.6f, Edge, fade);
            ground.Box(point.x - 1f, point.y - 1f, 2f, 1f, index == 1 ? Crest : Glass, fade);
        }
    }

    /// <summary>从池内向脚尖掀起水舌，先露厚背，再翻出局部迎光面。</summary>
    /// <param name="rise">水面上抬进度。</param>
    /// <param name="drain">退水进度。</param>
    /// <param name="recovered">实际触脚后是否有体力增量。</param>
    private void DrawCrest(float rise, float drain, bool recovered)
    {
        float lift = PixelMotion.EaseOut(rise);
        float fall = PixelMotion.EaseOut(Clamp01(drain / .76f));
        float liftHeight = Lerp(1.5f, 4f + reachHeight * Density, rise) * (1f - fall);
        float tipX = FootX + Lerp(-6.5f, 0f, lift) + (recovered ? 4f * fall : -1.5f * fall);
        float baseX = FootX - 5.8f;
        float baseY = FootY + 4f;
        float reach = tipX - baseX;
        float width = Lerp(2.4f, 5.6f, lift) * (1f - .72f * fall);
        float alpha = 1f - InverseLerp(.28f, 1f, fall);
        Vector2 At(float along, float across, float up) =>
            new(baseX + along * reach + across * width, baseY - up * liftHeight);

        front.Poly(Edge, alpha, At(0, -1, 0), At(.22f, -.79f, .34f), At(.60f, -.46f, .77f),
            At(1, -.25f, 1), At(1, .16f, .95f), At(1, .40f, .73f), At(.62f, .82f, .35f),
            At(.27f, 1, .03f), At(0, .56f, -.10f));
        front.Poly(Water, alpha, At(.12f, -.74f, .04f), At(.30f, -.58f, .35f), At(.62f, -.33f, .75f),
            At(.95f, -.18f, .95f), At(1, .28f, .76f), At(.65f, .59f, .33f), At(.26f, .72f, .07f));
        front.Poly(Glass, alpha, At(.30f, -.56f, .23f), At(.59f, -.29f, .67f), At(.92f, -.16f, .91f),
            At(1, .19f, .91f), At(.93f, .25f, .73f), At(.66f, .13f, .62f), At(.42f, -.25f, .32f));
        if (rise < .42f) return;

        front.Bar(At(.69f, -.14f, .75f), At(.98f, .07f, .92f), recovered ? .74f : .54f,
            recovered && drain < .28f ? Foam : Crest, alpha);
    }

    /// <summary>从触脚点放出少量碎珠，回落后由池面收尾。</summary>
    /// <param name="height">实际碰到的脚位高度。</param>
    /// <param name="drain">触脚后经过的退水进度。</param>
    private void DrawDroplets(float height, float drain)
    {
        for (int index = 0; index < 6; index++)
        {
            float phase = (drain - index * .043f) / (.54f + .15f * PixelMotion.Noise(seed, index));
            if (phase < 0f || phase >= 1f) continue;
            float speed = 5f + 7f * PixelMotion.Noise(seed, index + 7);
            float side = index % 2 == 0 ? 1f : -1f;
            float arc = 4f * phase * (1f - phase);
            float x = FootX + side * (1.2f + speed * phase);
            float y = FootY + (5f + index * .55f) * phase - height * Density * (1f - phase) - arc * speed * .54f;
            float alpha = 1f - InverseLerp(.65f, 1f, phase);
            front.Box(x - 1f, y, 2f, 2f, Deep, alpha);
            front.Box(x, y - 1f, 1f, 2f, index < 2 ? Foam : Crest, alpha);
        }
    }

    /// <summary>施放结束或换世界时回收两层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
