using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Visuals.WorldEffects;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿返潮的实际水头画暗水、卷起的浪壁和落回地面的水沫。</summary>
internal sealed class WashCircleGrandDrawing : IDisposable
{
    /// <summary>每格像素数、卷浪弧段数和清毒时的分流寿命。</summary>
    private const int Density = 11, Sectors = 36;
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
    private const float HeightPerScale = .64f;

    /// <summary>为卷起和向外翻落的浪唇预留画布的真实高度。</summary>
    private float CrestHeight => Mathf.Min(2.43f, HeightPerScale * (appearance.Target - 1f));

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
        // 世界里向北，画布里行号减小。通水检查用原来的地面偏移，投影只做一次。
        float current = time * 7.6f + flowAngle;
        float wave = .5f + .5f * Mathf.Sin(a * 8f - current * 1.6f);
        float peak = crest * envelope * (.13f + .71f * wave + .16f * Mathf.Cos(b * 3f + current));
        Vector2 rootA = Pixel(left), rootB = Pixel(right);
        float foot = centre.y + (left.y + right.y) * .5f;
        volume.Bind(WorldPlane.Upright(foot), 31);
        Vector2 core = Vector2.Lerp(rootA, rootB, .5f);
        Vector2 top = core + (Vector2.down - Screen(left.normalized) * .38f) * (peak * Density);
        Vector2 nose = Vector2.Lerp(top, rootB, .36f) + (rootB - rootA) * .21f;
        ground.Bar(rootA, rootB, 1.4f + 1.7f * settle, "#92dcd3", envelope * .72f);
        ground.Bar(core, Vector2.Lerp(core, middle, .26f), 1.58f, "#183e53", envelope * .42f);
        if (peak <= .08f) return;
        Brushwork.Plume(volume, rootA, top, nose, 1.57f + 3.23f * wave, Pigment.Glass, envelope * .81f);
        if (wave > .48f)
        {
            volume.Bar(nose, rootB, .92f, "#94d1c8", envelope);
            var droplet = nose + Vector2.down * (wave * 5.41f) + (rootB - rootA) * .33f;
            volume.Disc(droplet, .87f + wave, 1.3f, "#e7f7ec", envelope);
        }
    }

    private static Vector2 Screen(Vector2 point) => new(point.x, -point.y);
    private Vector2 Pixel(Vector2 offset) => middle + Screen(offset) * Density;

    /// <summary>分流从确认清毒的真实脚点向两边折开，再露出干地。</summary>
    /// <param name="foot">实际清除中毒发生的脚点。</param>
    /// <param name="along">水头经过脚点时的行进方向。</param>
    /// <param name="age">分流已过去的寿命比例。</param>
    private void DrawSplit(Vector2 foot, Vector2 along, float age)
    {
        Vector2 normal = new(-along.y, along.x);
        volume.Bind(WorldPlane.Upright(foot.y), 4);
        Vector2 point = Pixel(foot - centre);
        along = Screen(along);
        normal = Screen(normal);
        float fan = (4f + 10f * age);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 turn = point + (normal * side * .55f + along * .26f) * fan;
            Vector2 tip = point + (normal * side * .77f + along * 1.02f) * fan;
            if (!canFlow(centre + Screen(tip - middle) / Density)) continue;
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
