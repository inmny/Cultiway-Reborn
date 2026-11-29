using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class HealingRainCast
{
    /// <summary>云幕散落到地面后保留余波的时间。</summary>
    private const float GrandFinishAfter = .68f;

    /// <summary>云幕与地图用固定像素密度，空中画层向上预留空间。</summary>
    private const int GrandDensity = 8, GrandWidth = 112, GrandGroundHeight = 78, GrandAirHeight = 208;
    private static readonly Vector2 GrandGroundOrigin = new(GrandWidth * .5f, GrandGroundHeight * .5f);
    private static readonly Vector2 GrandAirOrigin = new(GrandWidth * .5f, GrandAirHeight - 43f);

    /// <summary>地面水纹和云幕分层，人物只挡住远处的雨帘。</summary>
    private void CreateGrandDrawing()
    {
        ground = Own(new PixelWorldCanvas(Root, "润雨 · 云潮地纹", RenderSortingLayerNames.Objects_4, -103,
            GrandWidth, GrandGroundHeight, GrandDensity));
        back = Own(new PixelWorldCanvas(Root, "润雨 · 云盖与远雨", RenderSortingLayerNames.Objects_4, -61,
            GrandWidth, GrandAirHeight, GrandDensity));
        front = Own(new PixelWorldCanvas(Root, "润雨 · 近侧雨帘", RenderSortingLayerNames.EffectsTop_5, 1,
            GrandWidth, GrandAirHeight, GrandDensity));
        ground.Place(centre, false);
        Vector2 airCentre = centre + Vector2.up * (GrandAirOrigin.y - GrandAirHeight * .5f) / GrandDensity;
        back.Place(airCentre, false);
        front.Place(airCentre, false);
    }

    /// <summary>先在真实雨区画地纹，再画各瓣云体、从云底垂下的雨帘和实际恢复者脚边的暖光。</summary>
    /// <param name="age">从实际结算时点算起的秒数。</param>
    private void DrawGrand(float age)
    {
        ground.Clear();
        back.Clear();
        front.Clear();
        float radius = EffectRadius * GrandDensity;
        float growth = appearance.At(age + WindupTime, appearance.Seconds);
        float opening = SmoothStep(.24f, 1f, InverseLerp(-WindupTime, -.06f, age));
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.08f, .59f, age));
        float ripple = InverseLerp(0f, .51f, age);
        ground.Disc(GrandGroundOrigin, radius * opening, radius * opening, Ink, .28f * fade);
        for (int sector = 0; sector < 20; sector++)
        {
            float angle = (sector + .1f) * PI * .1f;
            Vector2 first = new(Cos(angle), Sin(angle));
            Vector2 next = new(Cos(angle + .21f), Sin(angle + .21f));
            float rim = radius - 1f;
            ground.Bar(GrandGroundOrigin + first * rim, GrandGroundOrigin + next * rim,
                1.4f, Water, .87f * fade);
            if (age >= 0f)
            {
                float inner = Min(rim, radius * Lerp(.22f, .94f, ripple) + 2f * Sin(angle * 4f));
                ground.Bar(GrandGroundOrigin + first * inner, GrandGroundOrigin + next * inner,
                    1.2f, Aqua, fade);
            }
        }

        // 后排云先画，近排从留下的错缝垂下水帘。
        int seed = unchecked((int)Id);
        for (int band = 0; band < 9; band++)
        {
            bool near = band >= 4;
            int columns = near ? 5 : 4;
            float index = near ? band - 4f : band;
            float side = (index / (columns - 1f) * 2f - 1f) * .79f;
            float variation = PixelMotion.Noise(seed, band * 3);
            float depth = (near ? -.32f : .39f) * radius + 1.9f * Sin(band * 2.18f);
            Vector2 foot = new(side * radius * opening, depth);
            float top = GrandDensity * (1.7f + 2.55f * growth) * Lerp(.82f, 1.04f, variation);
            float spread = radius * Lerp(.20f, .33f, variation) * opening;
            float descent = SmoothStep(0f, 1f, InverseLerp(-.20f + variation * .08f, 0f, age));
            float lift = top - 2f * Sin(band + age * 13f);
            Vector2 lip = GrandAirOrigin + new Vector2(foot.x - 2f, -foot.y - lift);
            float torn = SmoothStep(0f, .29f, InverseLerp(.05f, .49f, age));
            Vector2 tip = GrandAirOrigin + new Vector2(foot.x + 3f * torn, -foot.y - top * (1f - descent + torn));
            DrawCloudBand(near ? front : back, lip, tip, spread, fade, descent, variation);
            if (age >= 0f)
            {
                Vector2 splash = GrandGroundOrigin + new Vector2(foot.x, -foot.y);
                ground.Disc(splash, Lerp(2f, spread * 1.9f, ripple), Lerp(1f, 2.8f, ripple), Aqua, fade * .82f);
                ground.Disc(splash, Lerp(1.5f, spread, ripple), 1f, Glint, fade * (1f - ripple));
            }
        }

        ground.Publish();
        back.Publish();
        front.Publish();
        foreach (PixelWorldCanvas light in recoveryLights) DrawRecovery(light, age, grand: true);
    }

    /// <summary>画有冷亮折边的实色云体，水帘从有缺口的云底逐段伸下。</summary>
    /// <param name="canvas">所在的远或近侧图层。</param>
    /// <param name="lip">云底折边的位置。</param>
    /// <param name="tip">雨帘当前悬垂的位置。</param>
    /// <param name="spread">当前云瓣半宽。</param>
    /// <param name="fade">当前阶段的可见程度。</param>
    /// <param name="descent">这一帘下伸的进度。</param>
    /// <param name="variation">这一瓣的稳定形状差异。</param>
    private static void DrawCloudBand(PixelWorldCanvas canvas, Vector2 lip, Vector2 tip, float spread,
        float fade, float descent, float variation)
    {
        float cloudHeight = 4f + spread * Lerp(.65f, 1.25f, variation);
        canvas.Poly(Ink, fade * .96f, lip + new Vector2(-spread, 0f),
            lip + new Vector2(-spread * .73f, -cloudHeight * .68f),
            lip + new Vector2(-spread * .18f, -cloudHeight), lip + new Vector2(spread * .45f, -cloudHeight * .81f),
            lip + new Vector2(spread, -2f), lip + new Vector2(spread * .64f, 3f), lip + new Vector2(-spread * .25f, 2f));
        canvas.Poly(Water, fade, lip + new Vector2(-spread * .8f, -1f),
            lip + new Vector2(-spread * .17f, -cloudHeight * .75f),
            lip + new Vector2(spread * .46f, -cloudHeight * .55f), lip + new Vector2(spread * .8f, -2f),
            lip + new Vector2(spread * .24f, 1f));
        canvas.Bar(lip + new Vector2(-spread * .58f, -cloudHeight * .41f),
            lip + new Vector2(spread * .22f, -cloudHeight * .57f), 1.2f, Aqua, fade);

        if (descent <= .02f) return;
        for (int strip = 0; strip < 5; strip++)
        {
            float fraction = (strip - 2f) * .28f;
            float drift = Sin((strip + 1f) * 2.1f + variation);
            float uneven = strip == 2 ? 1f : .58f + .33f * drift * drift;
            Vector2 root = lip + Vector2.right * (fraction * spread);
            Vector2 lower = Vector2.Lerp(root, tip + Vector2.right * (fraction * spread * 1.24f), uneven);
            float thickness = Max(.95f, spread * .15f);
            canvas.Poly(Ink, fade * .81f, root - Vector2.right * thickness,
                root + Vector2.right * thickness, lower + new Vector2(thickness * .35f, -3f), lower);
            canvas.Bar(root + Vector2.right * (thickness * .27f), lower + new Vector2(.3f, -1f),
                thickness * .36f, strip == 2 ? Glint : Aqua, fade * .92f);
        }
    }
}
