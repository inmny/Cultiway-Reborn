using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以已经走过的横雷为骨，逐节竖起折脊并留下各自的贴地支线。</summary>
internal sealed class LateralBoltThunderRibs : IDisposable
{
    /// <summary>停点露出、最后一节展开和回缩消失的世界秒数。</summary>
    internal const float Hold = .29f, Fade = 1.18f;

    /// <summary>上下两层采用相同的像素密度，保证支线与折脊根部对齐。</summary>
    private const int Size = 288, Density = 9;

    /// <summary>同一节雷脊的暗边、厚侧面、中芯、亮折面和贴地支线。</summary>
    private const string Ink = "#20234A", Side = "#403881", Blue = "#568BCE",
        Ice = "#96DFE9", White = "#E5F8FF", Ground = "#45566C";

    /// <summary>上层的折脊与下层的雷路及支线。</summary>
    private readonly PixelWorldCanvas air, ground;

    /// <summary>本阵位的增长设定和错开的脊尖种子。</summary>
    private readonly SpellAppearance appearance;
    private readonly int seed;

    /// <summary>每拍用实际行进区间重新定位上下层。</summary>
    private Vector2 groundCentre, airCentre;

    /// <summary>建立一次巨相的上下两层，跟随本阵位结束回收。</summary>
    /// <param name="root">本法术的世界画层根。</param>
    /// <param name="appearance">已登记的巨相倍率及长成时间。</param>
    /// <param name="seed">稳定的折角取样编号。</param>
    internal LateralBoltThunderRibs(Transform root, SpellAppearance appearance, int seed)
    {
        this.appearance = appearance;
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "横弧雷脊地线", RenderSortingLayerNames.EffectsBack_3, 0, Size, Size, Density);
        air = new PixelWorldCanvas(root, "横弧雷脊折面", RenderSortingLayerNames.EffectsTop_5, 0, Size, Size, Density);
    }

    /// <summary>最大横向宽度，单位为格。</summary>
    /// <param name="size">当前外观倍率。</param>
    private static float Width(float size) => 2.05f * size;

    /// <summary>最高折脊相对雷路的高度，单位为格。</summary>
    /// <param name="size">当前外观倍率。</param>
    private static float Height(float size) => 1.43f * size;

    /// <summary>蓄电时让近脚的两支先沿地收拢，再提起第一段折角。</summary>
    /// <param name="launch">蓄势随人物移动的实际出手点。</param>
    /// <param name="forward">施术者的瞄准方向。</param>
    /// <param name="progress">实际蓄势进度。</param>
    internal void Gather(Vector3 launch, Vector2 forward, float progress)
    {
        Begin(launch, launch);
        Vector2 across = new(-forward.y, forward.x);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 foot = launch - (Vector3)forward * 2.25f + (Vector3)across * (4.6f - progress * 3.1f) * side;
            foot.z = 0f;
            Vector3 kink = launch - (Vector3)forward * 1.1f + (Vector3)across * 1.6f * side;
            kink.z += .55f + progress * 2.6f;
            ground.Bar(GroundPixel(foot), GroundPixel(launch), 2.6f, Ground, progress * .85f);
            air.Bar(AirPixel(foot), AirPixel(kink), 3.2f, Side, progress);
            air.Bar(AirPixel(kink), AirPixel(launch), 2.4f, Ice, progress);
        }
        Publish();
    }

    /// <summary>分段展开折脊，靠近出手点的一节先消退。</summary>
    /// <param name="launch">真实发射点。</param>
    /// <param name="tip">已经走到的雷头或确认的停点。</param>
    /// <param name="forward">真实来向。</param>
    /// <param name="flight">出手后经过的时间。</param>
    /// <param name="settling">停下后的余势时间，飞行中为零。</param>
    /// <returns>画出的地面宽度和最高棱尖的离地高度。</returns>
    internal (float Width, float Height) Draw(Vector3 launch, Vector3 tip, Vector2 forward, float flight, float settling)
    {
        Begin(launch, tip);
        float size = Mathf.Min(8f, appearance.At(flight, appearance.Seconds));
        float distance = Vector3.Distance(launch, tip);
        float collapse = Mathf.InverseLerp(Hold, Fade, settling);
        Vector2 across = new(-forward.y, forward.x);
        float left = 0f, right = 0f, peak = 0f;

        for (int index = 0; index < 5; index++)
        {
            float from = .12f + index * .18f;
            float grown = Mathf.InverseLerp(from, from + .55f, distance);
            float strength = grown * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(index * .11f, .64f + index * .09f, collapse)));
            if (strength <= .01f) continue;

            Vector3 root = launch + (Vector3)forward * Mathf.Lerp(from, distance, index * .24f);
            float side = index % 2 == 0 ? 1f : -1f;
            float span = Width(size) * .5f * strength;
            float height = Height(size) * strength * Mathf.Lerp(.63f, 1f, PixelMotion.Noise(seed, index));
            float rake = strength * Mathf.Lerp(3.8f, .5f, index / 4f);
            Vector3 foot = root - (Vector3)forward * rake + (Vector3)across * (side * span);
            foot.z = 0f;
            left = Mathf.Min(left, side * span);
            right = Mathf.Max(right, side * span);
            peak = Mathf.Max(peak, root.z + height * 1.06f);
            DrawFoot(root, foot, forward, strength);
            DrawRib(root, foot, forward, across * side, height, strength);
        }

        // 只有中轴来自真实横雷，支线和折脊经过的两侧地块无额外命中。
        Vector3 back = Vector3.Lerp(launch, tip, collapse);
        ground.Bar(GroundPixel(back), GroundPixel(tip), 3.4f, Ground, .85f * (1f - collapse));
        air.Bar(AirPixel(back), AirPixel(tip), 3.8f, Ink, .92f * (1f - collapse));
        air.Bar(AirPixel(back), AirPixel(tip), 1.65f, Ice, .95f * (1f - collapse));
        if (settling > 0f && settling < .38f)
        {
            float flash = 1f - settling / .38f;
            Vector2 touch = AirPixel(tip);
            air.Disc(touch, 4.8f * flash + 1f, 2.8f * flash + 1f, Blue, flash);
            air.Bar(touch, AirPixel(tip - (Vector3)forward * .36f), 2f, White, flash);
        }
        Publish();
        return (right - left, peak);
    }

    /// <summary>把脚线画成零散的斜折，与真正的雷路区分开。</summary>
    /// <param name="root">真实雷路上的分枝点。</param>
    /// <param name="foot">伸展后的外侧止点。</param>
    /// <param name="forward">来向。</param>
    /// <param name="strength">这一节的明暗和消散比例。</param>
    private void DrawFoot(Vector3 root, Vector3 foot, Vector2 forward, float strength)
    {
        Vector3 elbow = Vector3.Lerp(root, foot, .52f) - (Vector3)forward * .38f;
        ground.Bar(GroundPixel(Vector3.Lerp(root, elbow, .23f)), GroundPixel(elbow), 2.8f, Ground, strength * .89f);
        ground.Bar(GroundPixel(Vector3.Lerp(elbow, foot, .28f)), GroundPixel(foot), 2.4f, Blue, strength * .77f);
    }

    /// <summary>棱尖从地线外端上提，再沿另一折面弯回雷路。</summary>
    /// <param name="root">真实雷路上的分枝点。</param>
    /// <param name="foot">贴地支线的外侧点。</param>
    /// <param name="forward">来向。</param>
    /// <param name="side">这一节向外的方向。</param>
    /// <param name="height">这一节峰尖的当前高度。</param>
    /// <param name="strength">这一节的张开或消散比例。</param>
    private void DrawRib(Vector3 root, Vector3 foot, Vector2 forward, Vector2 side, float height, float strength)
    {
        Vector3 crest = Vector3.Lerp(root, foot, .58f) - (Vector3)forward * (.14f + height * .12f);
        crest.z = root.z + height;
        Vector3 elbow = Vector3.Lerp(root, foot, .22f) - (Vector3)forward * (height * .23f);
        elbow.z = root.z + height * .51f;
        Vector3 outer = Vector3.Lerp(foot, crest, .36f) + (Vector3)side * (height * .18f);
        Vector2 a = AirPixel(root), b = AirPixel(elbow), c = AirPixel(crest), d = AirPixel(outer), e = AirPixel(foot);
        Vector3 ridge = Vector3.Lerp(root, foot, .54f);
        ridge.z = root.z + height * .24f;
        Vector2 seam = AirPixel(ridge);
        air.Poly(Ink, strength * .78f, a, b, c, seam);
        air.Poly(Side, strength * .81f, c, d, e, seam);
        air.Poly(Blue, strength * .75f, b, c, seam);
        air.Poly(Ice, strength * .57f, c, Vector2.Lerp(c, d, .42f), Vector2.Lerp(c, seam, .68f));
        float edge = 1.4f + 4.6f * strength;
        air.Bar(a, b, edge + 2.2f, Ink, strength);
        air.Bar(b, c, edge + 2.2f, Ink, strength);
        air.Bar(c, d, edge + 2.2f, Ink, strength);
        air.Bar(d, e, edge + 1.5f, Ink, strength);
        air.Bar(a, b, edge, Side, strength);
        air.Bar(b, c, edge, Blue, strength);
        air.Bar(c, d, edge, Side, strength);
        air.Bar(d, e, edge * .68f, Blue, strength);
        air.Bar(Vector2.Lerp(b, c, .18f), c, 1.5f, Ice, strength);
        air.Bar(c, Vector2.Lerp(c, d, .42f), 1.45f, White, strength);
        air.Bar(Vector2.Lerp(c, d, .64f), d, 1.3f, Ice, strength);
        Vector3 fork = crest - (Vector3)forward * (height * .28f) + (Vector3)side * (height * .08f);
        fork.z += height * .06f;
        air.Bar(c, AirPixel(fork), 1.35f, Blue, strength);
    }

    /// <summary>更新画布中心并清掉上一拍的像素。</summary>
    /// <param name="launch">实际折脊后端。</param>
    /// <param name="tip">实际折脊前端。</param>
    private void Begin(Vector3 launch, Vector3 tip)
    {
        groundCentre = ((Vector2)launch + (Vector2)tip) * .5f;
        airCentre = groundCentre + Vector2.up * 4.6f;
        ground.Place(groundCentre, false);
        air.Place(airCentre, false);
        ground.Clear();
        air.Clear();
    }

    /// <summary>把离地高度投影到原版人物图层。</summary>
    /// <param name="point">地图位置以及高度。</param>
    private Vector2 AirPixel(Vector3 point) => Pixel(new Vector2(point.x, point.y + point.z) - airCentre);

    /// <summary>贴地支线直接使用地图坐标。</summary>
    /// <param name="point">地图位置。</param>
    private Vector2 GroundPixel(Vector3 point) => Pixel((Vector2)point - groundCentre);

    /// <summary>把相对画布中心的位置换成从左上起算的像素坐标。</summary>
    /// <param name="delta">相对画布中心的位置。</param>
    private static Vector2 Pixel(Vector2 delta) =>
        new(Size * .5f + delta.x * Density, Size * .5f - delta.y * Density);

    /// <summary>提交这一拍的两层画布。</summary>
    private void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>归还本阵位的全部绘制资源。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
