using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class PrismBurstCast
{
    /// <summary>随本次施放结束而回收的巨相画层。</summary>
    private PrismBurstGrandDrawing grand;
}

/// <summary>迸光的亮结长成多面棱晶，爆开时裂出四道落回实际射线的光脊。</summary>
internal sealed class PrismBurstGrandDrawing : IDisposable
{
    /// <summary>爆开之后，棱脊与触点碎片的收光时间。</summary>
    internal const float FadeFor = .88f;

    /// <summary>固定像素密度及棱晶从暗到亮的四层材料色。</summary>
    private const int Density = 16, Size = 384;
    private const string Shadow = "#40334F", Violet = "#886389", Amber = "#B87655",
        Gold = "#F5BF6E", Pearl = "#FFF4C4";

    /// <summary>地面阴面和离地棱面的画层，以及该亮结的增长计划。</summary>
    private readonly PixelWorldCanvas ground, prism;
    private readonly SpellAppearance appearance;

    /// <summary>把两层画布锚在实际聚光的地面位置。</summary>
    /// <param name="root">本次施放托管的显示节点。</param>
    /// <param name="centre">亮结在地图上的中心。</param>
    /// <param name="appearance">蓄势的增长速度和终点外观。</param>
    internal PrismBurstGrandDrawing(Transform root, Vector2 centre, SpellAppearance appearance)
    {
        this.appearance = appearance;
        ground = new PixelWorldCanvas(root, "迸光巨相 · 地脊", RenderSortingLayerNames.Objects_4, -103,
            Size, Size, Density);
        prism = new PixelWorldCanvas(root, "迸光巨相 · 折晶", RenderSortingLayerNames.Objects_4, -69,
            Size, Size, Density);
        Place(centre);
    }

    internal void Place(Vector2 centre)
    {
        ground.Place(centre, false);
        prism.Place(centre, false);
    }

    /// <summary>先长出立体亮结，再按实际裁切的四支射线依次铺下棱面，最后留下触点碎片。</summary>
    /// <param name="time">本个亮结的世界时钟。</param>
    /// <param name="age">爆开后的时间，负值表示尚未爆开。</param>
    /// <param name="rays">遇墙截断后的实际光束。</param>
    /// <param name="glints">爆开时采到的挡面和触脚点。</param>
    internal void Draw(float time, float age, IReadOnlyList<PrismBurstCast.Ray> rays,
        IReadOnlyList<PrismBurstCast.Glint> glints)
    {
        ground.Clear();
        prism.Clear();
        float growthClock = age < 0f ? time : time - age;
        float growth = Clamp(appearance.At(growthClock, appearance.Seconds) - 1f, 0f, 8f);
        float charge = SmoothStep(0f, 1f, Clamp01(growthClock / .23f));
        float fade = Clamp01(age / FadeFor);
        float lift = (.45f + growth * 1.34f) * charge;
        float alpha = charge * (1f - fade * fade);
        if (lift > .02f && alpha > 0f)
        {
            float width = (.28f + growth * .49f) * charge;
            DrawKnot(rays[0].Direction, width, lift, fade, alpha);
            if (age >= 0f)
            {
                for (int index = 0; index < rays.Count; index++)
                    DrawRidge(rays[index], index, age, width, lift, alpha);
                foreach (PrismBurstCast.Glint glint in glints)
                    DrawFragments(glint, rays[glint.RayIndex], age, lift, alpha);
            }
        }
        ground.Publish();
        prism.Publish();
    }

    /// <summary>以四边形底座撑起多面棱晶，爆开后冠顶先回落，四边依次暗下来。</summary>
    /// <param name="axis">真实出手朝向。</param>
    /// <param name="width">实际看到的棱晶半宽。</param>
    /// <param name="lift">成形时冠顶离地高度。</param>
    /// <param name="fade">爆开后的消退进度。</param>
    /// <param name="alpha">本拍可见度。</param>
    private void DrawKnot(Vector2 axis, float width, float lift, float fade, float alpha)
    {
        Vector2 side = new(-axis.y, axis.x);
        float collapse = SmoothStep(0f, 1f, fade);
        float standing = lift * (1f - collapse);
        float spread = width * (1f - .56f * collapse);
        Vector2 a = Pixel(axis * spread), b = Pixel(side * spread);
        Vector2 c = Pixel(-axis * spread), d = Pixel(-side * spread);
        Vector2 crown = Pixel(-axis * spread * .19f, standing);
        Vector2 shoulder = Pixel((side * .68f + axis * .24f) * spread, standing * .55f);
        Vector2 otherShoulder = Pixel((-side * .75f + axis * .16f) * spread, standing * .42f);
        Vector2 fold = Pixel(axis * spread * .43f, standing * .57f);
        ground.Poly(Shadow, alpha * .47f, a, b, c, d);
        prism.Poly(Shadow, alpha, c, b, shoulder, crown, otherShoulder, d);
        prism.Poly(Violet, alpha, c, b, shoulder, crown);
        prism.Poly(Amber, alpha, d, a, fold, otherShoulder);
        prism.Poly(Gold, alpha, a, b, shoulder, crown, fold);
        prism.Poly(Pearl, alpha, otherShoulder, crown, fold);
        prism.Bar(Vector2.Lerp(crown, fold, .23f), Vector2.Lerp(b, shoulder, .82f), 3f, Pearl, alpha);
        prism.Bar(Vector2.Lerp(crown, otherShoulder, .40f), Vector2.Lerp(d, a, .74f), 2f, Gold, alpha);
    }

    /// <summary>每一翼从真实光束的中心延伸到实际端点，暗底贴到地面，亮面有立脊和折线。</summary>
    /// <param name="ray">该翼的实际方向、长度与挡点。</param>
    /// <param name="index">这一翼分到的折亮时序。</param>
    /// <param name="age">距实际爆开的世界秒数。</param>
    /// <param name="width">立脊的侧边宽度。</param>
    /// <param name="lift">棱晶的离地尺度。</param>
    /// <param name="alpha">同一亮结的可见度。</param>
    private void DrawRidge(PrismBurstCast.Ray ray, int index, float age, float width, float lift, float alpha)
    {
        float beat = age - .024f * index;
        if (ray.Reach <= .02f || beat < 0f) return;
        float open = SmoothStep(.20f, 1f, Clamp01(beat / .095f));
        float fall = SmoothStep(0f, 1f, Clamp01((beat - .21f) / .53f));
        float energy = alpha * (1f - fall);
        if (energy <= .01f) return;
        Vector2 end = ray.Direction * (ray.Reach * open);
        Vector2 half = ray.Side * ray.HalfWidth;
        Vector2 tip = Pixel(end);
        ground.Poly(Gold, energy * .90f, Pixel(half), Pixel(end + half), Pixel(end - half), Pixel(-half));
        Vector2 shoulder = ray.Side * (width * .93f * (1f - fall));
        float rise = lift * open * (1f - fall);
        Vector2 high = Pixel(end * .30f + shoulder * .22f, rise * .73f);
        Vector2 shoulderTip = Pixel(end * .74f + shoulder, rise * .44f);
        Vector2 crease = Pixel(end * .56f - shoulder, rise * .35f);
        Vector2 heel = Pixel(shoulder * .58f, rise * .16f);
        Vector2 seam = Pixel(end * .55f, rise * .44f);
        prism.Poly(Shadow, energy, heel, shoulderTip, tip, crease, high);
        prism.Poly(Violet, energy, high, shoulderTip, tip, seam);
        prism.Poly(Amber, energy, heel, high, seam, crease);
        prism.Poly(Gold, energy, high, seam, tip, crease);
        prism.Bar(high, seam, 4f, Pearl, energy);
        prism.Bar(seam, tip, 2.5f, Pearl, energy);
        prism.Bar(Vector2.Lerp(high, seam, .24f + open * .25f), crease, 2f, Pearl, energy);
    }

    /// <summary>只从已记录的触点或挡点抛出棱晶碎面，碎面在靠近原触点处收尽。</summary>
    /// <param name="glint">相对亮结的真实反馈位置。</param>
    /// <param name="ray">提供碎晶偏转方向的实际光束。</param>
    /// <param name="age">距触点出现的世界秒数。</param>
    /// <param name="lift">碎片可达到的参考高度。</param>
    /// <param name="alpha">棱晶整体的可见度。</param>
    private void DrawFragments(PrismBurstCast.Glint glint, PrismBurstCast.Ray ray, float age, float lift, float alpha)
    {
        for (int index = 0; index < 7; index++)
        {
            float flight = Clamp01((age - .018f * index) / (.31f + index * .035f));
            if (flight <= 0f || flight >= 1f) continue;
            Vector2 drift = (ray.Side * ((index - 3f) * .15f) - ray.Direction * (index % 3) * .12f) * flight;
            float rise = lift * (.32f + (index % 3) * .12f) * 4f * flight * (1f - flight);
            Vector2 shard = Pixel(glint.Offset + drift, rise);
            Vector2 edge = new(1.5f + index % 3, 2f + index % 2);
            prism.Poly(index % 2 == 0 ? Pearl : Gold, alpha * (1f - flight),
                shard - edge, shard + edge, shard + new Vector2(-edge.x, edge.y * .29f));
        }
    }

    /// <summary>把相对亮结的地面坐标与离地高度映到同一像素网格。</summary>
    /// <param name="offset">地面点相对亮结的位置。</param>
    /// <param name="height">该像素几何的可见高度。</param>
    private static Vector2 Pixel(Vector2 offset, float height = 0f) =>
        new(Size * .5f + offset.x * Density, Size * .5f - (offset.y + height) * Density);

    /// <summary>收掉地面和空中的画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        prism.Dispose();
    }
}
