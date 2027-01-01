using System;
using Cultiway.Const;
using Cultiway.Core.Visuals.WorldEffects;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.EmberStar;

/// <summary>烬星的暗核、内卷碎屑与贴地坍缩，独立于飞行火核的画法。</summary>
internal sealed class EmberStarDrawing : IDisposable
{
    private const float Density = 12f;
    private int side;
    private float fieldScale, baseY;
    private readonly Transform parent;
    private PixelWorldCanvas ground, air;
    private readonly Vector2[] outline = new Vector2[21];

    /// <summary>四代按当拍的轨迹和尺寸定位原画布。</summary>
    /// <param name="parent">共用画笔持有的画根。</param>
    internal EmberStarDrawing(Transform parent) => this.parent = parent;

    /// <summary>按当前世界位置摆放画层，尺寸超过现有画布时扩展。</summary>
    /// <param name="centre">地面的地图中心。</param>
    /// <param name="scale">地面范围倍率。</param>
    /// <param name="growth">暗核的当前外观倍率。</param>
    /// <param name="lift">轨迹提供的额外离地高度，单位为画布像素。</param>
    private void Place(Vector2 centre, float scale, float growth, float lift)
    {
        int required = CeilToInt(Max(220f * Max(1f, scale), 108f * growth) + lift * 2f);
        if (required > side)
        {
            ground?.Dispose();
            air?.Dispose();
            side = Max(required, CeilToInt(side * 1.25f));
            ground = new PixelWorldCanvas(parent, "烬星 · 地面", RenderSortingLayerNames.Objects_4, -95, side, side, Density);
            air = new PixelWorldCanvas(parent, "烬星 · 暗核", RenderSortingLayerNames.EffectsTop_5, 1, side, side, Density);
        }
        baseY = centre.y;
        ground.Place(centre, false);
        air.Place(centre, false);
    }

    public void Dispose()
    {
        ground?.Dispose();
        air?.Dispose();
    }

    /// <summary>用四代当前的姿态绘制原来的凝聚、坍缩或中断。</summary>
    /// <param name="position">实际中心与轨迹高度。</param>
    /// <param name="scale">本帧的地面范围倍率。</param>
    /// <param name="growth">本帧的暗核外观倍率。</param>
    /// <param name="time">凝火以来的世界秒数。</param>
    /// <param name="pull">牵引阶段的完成比例。</param>
    /// <param name="front">已扩展到的爆开距离。</param>
    /// <param name="burst">爆开以来的秒数，未爆开时为负。</param>
    /// <param name="fade">中断以来的秒数，仍在施放时为负。</param>
    internal void DrawAt(Vector3 position, float scale, float growth, float time, float pull, float front,
        float burst, float fade)
    {
        fieldScale = scale;
        float lift = Max(0f, position.z) * Density * .83f;
        Place(position, scale, growth, lift);
        Paint(time, pull, front, burst, fade, growth, lift);
    }

    /// <summary>两种施放共用同一套形状和画层。</summary>
    /// <param name="time">凝火以来的世界秒数。</param>
    /// <param name="pull">牵引阶段的完成比例。</param>
    /// <param name="front">已扩展到的爆开距离。</param>
    /// <param name="burst">爆开以来的秒数，未爆开时为负。</param>
    /// <param name="fade">中断以来的秒数，仍在施放时为负。</param>
    /// <param name="growth">暗核当前的外观倍率。</param>
    /// <param name="lift">轨迹提供的额外离地像素。</param>
    private void Paint(float time, float pull, float front, float burst, float fade, float growth, float lift)
    {
        ground.Clear();
        air.Clear();
        Vector2 point = Vector2.one * (side * .5f);
        if (burst >= 0f) Break(point, front * Density, burst, growth);
        else Capture(point, time, pull, fade, growth, lift);
        ground.Publish();
        air.Publish();
    }

    /// <summary>画暗核凝聚、碎屑抬升和中断时的收暗。</summary>
    /// <param name="foot">画布上的地面中心。</param>
    /// <param name="time">凝火以来的世界秒数。</param>
    /// <param name="progress">牵引阶段的完成比例。</param>
    /// <param name="fade">中断以来的秒数，仍在施放时为负。</param>
    /// <param name="growth">暗核当前的外观倍率。</param>
    /// <param name="lift">轨迹提供的额外离地像素。</param>
    private void Capture(Vector2 foot, float time, float progress, float fade, float growth, float lift)
    {
        float strength = fade < 0f ? Clamp01(time / .4f) : 1f - Clamp01(fade / .38f);
        float lifted = SmoothStep(0f, 1f, Clamp01(progress * 1.15f));
        float size = Lerp(4f, 20f, lifted) * Lerp(1f, growth, .72f);
        float descent = growth > 1f ? SmoothStep(0f, 1f, InverseLerp(.82f, 1f, progress)) : 0f;
        Vector2 core = foot - Vector2.up * ((4f + lifted * 27f * growth) * (1f - descent) + lift);
        if (growth > 1f) Inflow(foot, core, time, growth, lifted, strength);
        ground.Disc(foot, Density * EmberStarCast.PullRadius * fieldScale, Density * EmberStarCast.PullRadius * fieldScale, "#462a38", strength * .20f);
        ground.Disc(foot, size * 1.5f, size * .54f, "#23171f", strength * .66f);
        for (int i = 0; i < 61; i++)
        {
            float shift = Mathf.Repeat(time * (.43f + Noise(i, 1) * .36f) + Noise(i, 9), 1f);
            float radius = Density * Lerp(6.25f * fieldScale, .35f, shift);
            float angle = i * 2.39996f + time * .45f + shift * shift * 2.8f;
            Vector2 crumb = foot + new Vector2(Cos(angle), Sin(angle)) * radius;
            crumb.y -= Clamp01((shift - .74f) / .26f) * (lifted * 28f * growth * (1f - descent) + lift);
            float w = i % 5 == 0 ? 3.7f : 1.5f;
            float alpha = strength * Clamp01(shift * 7f) * Clamp01((1f - shift) * 12f);
            air.Poly(i % 5 == 0 ? "#483040" : i % 3 == 0 ? "#df9263" : "#9b423b", alpha,
                crumb + new Vector2(w, 0f), crumb + new Vector2(0f, -w), crumb - Vector2.right * w,
                crumb + new Vector2(-.3f, w * .67f));
        }
        for (int layer = 0; layer < 3; layer++)
        {
            for (int i = 0; i < outline.Length; i++)
            {
                float angle = i * PI * 2f / outline.Length;
                float edge = 1f + .13f * Sin(angle * 3f + time * 1.7f) + .10f * Sin(angle * 7f - time * 2.4f);
                outline[i] = core + new Vector2(Cos(angle), Sin(angle) * .85f) * (size * edge * (1f - layer * .11f));
                outline[i].y -= layer * size * .045f;
            }
            air.Poly(layer == 0 ? "#8b4138" : layer == 1 ? "#382538" : "#201822", strength, outline);
        }
        for (int i = 0; i < 7; i++)
        {
            float a = i * 2.4f + time * .54f;
            Vector2 spoke = new(Cos(a), Sin(a));
            Vector2 edge = new(-spoke.y, spoke.x);
            Vector2 root = core + spoke * (size * (.32f + Noise(i, 5) * .36f));
            air.Poly(i % 3 == 0 ? "#f4a05f" : "#9c423f", strength * .90f,
                root - edge * size * .30f, root + edge * size * .07f + spoke * size * .15f,
                root + edge * size * .26f, root + spoke * size * .025f);
        }
    }

    /// <summary>沿实际爆开前沿画冲击、石屑与逐渐变暗的地面。</summary>
    /// <param name="foot">画布上的地面中心。</param>
    /// <param name="radius">冲击已经扩展到的像素半径。</param>
    /// <param name="age">爆开以来的世界秒数。</param>
    /// <param name="growth">爆开时的暗核外观倍率。</param>
    private void Break(Vector2 foot, float radius, float age, float growth)
    {
        float strength = 1f - SmoothStep(0f, 1f, Clamp01((age - .09f) / .62f));
        ground.Disc(foot, radius * EmberStarCast.HeatReach, radius * EmberStarCast.HeatReach, "#ad4837",
            Clamp01(1f - age / EmberStarCast.HeatLifetime) * .22f);
        if (strength <= 0f) return;
        if (growth > 1f) Fall(foot, radius, age, growth);
        for (int i = 0; i < 29; i++)
        {
            float a = i * 2.39996f + .15f;
            Vector2 axis = new(Cos(a), Sin(a)), side = new(-axis.y, axis.x);
            float reach = radius * (.22f + Noise(i, 3) * .73f);
            Vector2 tip = foot + axis * reach;
            float w = (2f + Noise(i, 28) * 3f) * strength;
            ground.Poly(i % 4 == 0 ? "#ffc58b" : "#9b4239", strength * .85f,
                tip + axis * w, tip + side * w, tip - axis * w * 3.7f, tip - side * w * .54f);
            Vector2 loft = tip - Vector2.up * (radius * .44f * Sin(Clamp01(age / .65f) * PI) * Noise(i, 4));
            air.Box(loft.x, loft.y, w * .95f, w * .65f, i % 4 == 0 ? "#f9ab62" : "#4d2d40", strength);
        }
        float flash = Clamp01(1f - age / .112f);
        if (flash > 0f)
            air.Disc(foot - Vector2.up * (8f + 12f * flash), 20f * flash, 7f * flash, "#ffe4af", flash);
    }

    /// <summary>地壳沿六条弯曲的裂缝卷进暗核，各段先后抽离并在高处聚拢。</summary>
    private void Inflow(Vector2 foot, Vector2 core, float time, float growth, float lift, float strength)
    {
        float span = EmberStarCast.PullRadius * fieldScale * Density;
        float weight = Clamp01((growth - 1f) * .9f) * strength;
        for (int arm = 0; arm < 6; arm++)
        for (int joint = 0; joint < 4; joint++)
        {
            float travel = Repeat(time * .62f + joint * .25f + Noise(arm, 16) * .15f, 1f);
            float angle = arm * PI / 3f + time * .53f + travel * 1.22f;
            Vector2 axis = new(Cos(angle), Sin(angle));
            Vector2 tangent = new(-axis.y, axis.x);
            Vector2 root = foot + axis * (span * Lerp(.88f, .21f, travel));
            float rising = SmoothStep(0f, 1f, InverseLerp(.25f, .93f, travel)) * lift;
            Vector2 brick = Vector2.Lerp(root, core + axis * 14f, rising);
            float width = Lerp(6f, 14f, Noise(arm * 4 + joint, 17)) * (1f - .45f * rising);
            float alpha = weight * Clamp01(travel * 10f) * Clamp01((1f - travel) * 9f);
            ground.Poly("#442633", alpha * (1f - rising), root + axis * 11f, root + tangent * width,
                root - axis * 10f - tangent * 4f, root - tangent * width * .65f);
            air.Poly("#583146", alpha, brick + axis * 12f, brick + tangent * width, brick - axis * 10f,
                brick - tangent * width * .78f);
            air.Poly("#d97b53", alpha, brick + axis * 12f, brick + tangent * width,
                brick + tangent * width * .60f - axis * 5f, brick + axis * 3f - tangent * width * .38f);
        }
    }

    /// <summary>暗核落回地面，实到的爆开前沿把重碎片分段向外翻起。</summary>
    private void Fall(Vector2 foot, float radius, float age, float growth)
    {
        float drop = Clamp01(age / .20f);
        float alpha = Clamp01((growth - 1f) * .9f);
        float coreWidth = 17f * Sqrt(growth) * (1f - drop * .62f);
        Vector2 core = foot;
        if (drop < 1f)
        {
            for (int j = 0; j < 9; j++)
            {
                float theta = j * 2.3999f;
                Vector2 normal = new(Cos(theta), Sin(theta));
                var point = core + normal * (coreWidth * Noise(j, 10));
                Brushwork.Scute(air, point - normal * (coreWidth * .36f), point + normal * 3, coreWidth * .26f,
                    j % 3 == 0 ? Pigment.Flame : Pigment.Rock, alpha * (1 - drop));
            }
        }
        int count = 11 + RoundToInt(4 * growth);
        for (int sector = 0; sector < count; sector++)
        {
            float phase = Clamp01((age - .031f - Noise(sector, 22) * .15f) / .57f);
            if (phase <= 0f || phase >= 1f) continue;
            float angle = sector * 2.39996f + .12f * Noise(sector, 10);
            Vector2 axis = new(Cos(angle), Sin(angle));
            Vector2 tangent = new(-axis.y, axis.x);
            float grain = Noise(sector, 51);
            float raised = Sin(phase * PI);
            float width = Min(radius * .078f, (3.3f + 4 * grain) * Sqrt(growth)) * (1f - .56f * phase);
            Vector2 root = foot + axis * (radius * Lerp(.21f + .19f * grain, .94f, 1 - (1 - phase) * (1 - phase)));
            Vector2 lip = root + Vector2.down * (raised * (8 + 12 * grain) * Sqrt(growth));
            air.Bind(WorldPlane.Upright(baseY - (root.y - foot.y) / Density), 36);
            ground.Disc(root, width, width * .51f, "#592537", alpha * raised * .67f);
            var edge = (axis * Cos(phase * 7 + grain) + tangent * Sin(phase * 7 + grain)) * width;
            Brushwork.Scute(air, lip - edge, lip + edge * 1.26f, width * .69f, Pigment.Rock, raised * alpha);
            Brushwork.Flicker(air, lip, (lip - root) * .45f - axis * (width * 1.38f), width * .51f,
                phase * 7 + angle, Pigment.Flame, raised * alpha);
        }
    }

    private static float Noise(int i, int seed) => PixelMotion.Noise(seed, i);
}
