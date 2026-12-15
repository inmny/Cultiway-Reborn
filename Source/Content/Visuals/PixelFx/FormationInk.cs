using System.Collections.Generic;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>随身与离体的剑胎、五行球共享同一份图案和元素色。</summary>
internal static class FormationInk
{
    internal const string BladeFlight = "formation:flight";
    internal static readonly PixelImage Orb = Pearl();
    internal static readonly PixelImage Blade = Sword();
    private static readonly string[] strikes = ["phase:metal", "phase:wood", "phase:water", "phase:fire", "phase:earth"];

    internal static string Strike(int element) => strikes[element];

    internal static void Register(EffectRegistry registry)
    {
        registry.AddPainter(BladeFlight, Fly);
        for (int i = 0; i < strikes.Length; i++)
        {
            int element = i;
            registry.AddPainter(strikes[i], (in EffectPose pose, List<PixelDraw> output) =>
                Flash(element, in pose, output));
        }
    }

    private static void Fly(in EffectPose pose, List<PixelDraw> output)
    {
        var axis = pose.Forward;
        var across = new Point(axis.Y, -axis.X, 0);
        float length = Mathf.Clamp(pose.Size.Y, .3f, 3.5f);
        var tint = new Rgba32(255, 255, 255, pose.Tint.A);
        output.Add(new PixelDraw(Blade, pose.Center, across * (.34f * length), axis * length,
            PixelPlacement.Oriented, tint, relativeHeight: pose.RelativeHeight));
    }

    private static void Flash(int element, in EffectPose pose, List<PixelDraw> output)
    {
        float size = Mathf.Min(1.5f, pose.Size.X) * pose.Build;
        Color32 c = CultivationInk.ElementColor(element);
        output.Add(new PixelDraw(Orb, pose.Center, Point.UnitX * size, Point.UnitZ * size,
            PixelPlacement.Billboard, new Rgba32(c.r, c.g, c.b), relativeHeight: pose.RelativeHeight));
        output.Add(new PixelDraw(CultivationInk.Element(element), pose.Center - Point.UnitY * .02f,
            Point.UnitX * (.57f * size), Point.UnitZ * (.57f * size), PixelPlacement.Billboard,
            new Rgba32(255, 255, 255), relativeHeight: pose.RelativeHeight));
    }

    private static PixelImage Pearl()
    {
        var pixels = new PixelSurface(21, 21);
        for (int y = -10; y <= 10; y++)
        for (int x = -10; x <= 10; x++)
        {
            int d = x * x + y * y;
            if (d > 104) continue;
            float reflection = (x + 4) * (x + 4) + (y - 5) * (y - 5);
            byte v = (byte)(d > 85 || reflection < 6 ? 255 : d > 64 ? 104 : 164 + y * 7 - x * 3);
            pixels.Set(x + 10, y + 10, new Rgba32(v, v, v));
        }
        return pixels.Capture();
    }

    private static PixelImage Sword()
    {
        var p = new PixelSurface(19, 55);
        var light = new Rgba32(231, 255, 255);
        var jade = new Rgba32(64, 195, 255);
        var ink = new Rgba32(30, 76, 165);
        p.Polygon(ink, new(5, 14), new(6, 43), new(9, 55), new(13, 43), new(14, 14));
        p.Polygon(jade, new(6, 15), new(7, 43), new(9, 54), new(12, 43), new(13, 15));
        p.Polygon(light, new(6, 16), new(7, 42), new(9, 54), new(10, 19));
        p.Fill(new PixelRect(8, 1, 3, 12), ink);
        for (int i = 0; i < 4; i++) p.Fill(new PixelRect(8, 2 + i * 3, 3, 1), jade);
        p.Polygon(ink, new(0, 18), new(5, 11), new(14, 11), new(19, 18), new(10, 15));
        p.Polygon(new Rgba32(255, 214, 113), new(0, 18), new(5, 13), new(14, 13), new(19, 18), new(10, 15));
        p.Polygon(light, new(6, 14), new(9, 22), new(13, 14), new(9, 10));
        p.Fill(new PixelRect(8, 13, 3, 3), jade);
        return p.Capture();
    }
}
