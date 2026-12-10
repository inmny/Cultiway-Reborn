using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtifactAreaDrawing
{
    private static Vector3 PearlLanding(Vector3 foot) => foot + Vector3.forward * .38f;

    private static Vector3 PearlPath(Vector3 from, Vector3 to, float progress)
    {
        Vector3 point = Vector3.Lerp(from, to, progress);
        point.z += .72f * Sin(progress * PI);
        return point;
    }

    /// <summary>珠头先沿珠芯到落点的路线移动，短尾留在器身背层。</summary>
    private static void PaintPearlFlight(PixelWorldCanvas air, Vector3 from, Vector3 to, float progress,
        float radius, ArtPalette colors)
    {
        float size = Clamp(radius * .18f, .40f, .69f);
        float head = SmoothStep(.1f, 1f, progress);
        Vector3 point = PearlPath(from, to, head);
        PaintPearlWake(air, from, to, Max(0f, head - .44f), head, size, colors, .96f);
        PaintPearlCore(air, point, size, 1f, colors, 1f);
    }

    private static void PaintPearlCore(PixelWorldCanvas air, Vector3 point, float size, float squash, ArtPalette colors,
        float opacity)
    {
        Vector2 pixel = Pixel(point);
        float width = size * Density, height = width * squash;
        air.Disc(pixel, width, height, colors.Dark, opacity);
        air.Disc(pixel + new Vector2(0f, height * .07f), width * .82f, height * .82f, colors.Mid, opacity);
        air.Disc(pixel + new Vector2(-width * .19f, height * .26f), width * .59f, height * .58f, colors.Bright, opacity);
        air.Disc(pixel + new Vector2(-width * .34f, height * .47f), width * .29f, height * .22f, colors.Core, opacity);
        air.Disc(pixel + new Vector2(width * .44f, -height * .31f), width * .18f, height * .12f, colors.Bright, opacity * .74f);
    }

    private static void PaintPearlWake(PixelWorldCanvas air, Vector3 from, Vector3 to, float tail, float head,
        float size, ArtPalette colors, float opacity)
    {
        if (opacity <= .005f) return;
        Vector3 previous = PearlPath(from, to, tail);
        for (int index = 1; index <= 6; index++)
        {
            float progress = index / 6f;
            Vector3 next = PearlPath(from, to, Lerp(tail, head, progress));
            float weight = SmoothStep(.25f, 1f, progress);
            Line(air, previous, next, size * .42f * weight, colors.Mid, opacity * .57f * weight);
            Line(air, previous, next, size * .13f * weight, colors.Bright, opacity * weight);
            previous = next;
        }
    }

    /// <summary>接触窗口真正开启时珠光收在落点，随后才压开一瞬亮沿和有明暗面的碎珠。</summary>
    private static void PaintPearlImpact(PixelWorldCanvas ground, PixelWorldCanvas air, Vector3 from, Vector3 foot,
        float radius, ArtPalette colors, float phase, long seed)
    {
        Vector3 point = PearlLanding(foot);
        float size = Clamp(radius * .18f, .40f, .69f);
        float residual = 1f - SmoothStep(.10f, .54f, phase);
        PaintPearlWake(air, from, point, Lerp(.03f, .71f, phase), 1f, size, colors, residual);
        if (residual > .005f)
            PaintPearlCore(air, point, size * Lerp(.91f, 1.56f, phase),
                Lerp(.83f, .34f, SmoothStep(0f, 1f, phase * 2.4f)), colors, residual);

        float fade = Pow(1f - phase, 1.28f);
        float spread = radius * Lerp(.26f, .71f, 1f - (1f - phase) * (1f - phase));
        Vector2 contact = Pixel(foot);
        ground.Disc(contact, Density * spread, Density * spread * .77f, colors.Dark, fade * .18f);
        ground.Disc(contact, Density * spread * .9f, Density * spread * .59f, colors.Mid, fade * .16f);
        ground.Disc(contact, Density * size * .93f, Density * size * .53f, colors.Bright, residual * .44f);

        float growth = SmoothStep(0f, 1f, Clamp01(phase * 8f));
        Vector2 onward = (Vector2)(foot - from);
        float direction = Atan2(onward.y, onward.x);
        for (int index = 0; index < 9; index++)
        {
            float grain = PixelMotion.Noise(unchecked((int)seed), index * 17 + 31);
            Vector2 axis = Polar(direction + index * 2.399963f + grain * .68f, 1f);
            float range = spread * Lerp(.42f, 1f, grain);
            Vector3 chip = foot + (Vector3)(axis * range);
            chip.z += .17f + 4f * phase * (1f - phase) * Lerp(.26f, 1.15f, grain);
            float width = size * Lerp(.24f, .52f, grain) * Lerp(1f, .39f, phase);
            Vector3 lead = chip + (Vector3)axis * width;
            Vector3 hand = (Vector3)Vector2.Perpendicular(axis) * (width * .63f);
            Vector3 crest = chip + Vector3.forward * width;
            Triangle(air, chip - hand, crest, lead, colors.Mid, fade * growth);
            Triangle(air, chip + hand, crest, lead, grain > .6f ? colors.Core : colors.Bright, fade * growth);
        }
    }
}
