using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.EmberStar;

/// <summary>烬星的暗核、内卷碎屑与贴地坍缩，独立于飞行火核的画法。</summary>
internal sealed class EmberStarDrawing : IDisposable
{
    private const float Density = 12f;
    private readonly int side;
    private readonly float fieldScale;
    private readonly SpellAppearance appearance;
    private readonly PixelWorldCanvas ground, air;
    private readonly Vector2[] outline = new Vector2[21];
    private static Sprite icon;

    internal static Sprite Icon => icon ??= CreateIcon();

    internal EmberStarDrawing(Transform parent, Vector2 centre, float fieldScale, SpellAppearance appearance)
    {
        this.fieldScale = fieldScale;
        this.appearance = appearance;
        side = CeilToInt(Max(220 * Max(1f, fieldScale), 108 * appearance.Target));
        ground = new PixelWorldCanvas(parent, "烬星 · 地面", RenderSortingLayerNames.Objects_4, -95, side, side, Density);
        air = new PixelWorldCanvas(parent, "烬星 · 暗核", RenderSortingLayerNames.EffectsTop_5, 1, side, side, Density);
        ground.Place(centre, false);
        air.Place(centre, false);
    }

    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }

    /// <summary>用同一个真实中心画向内收束和坍缩，前沿取实际已生效距离。</summary>
    internal void Draw(float time, float pull, float front, float burst, float fade)
    {
        ground.Clear();
        air.Clear();
        Vector2 point = Vector2.one * (side * .5f);
        if (burst >= 0f) Break(point, time, front * Density, burst);
        else Capture(point, time, pull, fade);
        ground.Publish();
        air.Publish();
    }

    private void Capture(Vector2 foot, float time, float progress, float fade)
    {
        float strength = fade < 0f ? Clamp01(time / .4f) : 1f - Clamp01(fade / .38f);
        float lifted = SmoothStep(0f, 1f, Clamp01(progress * 1.15f));
        float growth = Max(1f, appearance.At(time, appearance.Seconds));
        float size = Lerp(4f, 20f, lifted) * Lerp(1f, growth, .72f);
        float descent = growth > 1f ? SmoothStep(0f, 1f, InverseLerp(.82f, 1f, progress)) : 0f;
        Vector2 core = foot - Vector2.up * ((4f + lifted * 27f * growth) * (1f - descent));
        if (growth > 1f) Inflow(foot, core, time, growth, lifted, strength);
        ground.Disc(foot, Density * EmberStarCast.PullRadius * fieldScale, Density * EmberStarCast.PullRadius * fieldScale, "#462a38", strength * .20f);
        ground.Disc(foot, size * 1.5f, size * .54f, "#23171f", strength * .66f);
        for (int i = 0; i < 61; i++)
        {
            float shift = Mathf.Repeat(time * (.43f + Noise(i, 1) * .36f) + Noise(i, 9), 1f);
            float radius = Density * Lerp(6.25f * fieldScale, .35f, shift);
            float angle = i * 2.39996f + time * .45f + shift * shift * 2.8f;
            Vector2 crumb = foot + new Vector2(Cos(angle), Sin(angle)) * radius;
            crumb.y -= Clamp01((shift - .74f) / .26f) * lifted * 28f * growth * (1f - descent);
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

    private void Break(Vector2 foot, float time, float radius, float age)
    {
        float strength = 1f - SmoothStep(0f, 1f, Clamp01((age - .09f) / .62f));
        ground.Disc(foot, radius * .86f, radius * .86f, "#ad4837", Clamp01(1f - age / 3.3f) * .22f);
        if (strength <= 0f) return;
        float growth = Max(1f, appearance.At(time - age, appearance.Seconds));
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
        float coreWidth = 21f * Lerp(1f, growth, .72f) * (1f - drop * .62f);
        Vector2 core = foot;
        if (drop < 1f)
        {
            air.Poly("#5b2e3f", alpha * (1f - drop), core + new Vector2(-coreWidth, -8f), core + new Vector2(-coreWidth * .45f, -20f),
                core + new Vector2(coreWidth * .76f, -14f), core + new Vector2(coreWidth, 8f),
                core + new Vector2(coreWidth * .16f, 19f), core + new Vector2(-coreWidth * .63f, 14f));
            air.Poly("#ef8854", alpha * (1f - drop), core + new Vector2(-coreWidth * .85f, 1f), core + new Vector2(coreWidth * .62f, -9f),
                core + new Vector2(coreWidth * .35f, 5f), core + new Vector2(-coreWidth * .22f, 10f));
        }
        for (int sector = 0; sector < 12; sector++)
        {
            float phase = Clamp01((age - .08f - Noise(sector, 22) * .21f) / .48f);
            if (phase <= 0f || phase >= 1f) continue;
            float angle = sector * PI / 6f + .09f * Noise(sector, 10);
            Vector2 axis = new(Cos(angle), Sin(angle));
            Vector2 tangent = new(-axis.y, axis.x);
            Vector2 root = foot + axis * (radius * Lerp(.50f, .88f, phase));
            float raised = Sin(phase * PI);
            Vector2 lip = root - Vector2.up * (raised * 20f * growth);
            float width = radius * .15f * (1f - .50f * phase);
            ground.Poly("#5b3040", alpha * raised, root + axis * 8f, root + tangent * width,
                root - axis * 17f, root - tangent * width * .78f);
            air.Poly("#733945", alpha * raised, root - tangent * width * .75f, root + tangent * width,
                lip + tangent * width * .58f, lip - tangent * width * .65f - axis * 6f);
            air.Poly("#f1a367", alpha * raised, lip - tangent * width * .65f - axis * 6f,
                lip + tangent * width * .58f, lip + tangent * width * .24f + axis * 9f);
        }
    }

    private static float Noise(int i, int seed) => PixelMotion.Noise(seed, i);

    private static Sprite CreateIcon()
    {
        var raster = new PixelRaster(24, 24);
        raster.Disc(12, 12, 8, 7, new Rgba32(137, 65, 56));
        raster.Disc(12, 11, 7, 6, new Rgba32(38, 26, 40));
        raster.Box(7, 9, 5, 1, new Rgba32(223, 113, 69));
        raster.Box(14, 13, 4, 2, new Rgba32(250, 165, 89));
        var texture = new Texture2D(24, 24, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixelData(raster.Pixels, 0);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, 24, 24), new Vector2(.5f, .5f), 1f);
    }
}
