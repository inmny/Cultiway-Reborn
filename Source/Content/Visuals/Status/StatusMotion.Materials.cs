using System.Collections.Generic;
using Cultiway.Core.Libraries;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Visuals.Status;

internal static partial class StatusMotion
{
    /// <summary>几种视角共用带亮边的毒斑、迷乱记号和涅槃火羽。</summary>
    private static readonly PixelImage PoisonStain = MakePoisonStain();
    private static readonly PixelImage ConfusionCurl = Mark(10, 12, new(3, 12), new(8, 11), new(10, 8), new(8, 5),
        new(5, 4), new(5, 2), new(3, 2), new(3, 5), new(7, 7), new(7, 9), new(3, 9), new(1, 7), new(0, 9));
    private static readonly PixelImage ConfusionDot = Mark(3, 3, new(0, 1), new(1, 0), new(3, 1), new(2, 3));
    private static readonly PixelImage Feather = MakeFeather();
    private static readonly PixelImage CinderBed = MakeCinderBed();

    /// <summary>同一份毒斑和毒滴供地图及空间视角读取，掉血只加强近身局部。</summary>
    private static void DrawPoison(List<PixelDraw> output, Point foot, Point offset, float width, float height,
        float age, float remaining, float end, float pulse, Rgba32 tint, Vector2 direction, long seed)
    {
        float settle = Mathf.SmoothStep(.28f, 1f, Mathf.Clamp01(age / SettleTime));
        float alpha = end > 0f ? .76f : Mathf.SmoothStep(.60f, 1f, Mathf.Clamp01(remaining / .65f));
        var stained = new Rgba32(255, 255, 255, (byte)(tint.A * alpha));
        for (int side = -1; side <= 1; side += 2)
        {
            float wave = Mathf.Sin(age * 5f + side * 1.8f + (seed & 15) * .3f);
            var spot = foot + new Point(side * width * (.25f + .12f * end), 0f,
                height * (.52f + .14f * side - .19f * end + .023f * wave));
            if (age < SettleTime && direction != Vector2.zero) spot = Point.Lerp(foot + offset, spot, settle);
            DrawFacing(output, PoisonStain, spot, width * (.27f + .05f * wave) * settle * (1f - .48f * end),
                height * .37f * settle * (1f - .42f * end), stained);
        }

        float beat = Mathf.Min(age, pulse);
        if (end > 0f || beat >= .24f) return;
        float drift = beat / .24f;
        float hitSide = direction.x > 0f ? -1f : 1f;
        var drop = new Rgba32(255, 255, 255, (byte)(255 * (1f - drift)));
        for (int i = 0; i < 3; i++)
        {
            var point = foot + new Point(hitSide * width * (.22f + drift * (.18f + i * .10f)), 0f,
                height * (.45f + .12f * i + drift * (.42f - .13f * i)));
            if (age < SettleTime && direction != Vector2.zero) point = Point.Lerp(foot + offset, point, settle);
            DrawFacing(output, PoisonDrop, point, width * (.18f - i * .035f), height * (.20f - i * .031f), drop);
        }
    }

    /// <summary>短促生效经过通用画层，可以在原状态解除后播完。</summary>
    internal static void DrawResult(List<PixelDraw> output, StatusSpatialForm form, Point foot, float width, float height,
        float progress, Rgba32 tint)
    {
        float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 10f));
        var faded = tint.WithAlpha((byte)(tint.A * (1f - progress * progress)));
        if (form == StatusSpatialForm.Recovery)
        {
            // 复用回春的两片叶光，让它从脚边升过半身，收拢后消失。
            DrawRecovery(output, foot, width, height, progress, grow, progress * 1.7f, 1f - progress, faded);
            return;
        }
        if (form != StatusSpatialForm.Nirvana) return;

        float spread = 1f - (1f - progress) * (1f - progress);
        DrawGround(output, CinderBed, foot, width * (.53f + spread * .70f), width * (.33f + spread * .32f),
            faded.WithAlpha((byte)(faded.A * .52f)));
        for (int i = -3; i <= 3; i++)
        {
            float local = Mathf.Clamp01(progress * 1.18f - .055f * Mathf.Abs(i));
            float open = 1f - (1f - local) * (1f - local);
            float x = i * width * (.045f + open * .19f);
            float rise = height * (.34f + Mathf.Sin(local * 2.1f) * (1.75f - .24f * Mathf.Abs(i)));
            var root = foot + new Point(x, i * width * .031f, rise);
            float length = height * (1.10f - local * .67f) * Mathf.SmoothStep(.46f, 1f, grow);
            DrawFeather(output, root, width * (.24f - local * .10f), length, i * (.08f + .18f * open), faded);
            var spark = root + new Point(i * width * local * .077f, 0f, height * (.27f + .38f * local));
            DrawFacing(output, Ember, spark, width * .085f, height * .14f, faded);
        }
    }

    /// <summary>回春的叶片与真正回血后出现的短反馈共用素材。</summary>
    private static void DrawRecovery(List<PixelDraw> output, Point foot, float width, float height,
        float wave, float settle, float end, float pulse, Rgba32 tint)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var center = foot + new Point(side * width * (.31f + .07f * wave), 0f,
                height * (.31f + .09f * wave + pulse * .24f + end * .31f));
            DrawFacing(output, side < 0 ? MirroredLeaf : Leaf, center, width * (.22f + .11f * pulse) * settle,
                height * (.15f + .09f * pulse), tint);
        }
    }

    /// <summary>火羽由外围收进身旁，持续时伏低，只在重生时离体上扬。</summary>
    private static void DrawNirvana(List<PixelDraw> output, Point foot, float width, float height,
        float age, float end, Rgba32 tint)
    {
        float close = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .65f));
        var heat = tint.WithAlpha((byte)(tint.A * (.28f + close * .72f)));
        DrawGround(output, CinderBed, foot, width * (.54f + .30f * (1f - close)), width * .40f, heat);
        for (int i = -2; i <= 2; i++)
        {
            float breath = .5f + .5f * Mathf.Sin(age * 4.4f + i * 1.25f);
            float flank = Mathf.Abs(i);
            float x = i * width * (.15f + .19f * (1f - close) + .14f * end);
            float rise = height * (.15f + .28f * close + breath * .10f - .065f * flank);
            var position = foot + new Point(x, (i % 2 == 0 ? -.10f : .11f) * width, rise * (1f - end * .55f));
            float length = height * (.30f + .36f * close + .21f * breath - .07f * flank) * (1f - end * .47f);
            DrawFeather(output, position, width * (.19f + .025f * breath), length, -.18f * i * (1f - end), heat);
            if (breath > .62f)
                DrawFacing(output, Ember, position + Point.UnitZ * (length * (.5f + breath * .28f)),
                    width * .056f, height * .094f, heat);
        }
    }

    /// <summary>随身体高度放一块贴地材料。</summary>
    private static void DrawGround(List<PixelDraw> output, PixelImage image, Point foot, float width, float depth, Rgba32 tint) =>
        output.Add(new PixelDraw(image, foot + Point.UnitZ * .025f, Point.UnitX * width, Point.UnitY * depth,
            PixelPlacement.Ground, tint, relativeHeight: true));

    /// <summary>羽尖朝运动一侧倾斜，根部仍落在真实位置附近。</summary>
    private static void DrawFeather(List<PixelDraw> output, Point position, float width, float length, float lean, Rgba32 tint) =>
        output.Add(new PixelDraw(Feather, position, new Point(1f, 0f, -lean) * width,
            new Point(lean, 0f, 1f) * length, PixelPlacement.Oriented, tint, relativeHeight: true));

    /// <summary>黏斑有暗边、青绿本色和两枚湿亮点。</summary>
    private static PixelImage MakePoisonStain()
    {
        var picture = new PixelSurface(12, 15);
        picture.Polygon(new Rgba32(34, 53, 28, 242), new(0, 3), new(3, 2), new(4, 5), new(8, 4),
            new(11, 7), new(12, 11), new(9, 14), new(4, 13), new(2, 10), new(2, 7));
        picture.Polygon(new Rgba32(104, 140, 43, 237), new(2, 4), new(5, 5), new(8, 5), new(11, 8),
            new(10, 11), new(7, 13), new(4, 11), new(3, 7));
        picture.Polygon(new Rgba32(168, 198, 67, 245), new(4, 8), new(5, 12), new(8, 12), new(10, 9), new(7, 9));
        picture.Set(6, 11, new Rgba32(233, 238, 126, 255));
        picture.Set(3, 5, new Rgba32(208, 227, 100, 255));
        return picture.Capture();
    }

    /// <summary>火羽从红褐羽根过渡到金白羽脊，边沿有断续火尖。</summary>
    private static PixelImage MakeFeather()
    {
        var picture = new PixelSurface(15, 24);
        picture.Polygon(new Rgba32(82, 30, 38, 245), new(0, 1), new(1, 7), new(5, 12), new(4, 17),
            new(8, 16), new(11, 24), new(14, 17), new(11, 12), new(15, 11), new(10, 4), new(5, 1));
        picture.Polygon(new Rgba32(189, 51, 34, 255), new(2, 2), new(3, 8), new(7, 13), new(6, 16),
            new(9, 16), new(11, 22), new(13, 16), new(10, 11), new(13, 10), new(10, 5), new(5, 2));
        picture.Polygon(new Rgba32(255, 130, 41, 255), new(4, 3), new(5, 9), new(9, 13), new(11, 20),
            new(11, 15), new(9, 10), new(10, 7), new(7, 4));
        picture.Polygon(new Rgba32(255, 217, 111, 255), new(5, 4), new(7, 10), new(10, 15), new(8, 9), new(8, 5));
        picture.Set(8, 12, new Rgba32(255, 244, 164, 255));
        return picture.Capture();
    }

    /// <summary>脚下的炭灰和断续火屑组成低矮的底面。</summary>
    private static PixelImage MakeCinderBed()
    {
        var picture = new PixelSurface(23, 13);
        picture.Polygon(new Rgba32(53, 36, 29, 172), new(0, 5), new(3, 2), new(12, 0), new(20, 3),
            new(23, 8), new(17, 11), new(9, 13), new(3, 10));
        picture.Polygon(new Rgba32(146, 60, 33, 200), new(2, 5), new(5, 3), new(9, 2), new(10, 4), new(5, 4), new(3, 7));
        picture.Polygon(new Rgba32(158, 69, 33, 184), new(12, 11), new(16, 9), new(19, 6), new(21, 8), new(18, 10));
        picture.Set(5, 4, new Rgba32(252, 155, 55, 230));
        picture.Set(17, 9, new Rgba32(255, 167, 61, 223));
        return picture.Capture();
    }
}
