using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.EmberStar;

/// <summary>烬星的暗核、内卷碎屑与贴地坍缩，独立于飞行火核的画法。</summary>
internal sealed class EmberStarDrawing : IDisposable
{
    private const float Density = 12f;
    private const int Side = 220;
    private readonly PixelWorldCanvas ground, air;
    private readonly Vector2[] outline = new Vector2[21];
    private static Sprite icon;

    internal static Sprite Icon => icon ??= CreateIcon();

    internal EmberStarDrawing(Transform parent, Vector2 centre)
    {
        ground = new PixelWorldCanvas(parent, "烬星 · 地面", RenderSortingLayerNames.Objects_4, -95, Side, Side, Density);
        air = new PixelWorldCanvas(parent, "烬星 · 暗核", RenderSortingLayerNames.EffectsTop_5, 1, Side, Side, Density);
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
        Vector2 point = Vector2.one * (Side * .5f);
        if (burst >= 0f) Break(point, time, front * Density, burst);
        else Capture(point, time, pull, fade);
        ground.Publish();
        air.Publish();
    }

    private void Capture(Vector2 foot, float time, float progress, float fade)
    {
        float strength = fade < 0f ? Clamp01(time / .4f) : 1f - Clamp01(fade / .38f);
        float lifted = SmoothStep(0f, 1f, Clamp01(progress * 1.15f));
        float size = Lerp(4f, 20f, lifted);
        Vector2 core = foot - Vector2.up * (4f + lifted * 27f);
        ground.Disc(foot, Density * 6.4f, Density * 6.4f, "#462a38", strength * .20f);
        ground.Disc(foot, size * 1.5f, size * .54f, "#23171f", strength * .66f);
        for (int i = 0; i < 61; i++)
        {
            float shift = Mathf.Repeat(time * (.43f + Noise(i, 1) * .36f) + Noise(i, 9), 1f);
            float radius = Density * Lerp(6.25f, .35f, shift);
            float angle = i * 2.39996f + time * .45f + shift * shift * 2.8f;
            Vector2 crumb = foot + new Vector2(Cos(angle), Sin(angle)) * radius;
            crumb.y -= Clamp01((shift - .74f) / .26f) * lifted * 28f;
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
