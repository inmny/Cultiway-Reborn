using System;
using System.Collections.Generic;
using System.Numerics;

namespace PixelFx.Cultiway;

public sealed partial class OfficialEffects
{
    /// <summary>人物状态附着在实际持有者，护持大小由游戏提供。</summary>
    public const string StatusReserve = "cultiway:status/reserve", StatusGuard = "cultiway:status/guard";

    /// <summary>分光剑影与钟罩共用的能力画法编号。</summary>
    public const string ArrayBlade = "cultiway:skill/array-blade", BellWard = "cultiway:ward/bell",
        BellImpact = "cultiway:ward/impact";

    /// <summary>登记由真实状态、刃段及护罩驱动的画法。</summary>
    /// <param name="registry">当前效果目录。</param>
    private void RegisterSkillPainters(EffectRegistry registry)
    {
        registry.AddPainter(StatusReserve, DrawReserve);
        registry.AddPainter(StatusGuard, DrawGuard);
        registry.AddPainter(ArrayBlade, DrawArrayBlade);
        registry.AddPainter(BellWard, DrawBell);
        registry.AddPainter(BellImpact, DrawBellImpact);
    }

    /// <summary>范围分送的半径只限定落点，单片亮痕和余烬按地块尺寸封顶。</summary>
    private const string SpreadPainter = "cultiway:impact/spread";

    private void DrawSpread(in EffectPose pose, List<PixelDraw> output)
    {
        float radius = Math.Min(pose.Size.X, pose.Size.Y) * .5f;
        float age = PixelMotion.Clamp01(pose.Build);
        if (radius <= 0f || age >= 1f || pose.Tint.A == 0) return;

        bool fire = pose.Material != null && Has(pose.Material, "fire", "flame", "ember", "meteor_heat");
        var color = fire ? new Rgba32(255, 98, 26) : ColorFor(pose.Material);
        var light = Rgba32.Mix(color, new Rgba32(255, 251, 180), .76f);
        float reach = 1f - (1f - age) * (1f - age);
        float scale = Math.Min(.6f, radius * .36f);
        int count = Math.Min(24, 6 + (int)(radius * 4));
        int frame = Frame(pose.Time);
        for (int i = 0; i < count; i++)
        {
            float variation = Fraction(i * .618034f + .17f);
            Vector3 ray = Heading(i * 2.399963f);
            float travel = (.4f + .6f * reach) * (.68f + .32f * variation);
            float length = scale * (.5f + variation * .5f) * (1f - age);
            float height = Math.Min(pose.Size.Z * .44f, radius * .6f) * (4f * age * (1f - age));
            var tip = pose.Center + ray * (radius * travel) + Vector3.UnitZ * (height * variation);
            var across = new Vector3(-ray.Y, ray.X, 0);
            byte alpha = (byte)(255 * (1f - age * age));
            Panel(fire ? Shape.Flame : Shape.Beam, frame, in pose, output, tip - ray * (length * .5f),
                ray * length, across * (.32f * length), color.WithAlpha(alpha));
            Sprite(Shape.Spark, frame, in pose, output, tip, .32f * length, .5f * length, light.WithAlpha(alpha));
        }
    }

    /// <summary>三颗凝实的灵珠绕持有者运动。</summary>
    private void DrawReserve(in EffectPose pose, List<PixelDraw> output)
    {
        float width = pose.Size.X;
        for (int i = 0; i < 3; i++)
        {
            float angle = (float)pose.Time + i * 2.0943951f;
            Vector3 point = pose.Center + new Vector3((float)Math.Cos(angle) * width * .5f,
                (float)Math.Sin(angle) * width * .5f, pose.Size.Z * .5f + (float)Math.Sin(angle * 2f) * width * .1f);
            float bead = pose.Size.Z * .14f;
            output.Add(new PixelDraw(Get(Shape.Shard, 0), point, Vector3.UnitX * bead, Vector3.UnitZ * bead,
                PixelPlacement.Billboard, pose.Tint, relativeHeight: pose.RelativeHeight));
        }
    }

    /// <summary>护持以脚下范围为底，高处的短弧随世界时间缓慢转动。</summary>
    private void DrawGuard(in EffectPose pose, List<PixelDraw> output)
    {
        Vector3 foot = pose.Center + Vector3.UnitZ * .04f;
        output.Add(new PixelDraw(Get(Shape.Ring, 0), foot, Vector3.UnitX * pose.Size.X,
            Vector3.UnitY * pose.Size.Y, PixelPlacement.Ground, pose.Tint, relativeHeight: pose.RelativeHeight));
        float angle = (float)(pose.Time * .68d);
        Vector3 right = new((float)Math.Cos(angle), (float)Math.Sin(angle), 0);
        output.Add(new PixelDraw(Get(Shape.Binding, 0), foot + Vector3.UnitZ * pose.Size.Z * .45f,
            right * pose.Size.X, Vector3.UnitZ * pose.Size.Z * .53f, PixelPlacement.Oriented,
            pose.Tint.WithAlpha((byte)(pose.Tint.A * .65f)), relativeHeight: pose.RelativeHeight));
    }

    /// <summary>剑身沿实际刃段摆放，纵向俯仰也来自同一刃段。</summary>
    private void DrawArrayBlade(in EffectPose pose, List<PixelDraw> output)
    {
        Vector3 along = Vector3.Normalize(pose.Forward);
        Vector3 reference = Math.Abs(along.Z) > .94f ? Vector3.UnitX : Vector3.UnitZ;
        Vector3 across = Vector3.Normalize(Vector3.Cross(reference, along));
        output.Add(new PixelDraw(Get(Shape.Sword, 0), pose.Center, along * pose.Size.Y, across * pose.Size.X,
            PixelPlacement.Oriented, pose.Tint, relativeHeight: pose.RelativeHeight));
    }

    /// <summary>钟身用实际宽度和高度摆放，底沿经过真实钟面脚下。</summary>
    private void DrawBell(in EffectPose pose, List<PixelDraw> output)
    {
        output.Add(new PixelDraw(Get(Shape.Bell, 0), pose.Center,
            Vector3.UnitX * Math.Max(pose.Size.X, pose.Size.Y), Vector3.UnitZ * pose.Size.Z,
            PixelPlacement.Billboard, pose.Tint, relativeHeight: pose.RelativeHeight));
        Vector3 floor = pose.Center - Vector3.UnitZ * (pose.Size.Z * .5f - .015f);
        output.Add(new PixelDraw(Get(Shape.Ring, 0), floor, Vector3.UnitX * pose.Size.X,
            Vector3.UnitY * pose.Size.Y, PixelPlacement.Ground, pose.Tint, relativeHeight: pose.RelativeHeight));
    }

    /// <summary>在确认挡招的位置显示短暂亮沿。</summary>
    private void DrawBellImpact(in EffectPose pose, List<PixelDraw> output)
    {
        Vector3 direction = FlatDirection(pose.Forward);
        Vector3 across = new(-direction.Y, direction.X, 0);
        output.Add(new PixelDraw(Get(Shape.Ring, 0), pose.Center, across * pose.Size.X,
            Vector3.UnitZ * pose.Size.Z, PixelPlacement.Oriented, pose.Tint, light: true,
            relativeHeight: pose.RelativeHeight));
    }

    /// <summary>状态和护罩各有独立像素剪影。</summary>
    private static void PaintSkillSilhouette(Shape shape, PixelSurface surface)
    {
        switch (shape)
        {
            case Shape.Binding:
                surface.Polygon(Gray(103, 165), new(1, 12), new(7, 19), new(17, 16), new(23, 11),
                    new(32, 9), new(46, 14), new(47, 18), new(34, 15), new(30, 5), new(23, 3),
                    new(17, 10), new(7, 13), new(1, 8));
                surface.Polygon(Gray(211), new(3, 13), new(7, 16), new(17, 14), new(26, 8), new(33, 12),
                    new(44, 16), new(34, 14), new(26, 5), new(18, 11), new(7, 14));
                break;
            case Shape.Frost:
                surface.Polygon(Gray(99, 212), new(1, 0), new(5, 11), new(18, 21), new(22, 32),
                    new(32, 21), new(43, 7), new(47, 0));
                surface.Polygon(Gray(185, 233), new(4, 0), new(18, 21), new(22, 29), new(25, 11), new(20, 0));
                surface.Polygon(Gray(245), new(22, 26), new(21, 12), new(8, 1), new(16, 13));
                surface.Polygon(Gray(139), new(26, 1), new(31, 15), new(39, 7), new(43, 1));
                break;
            case Shape.Bell:
                surface.Polygon(Gray(142, 116), new(0, 1), new(5, 8), new(9, 21), new(14, 27), new(21, 30),
                    new(21, 32), new(27, 32), new(27, 30), new(34, 27), new(39, 21), new(43, 8),
                    new(48, 1), new(43, 0), new(5, 0));
                surface.Polygon(Gray(226, 197), new(1, 1), new(6, 7), new(10, 20), new(15, 26), new(23, 30),
                    new(21, 28), new(16, 24), new(12, 19), new(8, 6), new(5, 1));
                surface.Polygon(Gray(202, 173), new(47, 1), new(42, 7), new(38, 20), new(33, 26), new(25, 30),
                    new(28, 27), new(32, 24), new(36, 19), new(40, 6), new(44, 1));
                surface.Fill(new PixelRect(2, 0, 44, 2), Gray(245, 211));
                surface.Fill(new PixelRect(5, 4, 38, 1), Gray(195, 170));
                surface.Fill(new PixelRect(12, 19, 24, 1), Gray(217, 156));
                for (int x = 15; x <= 34; x += 6)
                {
                    surface.Fill(new PixelRect(x, 8, 2, 7), Gray(228, 168));
                    surface.Set(x + 2, 12, Gray(221, 191));
                }
                break;
        }
    }
}
