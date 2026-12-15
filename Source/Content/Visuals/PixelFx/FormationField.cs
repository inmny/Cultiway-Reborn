using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using static UnityEngine.Mathf;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>领域的底纹与扬起的物质共享实际球面直径。退场只改透明度。</summary>
internal static class FormationField
{
    internal const string Gather = "formation:gather";
    private const string Dragon = "domain:dragon", Sun = "domain:sun", Moon = "domain:moon";
    private static readonly PixelImage[] beds = new PixelImage[3];
    private static PixelImage dragon;

    internal static string Painter(FormationAreaKind kind) => kind switch
    {
        FormationAreaKind.Yang => Sun,
        FormationAreaKind.Yin => Moon,
        _ => Dragon
    };

    internal static void Register(EffectRegistry registry)
    {
        registry.AddPainter(Gather, GatherLight);
        registry.AddPainter(Sun, (in EffectPose pose, List<PixelDraw> output) => Draw(in pose, output, 0));
        registry.AddPainter(Moon, (in EffectPose pose, List<PixelDraw> output) => Draw(in pose, output, 1));
        registry.AddPainter(Dragon, (in EffectPose pose, List<PixelDraw> output) => Draw(in pose, output, 2));
    }

    private static void GatherLight(in EffectPose pose, List<PixelDraw> output)
    {
        for (int i = 0; i < 9; i++)
        {
            float theta = (float)(pose.Time % 60) * 3 + i * 2 * PI / 9;
            var ray = new Point(Cos(theta), Sin(theta), 0);
            var p = pose.Center + ray * (.27f + .72f * pose.Build) + Point.UnitZ * (1 - pose.Build + .12f * (i % 3));
            output.Add(new PixelDraw(CultivationInk.Stream, p, Point.UnitX * .085f, Point.UnitZ * .36f,
                PixelPlacement.Billboard, new Rgba32(241, 232, 169, (byte)(190 * pose.Build)), relativeHeight: pose.RelativeHeight));
        }
    }

    private static void Draw(in EffectPose pose, List<PixelDraw> output, int style)
    {
        float diameter = pose.Size.X;
        var center = pose.Center + Point.UnitZ * .03f;
        float time = (float)(pose.Time % 100d);
        float fade = Clamp01(pose.Build);
        var white = new Rgba32(255, 255, 255, (byte)(255 * fade));
        output.Add(new PixelDraw(beds[style] ??= Ground(style), center, Point.UnitX * diameter, Point.UnitY * diameter,
            PixelPlacement.Ground, white, relativeHeight: pose.RelativeHeight));
        for (int i = 0; i < 32; i++)
        {
            float life = Repeat(i * .618034f + time * (style == 2 ? 2.1f : .74f), 1);
            float theta = i * 2.4f + (style == 1 ? -time : time) * .42f;
            var radial = new Point(Cos(theta), Sin(theta), 0);
            float distance = style == 2 ? .16f + life * .33f : .27f + .2f * Repeat(i * .724f, 1);
            float rise = style == 1 ? 1 - life : life;
            float scale = Min(1, diameter * .08f);
            var point = center + radial * (distance * diameter) + Point.UnitZ * (rise * scale);
            var tone = style switch
            {
                0 => new Rgba32(255, 215, 111),
                1 => new Rgba32(178, 207, 255),
                _ => new Rgba32(120, 255, 209)
            };
            var tint = tone.WithAlpha((byte)(250 * Sin(PI * life) * fade));
            output.Add(new PixelDraw(style == 0 ? CultivationInk.Star : CultivationInk.Stream, point,
                (radial + Point.UnitZ) * (.47f * scale), Point.UnitZ * (.22f * scale),
                PixelPlacement.Billboard, tint, relativeHeight: pose.RelativeHeight));
        }
        if (style != 2) return;
        float height = Clamp(diameter * .65f, 3, 8);
        output.Add(new PixelDraw(dragon ??= DragonImage(), center + Point.UnitZ * height * (.54f + .07f * Sin(6 * time)),
            Point.UnitX * height, Point.UnitZ * height, PixelPlacement.Billboard, white, relativeHeight: pose.RelativeHeight));
    }

    private static PixelImage DragonImage()
    {
        const int size = 112;
        var model = new NaturalModel(13, 5, 0, false, false);
        var colors = model.SamplePixels(new FormObservation(size));
        var image = new PixelSurface(size, size);
        for (int i = 0; i < colors.Length; i++)
        {
            var c = colors[i];
            if (c.a != 0) image.Set(i % size, i / size, new Rgba32(c.r, c.g, c.b, c.a));
        }
        return image.Capture();
    }

    /// <summary>阳纹向外吐焰，阴纹向内凝霜，龙威沿裂隙散开。整张底纹按材质复用。</summary>
    private static PixelImage Ground(int style)
    {
        const int size = 192;
        var image = new PixelSurface(size, size);
        var dark = style switch { 0 => new Rgba32(209, 70, 16), 1 => new Rgba32(44, 30, 125), _ => new Rgba32(27, 66, 65) };
        var light = style switch { 0 => new Rgba32(255, 245, 144), 1 => new Rgba32(166, 227, 255), _ => new Rgba32(144, 255, 206) };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + .5f) / (size / 2) - 1, v = (y + .5f) / (size / 2) - 1;
            float radius = Sqrt(u * u + v * v);
            if (radius >= 1f) continue;
            float angle = Atan2(v, u);
            float grain = Sin(21 * u + Cos(v * 32)) * Cos(17 * v - Sin(u * 26));
            float ray = style switch
            {
                0 => Sin(9 * angle - radius * 4 + grain * .45f),
                1 => Abs(Cos(6 * angle)) - .45f + .18f * Sin(radius * 34),
                _ => Sin(7 * angle + grain * .48f + .15f * Sin(71 * radius))
            };
            float rim = .94f + .024f * grain + .022f * ray;
            float line = Clamp01(1 - Abs(radius - rim) * 52);
            float veins = Clamp01(1 - Abs(ray) * (style == 2 ? 6 : 3)) * SmoothStep(0, 1, radius);
            float ink = Max(line, veins);
            float alpha = Clamp01((1 - radius) * 26) * (36 + 151 * ink + 26 * radius + 18 * grain);
            image.Set(x, y, Rgba32.Mix(dark, light, ink).WithAlpha((byte)alpha));
        }
        return image.Capture();
    }
}
