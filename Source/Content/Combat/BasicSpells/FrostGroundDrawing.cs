using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>霜从落点沿裂纹向外生长，脚边晶片只由实际减速唤起。</summary>
internal sealed class FrostGroundDrawing : IDisposable
{
    /// <summary>普通霜纹的寿命、巨相长成后的停留与消退时长，单位为世界秒。</summary>
    private const float BaseEndTime = .38f, GiantHoldTime = .06f, GiantFadeTime = .14f;

    /// <summary>每地块的像素数、原术的像素半径及霜枝数量。</summary>
    private const int Density = 12, BaseRadius = (int)(FrostGroundCast.Radius * Density), Branches = 9;

    /// <summary>巨相使用共享画布，只绘制镜头内的固定大小像素。</summary>
    private const int GiantSize = 8192, GiantBranches = 12;

    /// <summary>霜心在巨相画布上的位置。</summary>
    private static readonly Vector2 GiantMiddle = Vector2.one * (GiantSize * .5f);

    /// <summary>亮地上仍有深蓝暗面，浅色集中在迎光的晶边。</summary>
    private const string Shadow = "#182E52", Blue = "#3F6B9C", Ice = "#73B3D4", Edge = "#BAE8F0", Glint = "#EFFCFF";

    /// <summary>人物脚下画布的像素坐标原点。</summary>
    private static readonly Vector2 FootMiddle = new(10f, 8f);

    /// <summary>本阵位的像素半径、地面画布原点和是否画出作用边界。</summary>
    private readonly float radius;
    private readonly Vector2 middle;
    private readonly bool showBoundary;

    /// <summary>固定在实际落点的地面画层和每次稳定的霜枝形状种子。</summary>
    private readonly PixelWorldCanvas ground;
    private readonly int seed;

    /// <summary>巨相外缘的霜枝和离地冰脊各画在自己的层上。</summary>
    private readonly PixelWorldCanvas outerFrost, ridges;

    /// <summary>本次使用的外观倍率与生长时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>从结算到巨相长成的世界秒数。</summary>
    internal float GrowthTime => Clamp(appearance.Seconds, .10f, .28f);

    /// <summary>巨相保持完整轮廓到这个时点，再缩矮并回暗。</summary>
    internal float RetreatAt => GrowthTime + GiantHoldTime;

    /// <summary>地面霜纹和冰脊散尽的时点，从实际结算开始计时。</summary>
    internal float EndTime => outerFrost == null ? BaseEndTime : Max(BaseEndTime, RetreatAt + GiantFadeTime);

    /// <summary>将地面霜纹放在人物后面，范围与实际圆形判定一致。</summary>
    /// <param name="parent">所属世界的画层根。</param>
    /// <param name="centre">已确认的点选位置。</param>
    /// <param name="seed">本次霜枝的形状种子。</param>
    /// <param name="appearance">选择巨相时，决定画面铺多远和长多快。</param>
    /// <param name="effectRadius">本阵位实际判定减速的半径，单位为地块。</param>
    /// <param name="showBoundary">重叠只结算一次的阵势需要看清各自边界。</param>
    internal FrostGroundDrawing(Transform parent, Vector2 centre, int seed, SpellAppearance appearance,
        float effectRadius, bool showBoundary)
    {
        this.seed = seed;
        this.appearance = appearance;
        radius = effectRadius * Density;
        int size = 2 * CeilToInt(radius) + 12;
        middle = Vector2.one * (size * .5f);
        this.showBoundary = showBoundary || radius != BaseRadius || appearance.Target > 1f;
        ground = new PixelWorldCanvas(parent, "霜地 · 霜纹", RenderSortingLayerNames.Objects_4, -95,
            size, size, Density);
        ground.Place(centre, false);
        if (appearance.Target <= 1f) return;

        outerFrost = new PixelWorldCanvas(parent, "霜地巨相 · 铺霜", RenderSortingLayerNames.Objects_4, -96,
            GiantSize, GiantSize, Density);
        ridges = new PixelWorldCanvas(parent, "霜地巨相 · 冰脊", RenderSortingLayerNames.EffectsTop_5, 0,
            GiantSize, GiantSize, Density);
        outerFrost.Place(centre, false);
        ridges.Place(centre, false);
    }

    internal void Place(Vector3 point, Vector3 size)
    {
        ground.Place((Vector2)point + Vector2.up * point.z, false);
        ground.SetWorldScale(size.x, size.y);
    }

    /// <summary>先铺深蓝的霜心和错时舒展的分枝，边缘在结算时点亮，再先亮后暗地散去。</summary>
    /// <param name="warning">预告完成的比例。</param>
    /// <param name="after">结算后经过的世界秒数，负值表示仍在预告。</param>
    /// <returns>本帧巨相实际画出的贴地半径和最高冰脊的离地高度，单位为地块。</returns>
    internal (float GroundRadius, float Height) Draw(float warning, float after)
    {
        ground.Clear();
        float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.09f, EndTime, after));
        if (opacity > 0f)
        {
            float reach = radius * Lerp(.12f, 1f, SmoothStep(0f, 1f, warning));
            float flash = after < 0f ? 0f : 1f - Clamp01(after / .14f);
            ground.Disc(middle, 4.2f, 3.5f, Shadow, .82f * opacity);
            ground.Disc(middle + Vector2.up, 2.3f, 1.8f, Ice, .85f * opacity);
            for (int index = 0; index < Branches; index++)
                DrawBranch(index, reach, flash, opacity);
            if (showBoundary && warning > 0f)
                DrawBoundary(opacity * SmoothStep(0f, 1f, warning));
        }
        ground.Publish();
        return outerFrost != null && after >= 0f ? DrawGiant(after) : default;
    }

    /// <summary>在原来会减速的圆周上画短线，外圈铺开的装饰霜枝使用较暗的颜色。</summary>
    /// <param name="opacity">正常霜纹还剩的可见程度。</param>
    private void DrawBoundary(float opacity)
    {
        const int segments = 20;
        for (int index = 0; index < segments; index++)
        {
            float angle = index * (2f * PI / segments);
            Vector2 from = middle + new Vector2(Cos(angle), Sin(angle)) * radius;
            Vector2 to = middle + new Vector2(Cos(angle + .16f), Sin(angle + .16f)) * radius;
            ground.Bar(from, to, 1.5f, Shadow, .85f * opacity);
            ground.Bar(from, to, .85f, Edge, .96f * opacity);
        }
    }

    /// <summary>先从原有霜纹向外长出低亮的侧枝，冰脊在霜枝越过各自根部后依次抬高。</summary>
    /// <param name="after">原有减速结算后经过的世界秒数。</param>
    /// <returns>本帧已画到的最大铺霜半径和最高冰脊的离地高度。</returns>
    private (float GroundRadius, float Height) DrawGiant(float after)
    {
        float clock = Clamp01(after / GrowthTime);
        float fade = SmoothStep(0f, 1f, InverseLerp(RetreatAt, EndTime, after));
        float spread = radius * (appearance.Target - 1f);
        float growing = radius * (appearance.At(after, appearance.Seconds > 0f ? GrowthTime : 0f) - 1f);
        float reach = radius + growing * Lerp(1f, .73f, fade);
        float opacity = SmoothStep(0f, 1f, InverseLerp(0f, 8f, growing)) * (1f - fade);
        float pixelScale = Max(1f, (radius + spread * 1.4f) / (GiantSize * .5f - 16f));
        outerFrost.SetWorldScale(pixelScale);
        ridges.SetWorldScale(pixelScale);
        outerFrost.Clear();
        ridges.Clear();
        float covered = radius / pixelScale, highest = 0f;
        if (opacity > 0f)
        {
            for (int index = 0; index < GiantBranches; index++)
            {
                var branch = DrawGiantBranch(index, reach / pixelScale, spread / pixelScale, radius / pixelScale,
                    clock, fade, opacity);
                covered = Max(covered, branch.Reach);
                highest = Max(highest, branch.Height);
            }
        }
        outerFrost.Publish();
        ridges.Publish();
        return (covered * pixelScale / Density, highest * pixelScale / Density);
    }

    /// <summary>一条巨相霜枝先铺根与侧枝，再立起两侧高低不同的晶片。</summary>
    /// <param name="index">霜枝的固定序号。</param>
    /// <param name="reach">本帧可见霜纹推到的半径，单位为画布像素。</param>
    /// <param name="spread">外缘比原来作用区多伸出的画布像素。</param>
    /// <param name="radius">原有作用半径在巨相画布上占的像素。</param>
    /// <param name="clock">巨相已用去的生长时间比例。</param>
    /// <param name="fade">整片霜正在消退的比例。</param>
    /// <param name="opacity">本帧巨相的可见程度。</param>
    /// <returns>本枝铺到的最远地面位置与冰脊高度，单位为画布像素。</returns>
    private (float Reach, float Height) DrawGiantBranch(int index, float reach, float spread, float radius,
        float clock, float fade, float opacity)
    {
        float noise = PixelMotion.Noise(seed, index + Branches);
        float angle = (index + .46f * noise) * (2f * PI / GiantBranches);
        Vector2 outward = new(Cos(angle), Sin(angle));
        Vector2 side = new(-outward.y, outward.x);
        float turn = index % 2 == 0 ? 1f : -1f;
        Vector2 start = outward * (radius * .87f);
        float rootDistance = index % 2 == 0 ? Lerp(.14f, .25f, noise) : Lerp(.42f, .64f, noise);
        Vector2 root = outward * (radius + spread * rootDistance) + side * (spread * .042f * turn);
        float tipReach = index % 4 == 0 ? 1f : Lerp(.81f, .96f, noise);
        Vector2 tip = outward * (radius + spread * tipReach);
        Vector2 fork = Vector2.Lerp(root, tip, .64f) - side * (spread * .13f * turn);
        float inner = DrawSeam(outerFrost, GiantMiddle, start, root, reach, 2.2f, opacity * .63f);
        float outer = DrawSeam(outerFrost, GiantMiddle, root, tip, reach, 1.45f, opacity * .54f);
        float sideways = DrawSeam(outerFrost, GiantMiddle, root, fork, reach, 1.05f, opacity * .48f);
        float covered = Max(inner, Max(outer, sideways));

        float lifted = SmoothStep(0f, 1f, InverseLerp(root.magnitude, root.magnitude + spread * .19f, reach));
        lifted *= SmoothStep(0f, 1f, InverseLerp(.12f + .19f * noise, 1f, clock));
        float height = spread * Lerp(.13f, .32f, 1f - noise) * lifted * (1f - .62f * fade);
        if (height < 1f) return (covered, 0f);

        float breadth = Min(14f, height * .30f);
        Vector2 foot = GiantMiddle + root;
        outerFrost.Disc(foot, 1.2f * breadth, .42f * breadth, Shadow, .61f * opacity);
        DrawCrystal(ridges, foot, foot + new Vector2(.24f * height * turn, -height),
            Vector2.right * breadth, opacity * lifted, 0f);
        Vector2 near = foot + new Vector2(-.74f * breadth * turn, breadth * .26f);
        DrawCrystal(ridges, near, near + new Vector2(-.19f * height * turn, -.59f * height),
            Vector2.right * (.60f * breadth), opacity * lifted * .86f, 0f);
        return (covered, height);
    }

    /// <summary>一条霜枝沿不规则的折线长出侧枝，抵近外沿后露出有厚度的冰片。</summary>
    /// <param name="index">霜枝的固定序号。</param>
    /// <param name="reach">霜纹目前铺到的像素距离。</param>
    /// <param name="flash">结算瞬间的亮度。</param>
    /// <param name="opacity">地面纹样的可见程度。</param>
    private void DrawBranch(int index, float reach, float flash, float opacity)
    {
        float variation = PixelMotion.Noise(seed, index);
        float angle = (index + .58f * variation) * (2f * PI / Branches);
        Vector2 outwards = new(Cos(angle), Sin(angle));
        Vector2 side = new(-outwards.y, outwards.x);
        float layoutScale = radius / BaseRadius;
        Vector2 bend = (outwards * Lerp(9f, 14f, variation) + side * Lerp(-3f, 3f, variation)) * layoutScale;
        Vector2 tip = outwards * (radius * Lerp(.82f, .94f, variation));
        Vector2 fork = Vector2.Lerp(bend, tip, .40f);
        Vector2 point = outwards * (radius * .76f) + side * ((variation < .5f ? -7f : 8f) * layoutScale);

        DrawSeam(ground, middle, Vector2.zero, bend, reach, Lerp(1.3f, 2.25f, variation), opacity);
        DrawSeam(ground, middle, bend, tip, reach, Lerp(.9f, 1.6f, variation), opacity);
        DrawSeam(ground, middle, fork, point, reach - (1.2f + variation), .88f, opacity);

        float growth = InverseLerp(tip.magnitude - 5f, tip.magnitude + 1f, reach);
        if (growth <= 0f) return;

        Vector2 basePoint = middle + tip - outwards * 4f;
        Vector2 crest = basePoint + (outwards * 4f + side * 1.4f) * growth;
        DrawCrystal(ground, basePoint, crest, side * Lerp(1.2f, 2.1f, variation), opacity * growth, flash);
        if (flash > 0f)
        {
            Vector2 chip = middle + outwards * (radius * .97f) - side * 2f;
            ground.Box(chip.x, chip.y, 1f, 1f, Edge, opacity * flash);
        }
    }

    /// <summary>让冻痕从近端向远端分段延伸，用暗边托住断续的亮脊。</summary>
    /// <param name="canvas">地面霜纹所在的画布。</param>
    /// <param name="middle">霜心在画布上的像素位置。</param>
    /// <param name="from">相对中心的起点。</param>
    /// <param name="to">相对中心的终点。</param>
    /// <param name="reach">霜纹目前铺到的像素距离。</param>
    /// <param name="width">这一段霜纹的半宽。</param>
    /// <param name="opacity">地面纹样的可见程度。</param>
    /// <returns>本段实际画到离霜心多远，单位为画布像素。</returns>
    private static float DrawSeam(PixelWorldCanvas canvas, Vector2 middle, Vector2 from, Vector2 to, float reach,
        float width, float opacity)
    {
        float portion = InverseLerp(from.magnitude, to.magnitude, reach);
        if (portion <= 0f) return 0f;

        Vector2 edge = Vector2.Lerp(from, to, portion);
        Vector2 start = middle + from;
        Vector2 end = middle + edge;
        canvas.Bar(start, end, width + .56f, Shadow, .77f * opacity);
        canvas.Bar(start, end, width * .72f, Blue, .88f * opacity);
        canvas.Bar(Vector2.Lerp(start, end, .27f), end, .55f, Ice, .95f * opacity);
        return edge.magnitude;
    }

    /// <summary>创建一张只覆盖人物脚边的小画布。</summary>
    /// <param name="parent">所属世界的画层根。</param>
    internal static PixelWorldCanvas CreateFoot(Transform parent) =>
        new(parent, "霜地 · 脚霜", RenderSortingLayerNames.EffectsTop_5, 1, 20, 16, Density);

    /// <summary>脚边先亮一下，低矮的两片冰晶保持到实际减速的收尾。</summary>
    /// <param name="canvas">跟着人物移动的脚霜画层。</param>
    /// <param name="foot">实际脚部位置和离地高度。</param>
    /// <param name="age">真实状态已经持续的世界秒数。</param>
    /// <param name="duration">真实状态经战力压制后的世界秒数。</param>
    internal static void DrawFoot(PixelWorldCanvas canvas, Vector3 foot, float age, float duration)
    {
        float flash = 1f - Clamp01(age / .16f);
        float opacity = SmoothStep(0f, 1f, InverseLerp(0f, Min(.23f, duration * .5f), duration - age));
        float width = Lerp(3.3f, 5.4f, flash) * Lerp(.69f, 1f, opacity);
        canvas.Place(new Vector2(foot.x, foot.y + Max(0f, foot.z)), false);
        canvas.Clear();
        canvas.Disc(FootMiddle + Vector2.up, width + .8f, 1.7f, Shadow, .91f * opacity);
        canvas.Disc(FootMiddle + Vector2.up, width, 1.05f, Ice, opacity);

        Vector2 left = FootMiddle + new Vector2(-width * .55f, .6f);
        Vector2 right = FootMiddle + new Vector2(width * .60f, .4f);
        DrawCrystal(canvas, left, left + new Vector2(-1.7f, -Lerp(2f, 4.3f, flash)),
            Vector2.right * 1.35f, opacity, flash);
        DrawCrystal(canvas, right, right + new Vector2(2.1f, -Lerp(2.4f, 4.9f, flash)),
            Vector2.right * 1.7f, opacity, flash);
        canvas.Publish();
    }

    /// <summary>以深色背面、蓝色切面和一道细亮边画一片冰晶。</summary>
    /// <param name="canvas">冰晶所在的画层。</param>
    /// <param name="foot">冰晶的根部。</param>
    /// <param name="tip">冰晶的尖端。</param>
    /// <param name="edge">从根部伸向侧边的像素宽度。</param>
    /// <param name="opacity">冰晶的可见程度。</param>
    /// <param name="flash">晶边的短亮程度。</param>
    private static void DrawCrystal(PixelWorldCanvas canvas, Vector2 foot, Vector2 tip, Vector2 edge,
        float opacity, float flash)
    {
        Vector2 dark = foot + edge;
        Vector2 bright = foot - edge * .85f;
        Vector2 facet = Vector2.Lerp(foot, tip, .33f);
        canvas.Poly(Shadow, opacity, bright, tip, dark);
        canvas.Poly(Blue, opacity, foot, tip, Vector2.Lerp(dark, facet, .38f));
        canvas.Poly(Ice, opacity, Vector2.Lerp(bright, facet, .33f), tip, facet);
        canvas.Bar(facet, tip, .48f, flash > .6f ? Glint : Edge, opacity * Lerp(.78f, 1f, flash));
    }

    /// <summary>释放固定在落点的画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        outerFrost?.Dispose();
        ridges?.Dispose();
    }
}
