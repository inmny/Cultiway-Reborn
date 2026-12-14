using System;
using System.Collections.Generic;
using System.Numerics;

namespace PixelFx.Cultiway;

public sealed partial class OfficialEffects
{
    public const string SpiritAura = "cultiway:formation/spirit", SectVein = "cultiway:artifact/sect-vein";

    public const string StoneWard = "cultiway:ward/slate", StoneWardContact = "cultiway:ward/slate-contact";

    /// <summary>局部冲击使用材料碎屑，脱离原形体包围盒。</summary>
    public const string StoneBurst = "cultiway:impact/stone", EmberBurst = "cultiway:impact/ember";

    private void RegisterFormationPainters(EffectRegistry registry)
    {
        registry.AddPainter(StoneBurst, (in EffectPose pose, List<PixelDraw> output) => Burst(in pose, output, false));
        registry.AddPainter(EmberBurst, (in EffectPose pose, List<PixelDraw> output) => Burst(in pose, output, true));
        registry.AddPainter(StoneWard, DrawStoneWard);
        registry.AddPainter(StoneWardContact, DrawStoneContact);
        registry.AddPainter(SpiritAura, DrawSpiritAura);
        registry.AddPainter(SectVein, DrawSectVein);
    }

    /// <summary>岩甲按护体构造的实际展开量升起，中间留出人物的位置。</summary>
    private void DrawStoneWard(in EffectPose pose, List<PixelDraw> output)
    {
        float scale = Math.Min(1f, Math.Max(pose.Size.X, pose.Size.Y) * .48f);
        if (scale < .05f) return;
        for (int i = 0; i < 6; i++)
        {
            var dir = Heading(i * 1.0471976f + (float)(pose.Time % 60d) * .73f);
            var plate = pose.Center + dir * (.76f * scale) + Vector3.UnitZ * (.25f * scale);
            Sprite(Shape.Slate, 0, in pose, output, plate, .38f * scale, .58f * scale,
                new Rgba32(246, 190, 112, (byte)(dir.Y < -.5f ? 156 : 236)));
        }
    }

    /// <summary>只有吸收了实际伤害才弹出小岩屑。碎片尺寸独立于原版墙体的长宽比。</summary>
    private void DrawStoneContact(in EffectPose pose, List<PixelDraw> output)
    {
        float scale = Math.Min(1f, Math.Max(pose.Size.X, pose.Size.Y) * .34f);
        int frame = Frame(pose.Time);
        for (int i = 0; i < 9; i++)
        {
            var dir = Heading(i * 2.399963f + (float)(pose.Time % 60d) * 1.6f);
            float reach = (.46f + .16f * (i % 4)) * scale;
            Vector3 point = pose.Center + dir * reach + Vector3.UnitZ * (.13f + (i % 3) * .22f) * scale;
            Sprite(Shape.Shard, frame, in pose, output, point, .20f * scale, .27f * scale,
                i % 3 == 0 ? new Rgba32(255, 225, 140, 255) : new Rgba32(182, 141, 94, 230));
        }
    }

    /// <summary>按局部投影的实际成形程度迸出碎屑。中心留给受击者，外沿短亮、下落、消散。</summary>
    private void Burst(in EffectPose pose, List<PixelDraw> output, bool hot)
    {
        float scale = PixelMotion.Clamp01(Math.Max(pose.Size.X, pose.Size.Y) / (hot ? 1.8f : 5f));
        if (scale < .02f) return;
        float time = (float)(pose.Time % 60d);
        int frame = Frame(time);
        var core = hot ? new Rgba32(255, 237, 149) : new Rgba32(255, 221, 144);
        var rim = hot ? new Rgba32(255, 94, 23) : new Rgba32(182, 130, 80);
        for (int i = 0; i < 18; i++)
        {
            Vector3 ray = Heading(2.399963f * i);
            float age = Fraction(time * 1.9f + i * .381966f);
            float size = scale * (1f - age * .74f);
            float radius = (.26f + age * (hot ? 1.55f : 1.12f)) * scale;
            float up = hot ? age * age * 1.2f : 1.6f * age * (1f - age);
            var point = pose.Center + ray * radius + Vector3.UnitZ * ((up + .06f) * scale);
            if (i % 3 == 0)
            {
                Sprite(Shape.Vapor, frame, in pose, output, point, .59f * size, .32f * size, rim.WithAlpha(95));
                Panel(Shape.Crack, frame, in pose, output, pose.Center + ray * (.56f * scale),
                    ray * (.86f * size), new Vector3(-ray.Y, ray.X, 0) * (.17f * size), core);
            }
            if (hot)
            {
                Vector3 stem = (ray * .48f + Vector3.UnitZ * .68f) * size;
                Vector3 side = new Vector3(-ray.Y, ray.X, 0) * (.31f * size);
                Panel(Shape.Flame, frame, in pose, output, point, stem, side, rim);
                Panel(Shape.Flame, frame, in pose, output, point, stem * .56f, side * .57f, core);
            }
            else Sprite(Shape.Shard, frame, in pose, output, point, .22f * size, .29f * size, i % 3 == 0 ? core : rim);
            Sprite(Shape.Spark, frame, in pose, output, point + ray * (.28f * scale), .10f * size, .16f * size, core);
        }
    }

    private void DrawSpiritAura(in EffectPose pose, List<PixelDraw> output)
    {
        float radius = pose.Size.X;
        int frame = Frame(pose.Time);
        Sprite(Shape.Orbit, frame, in pose, output, pose.Center + Vector3.UnitZ * radius * .62f, radius * .46f,
            radius * .4f, pose.Tint);
        for (int i = 0; i < 6; i++)
        {
            Vector3 direction = Heading(i * 1.0471976f + (float)pose.Time * .12f);
            Vector3 point = pose.Center + direction * radius * .29f + Vector3.UnitZ * radius * .10f;
            Panel(Shape.Leaf, frame, in pose, output, point, direction * radius * .22f, Vector3.UnitZ * radius * .13f,
                pose.Tint.WithAlpha((byte)(pose.Tint.A * .66f)));
        }
    }

    private void DrawSectVein(in EffectPose pose, List<PixelDraw> output)
    {
        output.Add(new PixelDraw(Get(Shape.SectVein, 0), pose.Center, Vector3.UnitX * pose.Size.X, Vector3.UnitY * pose.Size.Y,
            PixelPlacement.Ground, pose.Tint, relativeHeight: pose.RelativeHeight));
    }

    private void Sprite(Shape shape, int frame, in EffectPose pose, List<PixelDraw> output, Vector3 point, float width, float height, Rgba32 color) =>
        output.Add(new PixelDraw(Get(shape, frame), point, Vector3.UnitX * width, Vector3.UnitZ * height,
            PixelPlacement.Billboard, color, relativeHeight: pose.RelativeHeight));

    private void Panel(Shape shape, int frame, in EffectPose pose, List<PixelDraw> output, Vector3 point, Vector3 right, Vector3 up, Rgba32 color) =>
        output.Add(new PixelDraw(Get(shape, frame), point, right, up, PixelPlacement.Oriented, color,
            relativeHeight: pose.RelativeHeight));

    private static Vector3 Heading(float angle) => new((float)Math.Cos(angle), (float)Math.Sin(angle), 0);
    private static float Fraction(float value) => value - (float)Math.Floor(value);
    private static int Frame(double time) => (int)Math.Floor(Math.Max(0, time) * 12d) % 12;

    private static void PaintSectVein(PixelSurface surface)
    {
        for (int branch = -1; branch <= 1; branch++)
        {
            Vector2 Bend(float progress) => new(24 + branch * (3 + 16 * progress * progress) +
                (float)Math.Sin(progress * 5f + branch) * 2.4f, 31 - progress * (branch == 0 ? 31 : 26));
            for (int step = 0; step < 12; step++)
            {
                float progress = step / 12f;
                Vector2 start = Bend(progress), end = Bend((step + 1) / 12f);
                float width = 3.8f * (1f - progress * .84f);
                byte alpha = (byte)(224 - progress * 130);
                surface.Polygon(Gray(113, alpha), start + new Vector2(-width, 0), start + new Vector2(width, 0),
                    end + new Vector2(width * .93f, 0), end + new Vector2(-width * .93f, 0));
                surface.Polygon(Gray(224, alpha), start + new Vector2(-width * .26f, 0), start + new Vector2(width * .19f, 0),
                    end + new Vector2(width * .18f, 0), end + new Vector2(-width * .24f, 0));
            }
        }
    }
}
