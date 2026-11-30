using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从格子两边压入两块湿土，贴地挤出少量火屑，再露回原版焦地。</summary>
internal sealed class SmotherTileDrawing : IDisposable
{
    /// <summary>真正灭火后，土盖与最后一颗火屑退出画面的世界秒数。</summary>
    internal const float SettleTime = .34f;

    /// <summary>画布恰好占一格，土盖和火屑都限在格内。</summary>
    private const int Size = 24;

    /// <summary>画布格心，单位为像素。</summary>
    private const float Middle = Size / 2f;

    /// <summary>从贴地暗缘到湿土高面、暗纹与湿亮断边的颜色。</summary>
    private const string Foot = "#26221F", Deep = "#44342B", Soil = "#5F4939",
        Face = "#785D48", Groove = "#503F34", Glint = "#A68D70";

    /// <summary>火屑的冷边、红色本体和刚被挤出的亮芯。</summary>
    private const string DyingCoal = "#983926", HotCoal = "#EF5937", CoalCore = "#FFC27A";

    /// <summary>固定在格心的画布和火屑的稳定种子。</summary>
    private readonly PixelWorldCanvas ground;
    private readonly int seed;

    /// <summary>在人物下层建立一格大小的原版画布。</summary>
    /// <param name="parent">本次施放的世界根节点。</param>
    /// <param name="centre">真实目标格心。</param>
    /// <param name="seed">这次火屑的种子。</param>
    internal SmotherTileDrawing(Transform parent, Vector2 centre, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(parent, "压熄 · 湿土盖", RenderSortingLayerNames.Objects_4, -94, Size, Size, Size);
        ground.Place(centre, false);
    }

    /// <summary>沿实际路线移动原来的湿土盖。</summary>
    internal void Place(Vector3 point, Vector3 size)
    {
        ground.Place((Vector2)point + Vector2.up * point.z, false);
        ground.SetWorldScale(size.x, size.y);
    }

    /// <summary>两侧土片错时展开，湿亮内沿收向中间仍露着原版火的空隙。</summary>
    /// <param name="progress">从拢土到压地走过的比例。</param>
    internal void Gather(float progress)
    {
        ground.Clear();
        for (int side = -1; side <= 1; side += 2)
        {
            float drive = SmoothStep(0f, 1f, InverseLerp(side < 0 ? 0f : .095f, 1f, progress));
            float lift = Sin(drive * PI);
            float opacity = SmoothStep(0f, 1f, InverseLerp(0f, .19f, progress));
            DrawSlab(side, Lerp(7.6f, -.2f, drive), Lerp(2.8f, 8.75f, drive),
                Lerp(3.1f, 7.45f, drive), .85f + 1.6f * lift, opacity);
        }
        ground.Publish();
    }

    /// <summary>触地时土盖摊厚一拍，随后从接缝缩开，留下原版实际绘制的地表。</summary>
    /// <param name="age">真实熄火后经过的世界秒数。</param>
    internal void Settle(float age)
    {
        ground.Clear();
        for (int side = -1; side <= 1; side += 2)
        {
            float retreat = SmoothStep(0f, 1f, InverseLerp(side < 0 ? .075f : .055f, .275f, age));
            float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.12f, .265f, age));
            float flatten = Sin(PI * InverseLerp(0f, .105f, age));
            if (opacity > 0f)
                DrawSlab(side, Lerp(-.2f, 6.4f, retreat), Lerp(8.75f + .85f * flatten, 2.2f, retreat),
                    Lerp(7.45f + .9f * flatten, 2.5f, retreat), Lerp(.85f, .3f, retreat), opacity);
        }
        DrawEmbers(age);
        ground.Publish();
    }

    /// <summary>在格子两侧留下一对待用湿土，正中保持敞开，能看见原版复燃。</summary>
    /// <param name="progress">本次守候已经过去的比例。</param>
    internal void Watch(float progress)
    {
        ground.Clear();
        float opacity = SmoothStep(0f, .76f, InverseLerp(0f, .12f, progress)) *
            (1f - SmoothStep(0f, 1f, InverseLerp(.8f, 1f, progress)));
        DrawSlab(-1, 6f, 2.7f, 2.6f, .55f, opacity);
        DrawSlab(1, 6f, 2.7f, 2.6f, .55f, opacity);
        ground.Publish();
    }

    /// <summary>俯视切出湿土暗脚、厚侧和受光顶面，让压扁和退开改变土片的轮廓。</summary>
    /// <param name="side">来土方向，负值在左。</param>
    /// <param name="gap">本侧合缝离格心的像素数。</param>
    /// <param name="depth">土片从合缝向外铺开的厚度。</param>
    /// <param name="span">土片沿格子纵向展开的半长。</param>
    /// <param name="lift">湿土露出的厚侧高度。</param>
    /// <param name="opacity">土片当前的可见程度。</param>
    private void DrawSlab(int side, float gap, float depth, float span, float lift, float opacity)
    {
        float slant = .48f * side;
        Vector2 At(float outside, float row) =>
            new(Middle + side * (gap + depth * outside), Middle + span * row + slant);

        Vector2 back = At(.48f, -1f);
        Vector2 backInner = At(.15f, -.8f);
        Vector2 seamTop = At(.03f, -.35f);
        Vector2 seamMiddle = At(0f, .19f);
        Vector2 seamBottom = At(.19f, .71f);
        Vector2 fore = At(.61f, .86f);
        Vector2 outer = At(1f, .42f);
        Vector2 shoulder = At(.93f, -.61f);
        Vector2 foot = Vector2.up * (lift + .68f);
        Vector2 face = Vector2.up * lift;

        ground.Poly(Foot, opacity * .79f, back + foot, backInner + foot, seamTop + foot,
            seamMiddle + foot, seamBottom + foot, fore + foot, outer + foot, shoulder + foot);
        ground.Poly(Deep, opacity, seamTop, seamMiddle, seamBottom, fore, outer,
            outer + face, fore + face, seamBottom + face, seamMiddle + face, seamTop + face);
        ground.Poly(Soil, opacity, back, backInner, seamTop, seamMiddle, seamBottom, fore, outer, shoulder);
        ground.Poly(Face, opacity, At(.49f, -.82f), At(.24f, -.71f), At(.13f, -.38f),
            At(.24f, .06f), At(.49f, .28f), At(.78f, .04f), At(.83f, -.49f));
        ground.Poly(Groove, opacity, At(.31f, .22f), At(.56f, .37f), At(.76f, .19f),
            At(.72f, .32f), At(.56f, .53f), At(.39f, .48f));
        ground.Bar(At(.28f, -.56f), At(.51f, -.66f), .42f, Glint, opacity * .82f);
        ground.Box(Floor(At(.66f, -.41f).x), Floor(At(.66f, -.41f).y), 1f, 1f, Glint, opacity * .63f);
    }

    /// <summary>只在真实合压后，从格心接缝弹起五点红亮火屑。</summary>
    /// <param name="age">真实熄火后经过的世界秒数。</param>
    private void DrawEmbers(float age)
    {
        for (int index = 0; index < 5; index++)
        {
            float noise = PixelMotion.Noise(seed, index);
            float drift = PixelMotion.Noise(seed, index + 5);
            float delay = index * .009f;
            float progress = (age - delay) / Lerp(.13f, .215f, noise);
            if (progress < 0f || progress >= 1f) continue;

            float travel = PixelMotion.EaseOut(progress);
            float side = index % 2 == 0 ? -1f : 1f;
            float startRow = Lerp(-3.5f, 4.5f, index / 4f);
            float column = Middle + side * Lerp(.45f, Lerp(3.75f, 8.4f, noise), travel);
            float row = Middle + startRow + Lerp(-2.75f, 3.1f, drift) * travel -
                Lerp(1.6f, 3.25f, drift) * Sin(progress * PI);
            float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.38f, 1f, progress));
            string colour = progress < .55f ? HotCoal : DyingCoal;
            ground.Box(Round(column), Round(row), 1f, 1f, colour, opacity);
            if (index < 2 && progress < .42f)
                ground.Box(Round(column - side), Round(row + 1f), 1f, 1f, CoalCore, opacity);
        }
    }

    /// <summary>销毁临时画布，露回格子的原版地表与焦痕。</summary>
    public void Dispose() => ground.Dispose();
}
