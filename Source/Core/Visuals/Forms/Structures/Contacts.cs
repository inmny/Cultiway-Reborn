using System;
using System.Collections.Generic;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>按曲面参数生成接触区，各段使用相同边界，接触编号沿局部坐标稳定排列。</summary>
internal static partial class ActionStructures
{
    private enum Profile { Round, Flame, Dome, Wind, Swirl, Facets, Pair, Solar }

    private static FormContactDescription[] Shell(Profile profile, double radius, float thickness, int rows, int columns, int panels)
    {
        var result = new List<FormContactDescription>(rows * columns * panels);
        bool bands = profile is Profile.Dome or Profile.Wind or Profile.Swirl;
        for (int panel = 0; panel < panels; panel++)
        {
            string control = "panel_" + panel;
            double a = bands ? panel * Math.PI / panels : 0;
            double b = bands ? (panel + 1) * Math.PI / panels : Math.PI;
            double c = bands ? 0 : panel * Math.PI * 2 / panels;
            double d = bands ? Math.PI * 2 : (panel + 1) * Math.PI * 2 / panels;
            for (int j = 0; j < columns; j++)
            {
                double phi = c + (d - c) * (j + .5) / columns;
                var start = Point(a, phi);
                for (int i = 0; i < rows; i++)
                {
                    var end = Point(a + (b - a) * (i + 1) / rows, phi);
                    result.Add(Strike($"{control}_{j}_{i}", panel, start, end, thickness, control, control));
                    start = end;
                }
            }
        }
        if (profile == Profile.Solar)
            Ring(result, "wheel_", panels, 1.73, 1.73, .65f, 48, .15f, "sun_wheel");
        return result.ToArray();

        float[] Point(double theta, double phi)
        {
            double r = radius;
            double h = Math.Sin(theta);
            switch (profile)
            {
                case Profile.Wind: theta += .10 * Math.Sin(phi * 2) * h; break;
                case Profile.Swirl: theta += .17 * Math.Sin(phi * 2 + theta * 2) * h; break;
                case Profile.Flame: r -= .05 - .05 * Math.Sin(phi * 8 + theta * 1.4) * h; break;
                case Profile.Dome: r -= .038 * (1 + Math.Sin(theta * 13 + phi * 3)) * h; break;
                case Profile.Pair: r -= .035 * (1 - Math.Cos(phi * 4)) * h; break;
            }
            return [(float)(Math.Sin(theta) * Math.Cos(phi) * r), (float)(Math.Sin(theta) * Math.Sin(phi) * r),
                (float)(.65 + Math.Cos(theta) * r * .88)];
        }
    }

    private static void Ring(List<FormContactDescription> result, string prefix, int part, double x, double y,
        float height, int count, float width, string control = null)
    {
        float[] At(double a) => [(float)(Math.Cos(a) * x), (float)(Math.Sin(a) * y), height];
        for (int i = 0; i < count; i++)
            result.Add(Strike(prefix + i, part, At(i * Math.PI * 2 / count), At((i + 1) * Math.PI * 2 / count),
                width, control, control));
    }

    /// <summary>椭圆盾面由凹凸曲线、盾心和盾缘组成，内外侧保留独立接触组。</summary>
    private static FormContactDescription[] ShieldFace(double width, double height, double rise, int rows, int sections)
    {
        var result = new List<FormContactDescription>();
        for (int i = 0; i < rows; i++)
        {
            double y = (i - rows / 2) * (height * 2 / (rows + 1));
            double extent = width * Math.Sqrt(1 - y * y / (height * height));
            float[] At(int j)
            {
                double x = -extent + 2 * extent * j / sections;
                return [(float)x, (float)y, (float)(rise * (1 - .55 * (x * x / (width * width) + y * y / (height * height))))];
            }
            for (int j = 0; j < sections; j++)
                result.Add(Strike($"face/{i}/{j}", 0, At(j), At(j + 1), .075f));
        }
        result.Add(Ball("face/boss", new(0, 0, .20f), .11f, 2));
        Ring(result, "rim/", 1, width, height, .05f, 24, .045f);
        return result.ToArray();
    }
}
