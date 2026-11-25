#if PIXELFX_LIBRARY
using System;
using System.Collections.Generic;
using System.Numerics;

namespace PixelFx.Cultiway;

public sealed partial class OfficialEffects
{
    /// <summary>人物状态附着在实际持有者，护持大小由游戏提供。</summary>
    public const string StatusReserve = "cultiway:status/reserve", StatusPoison = "cultiway:status/poison",
        StatusBind = "cultiway:status/bind", StatusFreeze = "cultiway:status/freeze", StatusGuard = "cultiway:status/guard";

    /// <summary>分光剑影与钟罩共用的能力画法编号。</summary>
    public const string ArrayBlade = "cultiway:skill/array-blade", BellWard = "cultiway:ward/bell",
        BellImpact = "cultiway:ward/impact";

    /// <summary>登记由真实状态、刃段及护罩驱动的画法。</summary>
    /// <param name="registry">当前效果目录。</param>
    private void RegisterSkillPainters(EffectRegistry registry)
    {
        registry.AddPainter(StatusReserve, DrawReserve);
        registry.AddPainter(StatusPoison, DrawPoison);
        registry.AddPainter(StatusBind, (in EffectPose pose, List<PixelDraw> output) =>
            DrawHeldStatus(Shape.Binding, in pose, output));
        registry.AddPainter(StatusFreeze, (in EffectPose pose, List<PixelDraw> output) =>
            DrawHeldStatus(Shape.Frost, in pose, output));
        registry.AddPainter(StatusGuard, DrawGuard);
        registry.AddPainter(ArrayBlade, DrawArrayBlade);
        registry.AddPainter(BellWard, DrawBell);
        registry.AddPainter(BellImpact, DrawBellImpact);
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

    /// <summary>毒斑贴在身边，颜色分组随时间缓慢变化。</summary>
    private void DrawPoison(in EffectPose pose, List<PixelDraw> output)
    {
        int phase = (int)(pose.Time * 6d) % 12;
        output.Add(new PixelDraw(Get(Shape.PoisonStain, phase), pose.Center + Vector3.UnitZ * pose.Size.Z * .46f,
            Vector3.UnitX * pose.Size.X, Vector3.UnitZ * pose.Size.Z * .8f, PixelPlacement.Billboard, pose.Tint,
            relativeHeight: pose.RelativeHeight));
    }

    /// <summary>束缚扣环与冰晶从脚边生起，位置跟随实际身体。</summary>
    private void DrawHeldStatus(Shape shape, in EffectPose pose, List<PixelDraw> output)
    {
        float height = pose.Size.Z * (shape == Shape.Frost ? .69f : .41f);
        float width = pose.Size.X * (shape == Shape.Frost ? .37f : .43f);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 2.0943951f;
            var direction = new Vector3((float)Math.Cos(angle), (float)Math.Sin(angle), 0);
            Vector3 center = pose.Center + direction * pose.Size.X * .35f + Vector3.UnitZ * height * .48f;
            output.Add(new PixelDraw(Get(shape, 0), center, new Vector3(-direction.Y, direction.X, 0) * width,
                Vector3.UnitZ * height, PixelPlacement.Oriented, pose.Tint, relativeHeight: pose.RelativeHeight));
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
    private static void PaintSkillSilhouette(Shape shape, PixelSurface surface, int phase)
    {
        switch (shape)
        {
            case Shape.PoisonStain:
                for (int i = 0; i < 10; i++)
                {
                    float x = 7f + PixelMotion.Noise(35, i) * 33f;
                    float y = 4f + PixelMotion.Noise(36, i) * 23f;
                    float radius = 1.7f + PixelMotion.Noise(37, i + phase / 3) * 4.5f;
                    surface.Polygon(Gray(i < 7 ? 111 : 182, 119), new(x - radius, y - 2), new(x - radius, y + 2),
                        new(x, y + radius), new(x + radius, y + 1), new(x + radius - 1, y - 2),
                        new(x + 1, y - radius));
                    if (i > 5) surface.Set((int)x, (int)y + 1, Gray(219, 211));
                }
                break;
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
#endif
