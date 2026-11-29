using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿返潮的实际水头画暗水、卷起的浪壁和落回地面的水沫。</summary>
internal sealed class WashCircleGrandDrawing : IDisposable
{
    /// <summary>每格像素数、卷浪弧段数和清毒时的分流寿命。</summary>
    private const int Density = 14, Sectors = 36;
    private const float SplitLife = .43f;

    /// <summary>两张画层分别放脚下的厚水和人身前的卷浪。</summary>
    private readonly PixelWorldCanvas ground, volume;
    private readonly Vector2 centre, middle;
    private readonly float flowAngle, radius, spread, drain;
    private readonly SpellAppearance appearance;
    private readonly Func<Vector2, bool> canFlow;

    /// <summary>画层为落点边缘的真实高度预留空间，并使用同一份通水规则。</summary>
    /// <param name="root">正式施放托管的原版场景节点。</param>
    /// <param name="centre">实际点选的地面圆心。</param>
    /// <param name="flowAngle">小水舌错时展开所用的角度起点。</param>
    /// <param name="radius">本阵位实际能清毒的半径。</param>
    /// <param name="spread">水头走到外沿的时间。</param>
    /// <param name="drain">一处水痕退尽的时间。</param>
    /// <param name="appearance">浪壁的高度和长成时间。</param>
    /// <param name="canFlow">和结算共用的通水检查。</param>
    internal WashCircleGrandDrawing(Transform root, Vector2 centre, float flowAngle, float radius,
        float spread, float drain, SpellAppearance appearance, Func<Vector2, bool> canFlow)
    {
        this.centre = centre;
        this.flowAngle = flowAngle;
        this.radius = radius;
        this.spread = spread;
        this.drain = drain;
        this.appearance = appearance;
        this.canFlow = canFlow;
        int size = 2 * Mathf.CeilToInt((radius + CrestHeight + 1f) * Density);
        middle = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(root, "返潮巨相 · 暗水", RenderSortingLayerNames.EffectsBack_3, 0,
            size, size, Density);
        volume = new PixelWorldCanvas(root, "返潮巨相 · 卷浪", RenderSortingLayerNames.EffectsTop_5, 0,
            size, size, Density);
        ground.Place(centre, false);
        volume.Place(centre, false);
    }

    /// <summary>每提高一档外观倍率时，浪墙增加的地块高度。</summary>
    private const float HeightPerScale = 1.05f;

    /// <summary>为卷起和向外翻落的浪唇预留画布的真实高度。</summary>
    private float CrestHeight => Mathf.Min(8.4f, HeightPerScale * (appearance.Target - 1f));

    /// <summary>先画脚下湿面，再画随水头起伏的潮墙和实际清毒产生的分流。</summary>
    /// <param name="time">本阵位出水以来的世界时间。</param>
    /// <param name="splits">真正移除毒层的脚点、来向和时点。</param>
    internal void Draw(float time, List<(Vector2 Foot, Vector2 Direction, float Time)> splits)
    {
        ground.Clear();
        volume.Clear();
        float crest = Mathf.Min(CrestHeight, HeightPerScale * (appearance.At(time, appearance.Seconds) - 1f));
        float settle = Mathf.Clamp01((time - spread) / drain);
        float envelope = Mathf.SmoothStep(0f, 1f, time / .24f) * (1f - Mathf.SmoothStep(0f, 1f, settle));
        float angleStep = 2f * Mathf.PI / Sectors;

        // 先画屏幕较远侧，再让朝镜头的一侧挡住背浪。遇墙在真实落脚边缘切断。
        for (int index = 0; index < Sectors; index++)
        {
            int segment = index < Sectors / 2 ? index : Sectors - 1 - (index - Sectors / 2);
            float a = segment * angleStep, b = a + angleStep;
            Vector2 left = Front(a, time), right = Front(b, time);
            if (left.sqrMagnitude <= .001f || !canFlow(centre + left) ||
                !canFlow(centre + right) || !canFlow(centre + (left + right) * .5f))
                continue;
            DrawCrest(left, right, a, b, crest, envelope, settle, time);
        }
        foreach (var split in splits)
        {
            float age = (time - split.Time) / SplitLife;
            if (age >= 1f) continue;
            DrawSplit(split.Foot, split.Direction, age);
        }
        ground.Publish();
        volume.Publish();
    }

    /// <summary>按结算用的水头时钟找出这一角度此刻走到的实际位置。</summary>
    /// <param name="angle">相对地图横轴的弧度。</param>
    /// <param name="time">本阵位已经出水的时间。</param>
    private Vector2 Front(float angle, float time)
    {
        float lower = 0f, upper = 1f;
        for (int sample = 0; sample < 8; sample++)
        {
            float radial = (lower + upper) * .5f;
            if (WashCircleCast.Arrival(radial, angle - flowAngle, spread) <= time) lower = radial;
            else upper = radial;
        }
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (lower * radius);
    }

    /// <summary>在同一段水脚上叠深浅水面、倾斜浪壁、卷唇和落水颗粒。</summary>
    /// <param name="left">该段的第一个贴地端点。</param>
    /// <param name="right">该段的第二个贴地端点。</param>
    /// <param name="a">第一个端点相对地图横轴的弧度。</param>
    /// <param name="b">第二个端点相对地图横轴的弧度。</param>
    /// <param name="crest">卷浪此刻可达的高度。</param>
    /// <param name="envelope">浪壁整体的成形和回落比例。</param>
    /// <param name="settle">水头走到外沿后的退水比例。</param>
    /// <param name="time">该阵位出水以来的世界秒数。</param>
    private void DrawCrest(Vector2 left, Vector2 right, float a, float b,
        float crest, float envelope, float settle, float time)
    {
        Vector2 rootA = middle + left * Density, rootB = middle + right * Density;
        Vector2 tailA = Vector2.Lerp(rootA, middle, .4f + .24f * settle);
        Vector2 tailB = Vector2.Lerp(rootB, middle, .4f + .24f * settle);
        float current = time * 7.6f + flowAngle;
        float heightA = crest * envelope * (.64f + .23f * Mathf.Sin(a * 3f - current) + .13f * Mathf.Cos(a * 7f + current));
        float heightB = crest * envelope * (.64f + .23f * Mathf.Sin(b * 3f - current) + .13f * Mathf.Cos(b * 7f + current));
        float roll = Mathf.Lerp(.43f, .57f, settle);
        Vector2 rise = Vector2.up * Density;
        Vector2 shoulderA = rootA + (rise - left.normalized * (Density * .12f)) * (heightA * .72f);
        Vector2 shoulderB = rootB + (rise - right.normalized * (Density * .12f)) * (heightB * .72f);
        Vector2 topA = rootA + (Vector2.up * .91f + left.normalized * roll) * (heightA * Density);
        Vector2 topB = rootB + (Vector2.up * .91f + right.normalized * roll) * (heightB * Density);
        float side = Mathf.Sin((a + b) * .5f);
        float water = envelope * (.64f + .18f * side);
        ground.Poly("#183e53", water, rootA, rootB, tailB, tailA);
        ground.Bar(rootA, rootB, 1.4f + 1.7f * settle, "#92dcd3", envelope * .72f);

        volume.Poly("#225567", envelope * .88f, rootA, rootB, shoulderB, shoulderA);
        volume.Poly("#73bebc", envelope * (.62f - .16f * side),
            Vector2.Lerp(rootA, shoulderA, .28f), Vector2.Lerp(rootB, shoulderB, .43f), shoulderB, shoulderA);
        float tip = .5f + .5f * Mathf.Sin(a * 8f - current * 1.6f);
        volume.Poly("#478e98", envelope * (.62f + .25f * tip), shoulderA, shoulderB, topB, topA);
        if (tip > .31f)
        {
            volume.Poly("#94d1c8", envelope * tip, Vector2.Lerp(shoulderA, topA, .44f),
                Vector2.Lerp(shoulderB, topB, .63f), topB, topA);
            volume.Bar(topA, topB, .7f + 1.8f * envelope * tip, "#ddf5e2", envelope);
        }
        if (tip > .59f && settle > 0f)
        {
            Vector2 droplet = Vector2.Lerp(rootA, topA, Mathf.Sin(settle * Mathf.PI) * .92f);
            volume.Disc(droplet, 1.3f + 1.2f * tip, 2f, "#e7f7ec", 1f - settle);
        }
    }

    /// <summary>分流从确认清毒的真实脚点向两边折开，再露出干地。</summary>
    /// <param name="foot">实际清除中毒发生的脚点。</param>
    /// <param name="along">水头经过脚点时的行进方向。</param>
    /// <param name="age">分流已过去的寿命比例。</param>
    private void DrawSplit(Vector2 foot, Vector2 along, float age)
    {
        Vector2 normal = new(-along.y, along.x);
        Vector2 point = middle + (foot - centre) * Density;
        float fan = (4f + 10f * age);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 turn = point + (normal * side * .55f + along * .26f) * fan;
            Vector2 tip = point + (normal * side * .77f + along * 1.02f) * fan;
            if (!canFlow(centre + (tip - middle) / Density)) continue;
            volume.Bar(point - along * 3f, turn, 2.8f * (1f - age), "#e0fff3", 1f - age);
            volume.Bar(turn, tip, 1.8f * (1f - age), "#95d4ce", 1f - age);
        }
    }

    /// <summary>世界切换或施放结束时归还两张画层。</summary>
    public void Dispose()
    {
        volume.Dispose();
        ground.Dispose();
    }
}
