using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>洗梁巨相从掌前抽出带厚边的水幕，向屋檐翻下，再散成开裂的悬瀑。</summary>
/// <param name="root">本招的画层根节点。</param>
/// <param name="direction">从施术者朝向屋基的真实方向。</param>
/// <param name="seed">水幕褶皱的实例种子。</param>
/// <param name="appearance">水幕的外观倍率和增长时间。</param>
internal sealed class RinseTimberCanopy(Transform root, Vector2 direction, int seed, SpellAppearance appearance)
    : IDisposable
{
    /// <summary>统一像素密度及水幕的横向分段。</summary>
    private const int Size = 560, Density = 10, Ribs = 18;
    private const float ShoulderSweep = 2.45f;
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);
    private const string Ink = "#173752", Deep = "#225B79", Blue = "#347C96", Water = "#499EAE",
        Edge = "#77CDD0", White = "#D0F0DA";

    /// <summary>脚下暗影和离地水幕分别进入原版地图画层。</summary>
    private readonly PixelWorldCanvas ground = new(root, "洗梁 · 水幕地影", RenderSortingLayerNames.Objects_4,
        -84, Size, Size, Density);
    private readonly PixelWorldCanvas curtain = new(root, "洗梁 · 翻檐水幕", RenderSortingLayerNames.EffectsTop_5,
        1, Size, Size, Density);
    private readonly Vector2 side = new(-direction.y, direction.x);

    /// <summary>末帧的水冠位置和形状，屋火先熄时用来原地散水。</summary>
    internal Vector3? LastPoint { get; private set; }
    private float halfSpan, rise, fold, phase;

    /// <summary>先从掌前铺开肩部，再让主脊提起，收窄的水尖最终正对屋缘。</summary>
    /// <param name="hand">原版人物实际的掌前起点。</param>
    /// <param name="eave">原版屋身贴图读出的接触点。</param>
    /// <param name="travel">飞行进度。</param>
    /// <param name="gather">聚水进度。</param>
    /// <param name="duration">飞行世界秒数。</param>
    internal void Flight(Vector3 hand, Vector3 eave, float travel, float gather, float duration)
    {
        phase = travel;
        LastPoint = Vector3.Lerp(hand, eave, SmoothStep(0f, 1f, travel));
        float scale = appearance.At(travel * duration, appearance.Seconds);
        float build = InverseLerp(1f, 6f, scale);
        float spread = Max(.27f * gather, Pow(build, .36f));
        float landing = SmoothStep(0f, 1f, InverseLerp(.72f, 1f, travel));
        halfSpan = Lerp(.22f, 6.25f, spread) * Lerp(1f, 1.08f, landing);
        rise = Lerp(.26f, 8.4f, build) * Lerp(1f, .66f, landing);
        fold = Lerp(.28f, 5.10f, spread) * Lerp(1f, 1.13f, landing);
        DrawCanopy(LastPoint.Value, gather, 1f);
    }

    /// <summary>主体失去屋缘时，在飞行末帧收窄散开。</summary>
    /// <param name="age">散开的进度。</param>
    internal void Withdraw(float age)
    {
        if (LastPoint is { } point) DrawCanopy(point, 1f - .55f * age, 1f - age);
    }

    /// <summary>用错时接脊勾出暗底、流动厚面和折回的亮水边。</summary>
    /// <param name="tip">水尖所在的地图位置及高度。</param>
    /// <param name="size">当下形体收缩程度。</param>
    /// <param name="alpha">水体可见程度。</param>
    private void DrawCanopy(Vector3 tip, float size, float alpha)
    {
        Vector2 origin = tip;
        Prepare(origin);
        for (int index = 0; index < Ribs; index++)
        {
            var first = Rib(index, tip.z, size);
            var next = Rib(index + 1, tip.z, size);
            curtain.Poly(Ink, alpha, first.Foot, first.Crown, first.Back, next.Back, next.Crown, next.Foot);
            curtain.Poly(index % 3 == 0 ? Blue : Deep, alpha * .98f, first.Foot, first.Face,
                next.Face, next.Foot);
            curtain.Poly(index % 3 == 0 ? Edge : Water, alpha, first.Face, first.Crown, next.Crown, next.Face);
            curtain.Poly(index % 3 == 0 ? Water : Blue, alpha, first.Crown, first.Back, next.Back, next.Crown);
            if (index % 4 != 0)
                curtain.Bar(first.Crown, next.Crown, 1.6f, index % 4 == 1 ? White : Edge, alpha);
            if (index % 2 == 0 && halfSpan > .75f)
                curtain.Bar(Vector2.Lerp(first.Foot, first.Face, .30f), first.Face, 1.75f, Edge, alpha * .85f);
        }
        float width = halfSpan * size;
        float length = fold * size;
        Vector2 near = -side * width - direction * length * (ShoulderSweep + .22f);
        Vector2 far = side * width + direction * length * (ShoulderSweep - .22f);
        ground.Poly(Ink, alpha * .43f, Pixel(near, 0f), Pixel(Vector2.zero, 0f), Pixel(far, 0f),
            Pixel(far * .65f - direction * length, 0f), Pixel(near * .65f - direction * length, 0f));
        Publish();
    }

    /// <summary>按横向位置给褶皱独立高度、露底深浅和卷回距离，中央水尖保持在真实来向上。</summary>
    /// <param name="index">从水幕一肩到另一肩的取样编号。</param>
    /// <param name="height">主体水尖已离地的高度。</param>
    /// <param name="size">当下形体收缩程度。</param>
    private (Vector2 Foot, Vector2 Face, Vector2 Crown, Vector2 Back) Rib(int index, float height, float size)
    {
        float cross = 2f * index / Ribs - 1f;
        float outer = Abs(cross);
        float noise = PixelMotion.Noise(seed, index + 30);
        float crest = rise * size * (1f - .53f * outer) *
            (.91f + .12f * Sin(phase * 9f + noise * 5f));
        float sweep = fold * size;
        Vector2 foot = side * cross * halfSpan * size +
            direction * (sweep * (ShoulderSweep * cross - .22f * outer * outer));
        return (
            Pixel(foot, height + outer * crest * .18f),
            Pixel(foot - direction * sweep * .17f, height + crest * .73f),
            Pixel(foot - direction * sweep * (.35f + .22f * noise), height + crest),
            Pixel(foot - direction * sweep * (1.03f - .2f * outer), height + crest * (.55f + .15f * noise)));
    }

    /// <summary>水的各褶从屋缘附近错时折落，在真实屋身接触点留下短亮边。</summary>
    /// <param name="eave">本次确实熄火的屋身接触点。</param>
    /// <param name="age">从触屋到收尽的进度。</param>
    internal void Runoff(Vector3 eave, float age)
    {
        Prepare(eave);
        for (int index = 0; index < Ribs; index++)
        {
            float cross = (index + .5f) * 2f / Ribs - 1f;
            float noise = PixelMotion.Noise(seed, index + 30);
            float fall = Clamp01((age - .12f * noise) / .86f);
            float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(.32f, 1f, fall));
            if (alpha <= 0f) continue;
            Vector2 bend = side * (cross * halfSpan * Lerp(.88f, 1.20f, fall)) +
                direction * (fold * (ShoulderSweep * cross - .24f - .15f * noise + fall * .30f));
            float crown = Max(.25f, rise * (1f - Abs(cross) * .55f) * (1f - fall * fall));
            float bottom = Max(.05f, eave.z + crown - rise * (.58f + fall));
            Vector2 upper = Pixel(bend + side * (.38f + noise * .12f) + direction * .32f, eave.z + crown);
            Vector2 seam = Pixel(bend + direction * .74f, bottom);
            Vector2 lower = Pixel(bend - side * .22f - direction * .24f, bottom + .31f);
            Vector2 back = Pixel(bend - side * .53f - direction * .74f, eave.z + crown * .69f);
            curtain.Poly(Ink, alpha, upper, seam, lower, back);
            curtain.Poly(index % 3 == 0 ? Edge : Water, alpha, upper, seam, Vector2.Lerp(lower, back, .45f));
            curtain.Bar(upper, Vector2.Lerp(upper, seam, .62f), 1.55f, Edge, alpha);
            if (fall >= .23f)
            {
                Vector2 spray = Pixel(bend + direction * (.8f + fall * 1.1f), bottom * .45f);
                curtain.Disc(spray, 1.5f + noise * 2.3f, 2f + noise * 2.2f, Edge, alpha);
            }
        }
        float lip = 1f - SmoothStep(0f, 1f, InverseLerp(.10f, .58f, age));
        if (lip > 0f)
        {
            // 白沫从真正的屋缘触点向两肩压开，退时先断开亮沿，再落下小滴。
            float fan = SmoothStep(0f, 1f, InverseLerp(0f, .36f, age));
            Vector2 contact = Pixel(Vector2.zero, eave.z);
            Vector2 left = Pixel((-side - direction * .88f) * 4.1f * fan, eave.z * (1f - fan));
            Vector2 right = Pixel((side + direction * .47f) * 4.1f * fan, eave.z * (1f - fan));
            Vector2 basePoint = Pixel(-direction * (2.20f * fan + .35f), eave.z * (1f - .70f * fan));
            curtain.Poly(Blue, lip, contact, right, basePoint, left);
            curtain.Bar(contact, left, 3.2f, Edge, lip);
            curtain.Bar(contact, right, 3.2f, Edge, lip);
            curtain.Disc(contact, 4f + 7f * lip, 2.9f + 1.3f * lip, White, lip);
        }
        Publish();
    }

    /// <summary>沿地图平面定位两个画层，保留水幕高度到投影时处理。</summary>
    /// <param name="origin">画布的地图中心。</param>
    private void Prepare(Vector2 origin)
    {
        ground.Place(origin, false);
        curtain.Place(origin, false);
        ground.Clear();
        curtain.Clear();
    }

    /// <summary>把地图相对点和离地高度换成画布像素。</summary>
    /// <param name="offset">相对画布中心的地面位置。</param>
    /// <param name="height">离地高度。</param>
    private static Vector2 Pixel(Vector2 offset, float height) =>
        Middle + new Vector2(offset.x, -offset.y - height) * Density;

    /// <summary>提交脚下暗形与空中主体。</summary>
    private void Publish()
    {
        ground.Publish();
        curtain.Publish();
    }

    /// <summary>巨相余水接入普通守檐动作时先撤去大幕。</summary>
    internal void Clear()
    {
        ground.Clear();
        curtain.Clear();
        Publish();
    }

    /// <summary>随原术结束回收画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        curtain.Dispose();
    }
}
