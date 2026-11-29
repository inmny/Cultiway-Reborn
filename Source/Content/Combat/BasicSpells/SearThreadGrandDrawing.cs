using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>命中后的余丝从触点沿来路折回，底面贴地，三道热丝依次立起再倒卷。</summary>
internal sealed class SearThreadGrandDrawing : System.IDisposable
{
    /// <summary>余形的寿命，以及像素画布的大小和密度。</summary>
    internal const float Duration = 1.35f;
    private const int Size = 512, Density = 14;

    /// <summary>从地上暗痕到卷起的亮边。</summary>
    private const string Char = "#4f2528", Oxide = "#9c3526", Copper = "#d45a2d", Honey = "#ffad56", Core = "#ffedb9";

    /// <summary>沿真实命中方向投影的画层和本次增长资料。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly Vector2 back, side;
    private readonly float trail;
    private readonly SpellAppearance appearance;

    /// <summary>以触点为梭尖，来路为回卷方向。</summary>
    /// <param name="parent">本次施放的世界节点。</param>
    /// <param name="contact">实际触点。</param>
    /// <param name="forward">实际来向。</param>
    /// <param name="travelled">主线已经走过的地图长度。</param>
    /// <param name="appearance">增长的大小和时长。</param>
    internal SearThreadGrandDrawing(Transform parent, Vector3 contact, Vector2 forward, float travelled,
        SpellAppearance appearance)
    {
        canvas = new PixelWorldCanvas(parent, "烙线 · 回焰梭", RenderSortingLayerNames.EffectsTop_5,
            1, Size, Size, Density);
        canvas.Place(new Vector2(contact.x, contact.y), false);
        back = -forward;
        side = new Vector2(-forward.y, forward.x);
        trail = travelled;
        this.appearance = appearance;
    }

    /// <summary>从触点铺开贴地梭影，再从前向后错时卷起三折，熄灭时让梭尾先收回。</summary>
    /// <param name="age">实际引燃之后的世界时间。</param>
    internal void Draw(float age)
    {
        canvas.Clear();
        float breadth = Clamp(appearance.At(age, appearance.Seconds), 1f, 9f);
        float spread = SmoothStep(0f, 1f, age / .24f);
        float close = SmoothStep(0f, 1f, InverseLerp(.64f, Duration, age));
        float alpha = 1f - close;
        float length = Min(trail + breadth * 1.28f, 14f) * spread * (1f - .64f * close);
        float width = breadth * .46f * spread * (1f - .45f * close);
        Vector2 tip = At(0f, 0f), heel = At(length, 0f);
        canvas.Poly(Char, alpha, tip, At(length * .42f, width), heel, At(length * .46f, -width));
        canvas.Bar(tip, heel, 1.05f, Copper, alpha);
        Vector2 lowerBend = At(length * .39f, -width * .62f);
        Vector2 upperBend = At(length * .54f, width * .56f);
        canvas.Bar(tip, lowerBend, 2f, Honey, alpha);
        canvas.Bar(lowerBend, upperBend, 1.6f, Copper, alpha);
        canvas.Bar(upperBend, heel, 1.35f, Oxide, alpha);
        canvas.Bar(tip, At(length * .42f, width), 2.15f, Copper, alpha);
        canvas.Bar(tip, At(length * .46f, -width), 1.85f, Oxide, alpha);
        canvas.Poly(Oxide, alpha, At(-.20f, 0), At(0, .22f), At(.36f, 0), At(0, -.22f));

        for (int index = 0; index < 3; index++)
        {
            float rise = SmoothStep(0f, 1f, (age - index * .085f) / .36f);
            if (rise <= 0f) continue;
            float along = .15f + index * .26f;
            float crestHeight = breadth * (1.03f - index * .18f) * rise * (1f - .83f * close);
            float lip = (index & 1) == 0 ? width : -width;
            Vector2 root = At(length * along, lip * .69f);
            Vector2 rim = At(length * (along + .12f), lip * .36f, crestHeight * .76f);
            Vector2 crest = At(length * (along + .18f), -lip * .49f, crestHeight);
            Vector2 hook = At(length * (along + .24f), -lip * .72f, crestHeight * .56f);
            Vector2 lower = At(length * (along + .22f), lip * .21f, crestHeight * .35f);
            Vector2 foot = At(length * (along + .15f), -lip * .37f);
            canvas.Poly(Char, alpha, root, rim, crest, hook, lower, foot);
            canvas.Poly(Copper, alpha, root, rim, crest, lower);
            canvas.Poly(Oxide, alpha, foot, lower, hook, crest);
            Vector2 seam = Vector2.Lerp(root, lower, .48f);
            canvas.Poly(Honey, alpha, seam, Vector2.Lerp(rim, crest, .24f),
                crest, Vector2.Lerp(lower, crest, .42f));
            canvas.Bar(rim, crest, 1.75f, Honey, alpha);
            canvas.Bar(crest, Vector2.Lerp(crest, hook, .47f), .85f, Core, alpha);
        }
        canvas.Publish();
    }

    /// <summary>投影贴地回卷位置并叠上像素高度。</summary>
    /// <param name="along">从触点沿真实来路量取的距离。</param>
    /// <param name="across">垂直来路的地面距离。</param>
    /// <param name="height">余丝离地的高度。</param>
    private Vector2 At(float along, float across, float height = 0f)
    {
        Vector2 map = back * along + side * across;
        return new Vector2(Size * .5f + map.x * Density, Size * .5f - (map.y + height) * Density);
    }

    /// <summary>余形收尽时释放画层。</summary>
    public void Dispose() => canvas.Dispose();
}
