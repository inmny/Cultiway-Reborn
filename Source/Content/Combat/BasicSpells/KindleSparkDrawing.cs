using System;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>逐帧绘制短跳火星、接触亮斑和点着后拔起的小火苗。</summary>
internal sealed partial class KindleSparkCast
{
    /// <summary>每格八个像素，空中画布留出尾屑位置，贴地画布只有一格宽。</summary>
    internal const int Density = 8, AirSize = 40, GroundSize = Density;

    /// <summary>火苗从压扁到分舌、翻卷和缩尖，最后几拍只画脱开的余烬。</summary>
    private static readonly string[][] FlameFrames =
    [
        [
            ".......", ".......", ".......", ".......",
            ".......", "..oyo..", ".oywyo.", "dooyood"
        ],
        [
            "...o...", "...yo..", "..oyo..", "..oyodo",
            ".oywoyo", "doywwyd", "doywyod", ".doood."
        ],
        [
            "....o..", "...oy..", "...yo..", ".odyo..",
            ".oyyo..", "doywyo.", ".oyyood", "..dod.."
        ],
        [
            ".......", ".......", "..o....", "..yo...",
            "..oy...", ".oyyo..", ".doyo..", "..od..."
        ]
    ];

    /// <summary>空中画层画火星和火苗，贴地层仅在实际点着后创建。</summary>
    private PixelWorldCanvas air, ground;

    /// <summary>头部沿弧线拉长，身后只留几枚逐渐变暗的小颗粒。</summary>
    /// <param name="progress">火星从离手到触地的进度。</param>
    private void DrawFlight(float progress)
    {
        if (Giant)
        {
            DrawGiantFlight(progress);
            return;
        }

        PaintFlight(air, unchecked((int)Id), progress, FlightAt);
    }

    internal static void PaintFlight(PixelWorldCanvas air, int seed, float progress, Func<float, Vector3> samplePath)
    {
        Vector3 point = samplePath(progress);
        var anchor = new Vector2(point.x, point.y + point.z);
        var head = new Vector2(AirSize * .5f, AirSize * .5f);
        float before = Mathf.Max(0f, progress - .06f);
        float after = Mathf.Min(1f, progress + .06f);
        Vector2 tangent = (AirPixel(samplePath(after), anchor) - AirPixel(samplePath(before), anchor)).normalized;
        if (tangent == Vector2.zero) tangent = Vector2.up;
        Vector2 side = new(-tangent.y, tangent.x);

        air.Place(anchor, false);
        air.Clear();
        for (int piece = 3; piece >= 1; piece--)
        {
            float sample = progress - .054f * piece;
            if (sample < 0f) continue;
            float bend = PixelMotion.Noise(seed, piece) - .5f;
            Vector2 pixel = AirPixel(samplePath(sample), anchor) + side * (bend * piece);
            air.Box(pixel.x, pixel.y, 1f, 1f, piece == 1 ? "#f57931" : "#a74025", 1f - .18f * piece);
        }

        float length = Mathf.Lerp(1.5f, 3.3f, progress);
        air.Poly("#74291d", 1f, head + tangent * 1.5f, head + side * 1.55f,
            head - tangent * length, head - side * 1.25f);
        air.Bar(head, head - tangent * (length - .35f), .75f, "#ff8b35");
        air.Box(head.x, head.y, 1f, 1f, "#fff3b0");
        air.Publish();
    }

    /// <summary>先压亮格心，再让小火苗翻起并回暗，最后留下几枚短命的余烬。</summary>
    /// <param name="age">原版确认点着后经过的世界秒数。</param>
    private void DrawIgnition(float age)
    {
        if (Giant)
        {
            DrawGiantIgnition(age);
            return;
        }

        PaintIgnition(ground, air, unchecked((int)Id), direction, age);
    }

    internal static void PaintIgnition(PixelWorldCanvas ground, PixelWorldCanvas air, int seed, Vector2 direction, float age)
    {
        ground.Clear();
        var basePixel = new Vector2(GroundSize * .5f, GroundSize * .5f);
        float warmth = 1f - Mathf.Clamp01(age / .23f);
        ground.Disc(basePixel, 3.4f, 2.35f, "#852c22", .54f * warmth);
        ground.Disc(basePixel, 2.25f, 1.2f, "#ff9a35", .80f * warmth);
        ground.Publish();

        air.Clear();
        if (age < .235f) DrawFlame(air, direction, age);
        for (int piece = 0; piece < 4; piece++)
        {
            float variation = PixelMotion.Noise(seed, piece + 6);
            float life = (age - .016f * piece) / Mathf.Lerp(.18f, .30f, variation);
            if (life <= 0f || life >= 1f) continue;

            float spread = (piece - 1.5f) * (1.3f + 2.9f * life) + direction.x * life;
            float rise = 1.6f + Mathf.Lerp(5f, 9f, variation) * PixelMotion.EaseOut(life);
            air.Box(AirSize * .5f + spread, AirSize * .5f - rise, 1f, 1f,
                life < .28f ? "#ffd17b" : "#cf582d", 1f - life);
        }
        air.Publish();
    }

    /// <summary>把短促的暖白亮芯包在橙色和暗红边缘里，格心是每张画格的根。</summary>
    /// <param name="age">原版确认点着后经过的世界秒数。</param>
    private static void DrawFlame(PixelWorldCanvas air, Vector2 direction, float age)
    {
        int frame = age < .034f ? 0 : age < .096f ? 1 : age < .164f ? 2 : 3;
        string[] pixels = FlameFrames[frame];
        float opacity = 1f - Mathf.InverseLerp(.164f, .235f, age);
        for (int row = 0; row < pixels.Length; row++)
        for (int column = 0; column < pixels[row].Length; column++)
        {
            string colour = pixels[row][column] switch
            {
                'd' => "#932d20",
                'o' => "#ef5e25",
                'y' => "#ffb447",
                'w' => "#fff2b8",
                _ => null
            };
            if (colour == null) continue;
            air.Box(AirSize * .5f + (direction.x < 0f ? 3 - column : column - 3),
                AirSize * .5f + row - 7, 1f, 1f, colour, opacity);
        }
    }

    /// <summary>把地图和离地高度换成空中画布的像素坐标。</summary>
    /// <param name="point">要绘制的地图位置和高度。</param>
    /// <param name="anchor">空中画布中心投到屏幕平面的位置。</param>
    private static Vector2 AirPixel(Vector3 point, Vector2 anchor) =>
        new(AirSize * .5f + (point.x - anchor.x) * Density,
            AirSize * .5f - (point.y - anchor.y + point.z) * Density);
}
