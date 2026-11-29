using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将松散的风压成前后两道风面，贴着真实脚点往下收。</summary>
internal sealed class DowndraftDrawing : IDisposable
{
    /// <summary>两张等密度的像素画布各有自己的世界中心。</summary>
    private const int Density = 16;
    private readonly Vector2 Center;

    /// <summary>巨相按世界时间生长，收风沿同一个尺寸退回。</summary>
    private readonly SpellAppearance appearance;
    private float extent = 1f;

    /// <summary>由灰暗的厚边到受压的浅亮面，投影沿用冷暗色。</summary>
    private const string Shadow = "#293641", Edge = "#576873", Vapor = "#9EAEB4",
        Light = "#D8E0E0", Crest = "#F1F4E8", Deep = "#354859", Face = "#A9BBC9";

    /// <summary>暗影在地面，风面按高度摆放，两张画布都在人物整身下层。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>建立随施放回收的原版像素画层。</summary>
    /// <param name="root">原版效果的父节点。</param>
    /// <param name="appearance">风面外观的倍率与展开时间。</param>
    internal DowndraftDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        int size = appearance.Target > 1f ? 384 : 48;
        Center = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(root, "压云 · 地面投影", RenderSortingLayerNames.Objects_4, -108,
            size, size, Density);
        air = new PixelWorldCanvas(root, "压云 · 合拢风面", RenderSortingLayerNames.Objects_4, -107,
            size, size, Density);
    }

    /// <summary>先挤窄三片孔隙，再接亮下沿，沿实际脚点的高度将整个风面压下。</summary>
    /// <param name="foot">本帧风面下方的足点或遮挡点。</param>
    /// <param name="width">按人物体型得到的风面半宽。</param>
    /// <param name="progress">合面前的世界时间进度。</param>
    internal void Gather(Vector3 foot, float width, float progress)
    {
        float close = SmoothStep(0f, 1f, InverseLerp(.27f, .94f, progress));
        float drop = Pow(InverseLerp(.42f, 1f, progress), 1.65f);
        extent = Clamp(appearance.At(progress * .24f, appearance.Seconds), 1f, 10f);
        float altitude = foot.z + Lerp(width * 1.64f * extent, 0f, drop);
        float radius = width * Density * extent;
        float opacity = Lerp(.56f, .96f, SmoothStep(0f, 1f, progress));
        Place(foot, altitude);
        Projection(radius, altitude, opacity);
        CloudBank(radius, extent, drop, opacity);

        float join = SmoothStep(0f, 1f, InverseLerp(.40f, .86f, progress));
        float holes = opacity * (1f - join);
        float spread = radius * Lerp(1f, .66f, close);
        Pocket(Center + new Vector2(-spread * .70f, -radius * Lerp(.18f, .42f, close)),
            radius * .47f, Lerp(2.6f, .4f, close), -.21f, holes);
        Pocket(Center + new Vector2(-spread * .06f, -radius * Lerp(.54f, .40f, close)),
            radius * .43f, Lerp(2.1f, .4f, close), .09f, holes);
        Pocket(Center + new Vector2(spread * .75f, -radius * Lerp(.31f, .41f, close)),
            radius * .37f, Lerp(2.2f, .4f, close), .24f, holes * .92f);
        if (join > 0f)
            Surface(radius * Lerp(1.02f, .90f, join), radius * Lerp(.55f, .46f, join), join, join);
        Publish();
    }

    /// <summary>命中时亮面收窄，余风随下压方向收进脚下。空收时只折回原有的风片。</summary>
    /// <param name="point">实际命中、先着地或被截住的位置及离地高度。</param>
    /// <param name="width">原风面的半宽。</param>
    /// <param name="hit">是否实际增加了目标的向下速度。</param>
    /// <param name="progress">触点确认后的收势进度。</param>
    /// <param name="draw">命中时实际追加的卷近朝向。</param>
    internal void Settle(Vector3 point, float width, bool hit, float progress, Vector2 draw)
    {
        Place(point, point.z);
        float radius = width * Density * Lerp(extent, 1f, progress * progress);
        float fold = SmoothStep(0f, 1f, progress);
        float opacity = 1f - fold;
        Projection(radius * Lerp(.87f, .45f, fold), point.z, opacity * (hit ? .90f : .57f));
        CloudBank(radius, extent, 1f, opacity);

        if (hit)
        {
            FallStreaks(radius, point.z * Density, fold, new Vector2(draw.x, -draw.y));
            float surface = 1f - SmoothStep(0f, 1f, InverseLerp(.18f, .55f, progress));
            if (surface > 0f)
                Surface(radius * Lerp(.90f, .57f, fold), radius * Lerp(.46f, .25f, fold), surface, surface);
        }
        else
        {
            float remain = opacity * .69f;
            float spread = radius * Lerp(.59f, .15f, fold);
            float span = radius * Lerp(.34f, .06f, fold);
            Pocket(Center + new Vector2(-spread, -Lerp(4f, 1f, fold)), span, .7f, -.27f, remain);
            Pocket(Center + new Vector2(spread * .89f, -Lerp(3f, 1f, fold)), span * .85f, .9f, .24f, remain);
            Pocket(Center + new Vector2(-spread * .14f, -Lerp(7f, 1.5f, fold)), span * .67f, .65f, .07f, remain * .83f);
        }
        Publish();
    }

    /// <summary>巨相的厚云沿地面留下多道错开的投影，三层风脊各自压扁并向中心合拢。</summary>
    private void CloudBank(float radius, float scale, float drop, float opacity)
    {
        float growth = InverseLerp(1f, 4f, scale);
        if (growth <= 0f || opacity <= 0f) return;

        for (int layer = -1; layer <= 1; layer++)
        {
            float across = layer * radius * Lerp(.40f, .18f, drop);
            float depth = (layer + 2f) * radius * .13f;
            ground.Disc(Center + new Vector2(across * .5f, depth - radius * .28f),
                radius * .78f, radius * Lerp(.23f, .12f, drop), Shadow, opacity * growth * .72f);

            float crest = radius * Lerp(.43f, .12f, drop);
            Vector2 ridge = Center + new Vector2(across, -depth * (1f - drop * .64f));
            float span = radius * Lerp(.53f, .67f, drop);
            Vector2 At(float x, float y) => ridge + new Vector2(x * span, y * crest);
            float shade = opacity * growth;
            air.Poly(Deep, shade, At(-1f, .19f), At(-.66f, -.47f), At(-.19f, -.73f),
                At(.17f, -.48f), At(.52f, -.81f), At(.88f, -.21f), At(1f, .32f),
                At(.47f, .73f), At(.08f, .91f), At(-.32f, .60f), At(-.74f, .51f));
            air.Poly(Face, shade, At(-.85f, .10f), At(-.41f, -.35f), At(-.18f, -.54f),
                At(.15f, -.17f), At(.53f, -.63f), At(.84f, -.08f), At(.58f, .28f),
                At(.11f, .64f), At(-.27f, .34f), At(-.59f, .31f));
            air.Poly(Light, shade, At(-.51f, .21f), At(-.19f, .10f), At(.10f, .46f),
                At(.67f, -.01f), At(.44f, .40f), At(.04f, .69f), At(-.27f, .38f));
        }
    }

    /// <summary>后沿和下垂的前沿各有暗底与窄亮面，中间露出一条空隙。</summary>
    /// <param name="span">风面在图中的半宽。</param>
    /// <param name="depth">从脚点到风面外缘的像素高度。</param>
    /// <param name="opacity">当前风面的可见度。</param>
    /// <param name="shine">亮面受压程度。</param>
    private void Surface(float span, float depth, float opacity, float shine)
    {
        Vector2 At(float across, float down) => Center + new Vector2(across * span, down * depth);

        air.Poly(Deep, opacity, At(-1.12f, -.38f), At(-.78f, -.89f), At(-.38f, -1.05f),
            At(.03f, -.91f), At(.42f, -1.13f), At(.81f, -.83f), At(1.07f, -.39f),
            At(.67f, -.39f), At(.37f, -.57f), At(-.04f, -.39f), At(-.47f, -.47f), At(-.76f, -.29f));
        air.Poly(Face, opacity, At(-.98f, -.44f), At(-.72f, -.63f), At(-.37f, -.72f),
            At(.04f, -.59f), At(.42f, -.83f), At(.78f, -.62f), At(.96f, -.43f),
            At(.64f, -.45f), At(.39f, -.60f), At(-.04f, -.40f), At(-.47f, -.49f), At(-.76f, -.34f));

        air.Poly(Deep, opacity, At(-1.13f, -.04f), At(-.77f, -.07f), At(-.47f, .13f),
            At(.05f, .27f), At(.43f, .15f), At(.76f, -.02f), At(1.09f, -.13f),
            At(.81f, .38f), At(.45f, .59f), At(.06f, 1.03f), At(-.28f, .82f), At(-.72f, .56f));
        air.Poly(Light, opacity, At(-1.01f, .01f), At(-.72f, -.02f), At(-.43f, .18f),
            At(.05f, .34f), At(.44f, .21f), At(1.01f, -.05f), At(.74f, .29f), At(.37f, .43f),
            At(.06f, .72f), At(-.30f, .56f), At(-.72f, .36f));
        air.Poly(Crest, opacity * shine, At(-.43f, .19f), At(.06f, .34f), At(.56f, .16f),
            At(.32f, .43f), At(.06f, .64f), At(-.27f, .49f));
    }

    /// <summary>短纹顺着向下的力道走，逐根收尖，在碰到地面前隐去。</summary>
    /// <param name="radius">风面在图中的半宽。</param>
    /// <param name="clearance">真实触点和地面间可用的像素高度。</param>
    /// <param name="fold">命中后从展开到收尽的进度。</param>
    /// <param name="slope">卷近方向在画面上的偏移。</param>
    private void FallStreaks(float radius, float clearance, float fold, Vector2 slope)
    {
        float travel = Min(clearance * .88f, 14f);
        float fade = 1f - fold;
        Streak(-.59f, .88f, 4.8f, .88f);
        Streak(.15f, .73f, 5.9f, .95f);
        Streak(.68f, 1f, 3.8f, .76f);

        void Streak(float across, float reach, float length, float opacity)
        {
            float tip = travel * reach * Lerp(.52f, 1f, fold);
            float tail = Max(1f, tip - Lerp(length, 1f, fold));
            if (tip - tail < 1.2f) return;
            float offset = radius * across;
            float half = Lerp(1.25f, .45f, fold);
            Vector2 At(float side, float down) =>
                Center + new Vector2(offset + side * half, down) + slope * (down * .54f);

            air.Poly(Deep, opacity * fade, At(-.86f, tail), At(.85f, tail + .7f),
                At(.58f, Lerp(tail, tip, .69f)), At(0f, tip), At(-1f, Lerp(tail, tip, .45f)));
            air.Poly(Light, opacity * fade, At(-.36f, tail + .6f),
                At(.58f, Lerp(tail, tip, .45f)), At(0f, tip - .5f));
        }
    }

    /// <summary>两片错开的厚边围出真正透底的孔，挤紧时孔隙逐渐变扁。</summary>
    /// <param name="at">孔隙的像素中心。</param>
    /// <param name="span">这片风的半宽。</param>
    /// <param name="gap">两边之间露出背景的高度。</param>
    /// <param name="tilt">风片两端的高度差随半宽变化的比例。</param>
    /// <param name="opacity">本片风的可见度。</param>
    private void Pocket(Vector2 at, float span, float gap, float tilt, float opacity)
    {
        if (opacity <= 0f) return;
        Vector2 At(float across, float down) => at + new Vector2(across * span, down + across * span * tilt);

        air.Poly(Edge, opacity, At(-1f, .1f), At(-.57f, -gap - 1.45f), At(.36f, -gap - 1.85f),
            At(1f, 0f), At(.31f, -gap * .68f), At(-.46f, -gap * .58f));
        air.Poly(Vapor, opacity, At(-1f, .1f), At(-.47f, .26f), At(.34f, .33f), At(1f, 0f),
            At(.48f, 1.72f), At(-.24f, 1.97f), At(-.77f, 1.0f));
        air.Poly(Light, opacity * .86f, At(-.63f, .39f), At(.27f, .64f), At(.76f, .39f),
            At(.29f, 1.37f), At(-.27f, 1.56f));
    }

    /// <summary>地面投影留在同一平面，从高而松散逐步变成近而实的窄斑。</summary>
    /// <param name="radius">风面在像素里的半宽。</param>
    /// <param name="height">气流最前处离地的高度。</param>
    /// <param name="opacity">当前可见度。</param>
    private void Projection(float radius, float height, float opacity)
    {
        float high = InverseLerp(0f, 2f, height);
        float span = radius * Lerp(.67f, .91f, high);
        ground.Disc(Center, span, Lerp(1.6f, 2.6f, high), Shadow, opacity * Lerp(.63f, .32f, high));
        ground.Poly(Edge, opacity * .56f, Center + new Vector2(-span * .75f, .1f),
            Center + new Vector2(span * .61f, .26f), Center + new Vector2(span * .27f, 1.27f),
            Center + new Vector2(-span * .43f, 1.02f));
    }

    /// <summary>按原版向屏幕上方加高度的方式摆放风面，地面画布留在正下方。</summary>
    /// <param name="world">足点或阻挡点的世界位置。</param>
    /// <param name="altitude">风面前缘实际要画到的离地高度。</param>
    private void Place(Vector2 world, float altitude)
    {
        ground.Place(world, false);
        air.Place(world + Vector2.up * altitude, false);
        ground.Clear();
        air.Clear();
    }

    /// <summary>把地面投影和空气层提交给原版相机。</summary>
    private void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>回收本次的两张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
