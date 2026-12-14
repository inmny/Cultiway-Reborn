using System;
using System.Collections.Generic;
using System.Numerics;

namespace PixelFx.Cultiway;

public sealed partial class OfficialEffects
{
    public const string SwordAura = "cultiway:formation/sword", SpiritAura = "cultiway:formation/spirit",
        BodyAura = "cultiway:formation/body", DragonAura = "cultiway:formation/dragon",
        YinAura = "cultiway:formation/yin", YangAura = "cultiway:formation/yang", SectVein = "cultiway:artifact/sect-vein";

    public const string StoneWard = "cultiway:ward/slate", StoneWardContact = "cultiway:ward/slate-contact";

    /// <summary>局部冲击使用材料碎屑，脱离原形体包围盒。</summary>
    public const string StoneBurst = "cultiway:impact/stone", EmberBurst = "cultiway:impact/ember";

    private static readonly string[] phaseKeys =
    {
        "cultiway:formation/metal", "cultiway:formation/wood", "cultiway:formation/water",
        "cultiway:formation/fire", "cultiway:formation/earth"
    };

    /// <summary>从实际相位读取对应画法。</summary>
    public static string PhaseAura(int phase) => phaseKeys[Math.Max(0, phase) % phaseKeys.Length];

    private void RegisterFormationPainters(EffectRegistry registry)
    {
        registry.AddPainter(StoneBurst, (in EffectPose pose, List<PixelDraw> output) => Burst(in pose, output, false));
        registry.AddPainter(EmberBurst, (in EffectPose pose, List<PixelDraw> output) => Burst(in pose, output, true));
        registry.AddPainter(StoneWard, DrawStoneWard);
        registry.AddPainter(StoneWardContact, DrawStoneContact);
        registry.AddPainter(SwordAura, DrawSwordAura);
        registry.AddPainter(SpiritAura, DrawSpiritAura);
        registry.AddPainter(BodyAura, (in EffectPose pose, List<PixelDraw> output) => DrawAvatar(Shape.Colossus, in pose, output));
        registry.AddPainter(DragonAura, (in EffectPose pose, List<PixelDraw> output) => DrawAvatar(Shape.Dragon, in pose, output));
        registry.AddPainter(YinAura, DrawYinAura);
        registry.AddPainter(YangAura, DrawYangAura);
        registry.AddPainter(SectVein, DrawSectVein);
        for (int phase = 0; phase < phaseKeys.Length; phase++)
        {
            int element = phase;
            registry.AddPainter(PhaseAura(element), (in EffectPose pose, List<PixelDraw> output) => DrawPhase(element, in pose, output));
        }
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

    private void DrawSwordAura(in EffectPose pose, List<PixelDraw> output)
    {
        float radius = pose.Size.X;
        Vector3 center = pose.Center + Vector3.UnitZ * radius * .51f;
        Blade(in pose, output, center, pose.Forward * .36f + Vector3.UnitZ, radius * .91f, radius * .22f, pose.Tint);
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

    private void DrawAvatar(Shape avatar, in EffectPose pose, List<PixelDraw> output)
    {
        float height = pose.Size.Z;
        Vector3 center = pose.Center + Vector3.UnitZ * height * .5f;
        if (avatar == Shape.Colossus)
        {
            center += pose.Forward * height * .1f;
            Sprite(avatar, 0, in pose, output, center, height * .76f, height, pose.Tint);
        }
        else
        {
            Vector3 right = Heading((float)pose.Time * .21f);
            Panel(avatar, 0, in pose, output, center, right * height * 1.02f, Vector3.UnitZ * height, pose.Tint);
        }
    }

    private void DrawYinAura(in EffectPose pose, List<PixelDraw> output)
    {
        float radius = pose.Size.X;
        int frame = Frame(pose.Time);
        float time = (float)pose.Time;
        for (int i = 0; i < 8; i++)
        {
            float gather = Fraction(time * .23f + i * .117f);
            Vector3 direction = Heading(i * 2.3999632f);
            Vector3 point = pose.Center + direction * radius * ((.34f + i % 3 * .16f) * (1f - gather * .36f));
            Sprite(Shape.Vapor, frame, in pose, output, point + Vector3.UnitZ * radius * .026f,
                radius * .4f, radius * .13f, new Rgba32(89, 110, 148, (byte)(pose.Tint.A * .29f)));
            Sprite(Shape.Frost, 0, in pose, output, point + Vector3.UnitZ * radius * .08f,
                radius * .12f, radius * (.14f + .06f * gather), new Rgba32(156, 187, 219, (byte)(pose.Tint.A * .72f)));
        }
    }

    private void DrawYangAura(in EffectPose pose, List<PixelDraw> output)
    {
        float radius = pose.Size.X;
        int frame = Frame(pose.Time);
        float time = (float)pose.Time;
        for (int i = 0; i < 10; i++)
        {
            float pulse = Fraction(time * .88f + i * .173f);
            Vector3 direction = Heading(i * 2.3999632f);
            Vector3 point = pose.Center + direction * radius * (.15f + pulse * .59f) + Vector3.UnitZ * radius * (.09f + pulse * .19f);
            Sprite(Shape.Flame, frame, in pose, output, point, radius * .19f, radius * (.27f + pulse * .14f),
                pose.Tint.WithAlpha((byte)(pose.Tint.A * (1f - pulse))));
        }
        Sprite(Shape.Orbit, frame, in pose, output, pose.Center + Vector3.UnitZ * radius * .15f,
            radius * .35f, radius * .30f, new Rgba32(255, 237, 145, pose.Tint.A));
    }

    private void DrawPhase(int phase, in EffectPose pose, List<PixelDraw> output)
    {
        float progress = PixelMotion.Clamp01(pose.Build);
        if (progress < .16f)
            PhaseLayer((phase + 4) % 5, in pose, output, 1f, (1f - progress / .16f) * .22f);
        float opening = .36f + .64f * PixelMotion.Clamp01(progress / .2f);
        PhaseLayer(phase, in pose, output, opening, 1f);
    }

    private void PhaseLayer(int phase, in EffectPose pose, List<PixelDraw> output, float opening, float alpha)
    {
        float radius = pose.Size.X;
        int frame = Frame(pose.Time);
        byte opacity = (byte)(pose.Tint.A * alpha);
        switch (phase)
        {
            case 0:
                for (int i = -2; i <= 2; i++)
                {
                    Vector3 point = pose.Center + Vector3.UnitX * i * radius * .23f + Vector3.UnitZ * radius * .37f * opening;
                    Blade(in pose, output, point, new Vector3(-.20f + i * .09f, .14f, 1f),
                        radius * .74f * opening, radius * .16f * opening, new Rgba32(192, 215, 239, opacity));
                }
                break;
            case 1:
                for (int i = 0; i < 4; i++)
                {
                    Vector3 direction = Heading(i * 1.5707963f + .21f);
                    Vector3 point = pose.Center + direction * radius * .39f * opening + Vector3.UnitZ * radius * .13f;
                    Panel(Shape.Growth, frame, in pose, output, point, direction * radius * .78f * opening,
                        Vector3.UnitZ * radius * .28f, new Rgba32(121, 191, 98, opacity));
                }
                break;
            case 2:
                for (int i = 0; i < 2; i++)
                {
                    Vector3 direction = Heading(i * 2.5307274f + .35f);
                    Vector3 point = pose.Center + direction * radius * .23f + Vector3.UnitZ * radius * .15f;
                    Panel(Shape.Wave, frame, in pose, output, point, direction * radius * .76f * opening,
                        Vector3.UnitZ * radius * .32f, new Rgba32(113, 200, 226, opacity));
                }
                break;
            case 3:
                for (int i = 0; i < 5; i++)
                {
                    Vector3 point = pose.Center + Heading(i * 2.3999632f) * radius * .42f + Vector3.UnitZ * radius * .23f * opening;
                    Sprite(Shape.Flame, frame, in pose, output, point, radius * .27f * opening,
                        radius * .53f * opening, new Rgba32(255, 131, 53, opacity));
                }
                break;
            case 4:
                for (int i = 0; i < 4; i++)
                {
                    Vector3 point = pose.Center + Heading(i * 1.5707963f + .42f) * radius * .47f + Vector3.UnitZ * radius * .19f * opening;
                    Sprite(Shape.Shard, 0, in pose, output, point, radius * (.27f + i * .03f) * opening,
                        radius * .42f * opening, new Rgba32(226, 174, 119, opacity));
                }
                break;
        }
    }

    private void DrawSectVein(in EffectPose pose, List<PixelDraw> output)
    {
        output.Add(new PixelDraw(Get(Shape.SectVein, 0), pose.Center, Vector3.UnitX * pose.Size.X, Vector3.UnitY * pose.Size.Y,
            PixelPlacement.Ground, pose.Tint, relativeHeight: pose.RelativeHeight));
    }

    private void Blade(in EffectPose pose, List<PixelDraw> output, Vector3 center, Vector3 direction, float length, float width, Rgba32 color)
    {
        Vector3 across = new(-direction.Z, 0, direction.X);
        Panel(Shape.Sword, 0, in pose, output, center, Vector3.Normalize(direction) * length,
            Vector3.Normalize(across) * width, color);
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

    private static void PaintFormationSilhouette(Shape shape, PixelSurface surface)
    {
        if (shape == Shape.Dragon)
        {
            surface.Polygon(Gray(103, 201), new(0, 3), new(9, 11), new(22, 11), new(30, 15), new(34, 20), new(26, 24),
                new(18, 26), new(16, 29), new(13, 32), new(21, 31), new(24, 29), new(30, 30), new(35, 27),
                new(43, 26), new(46, 22), new(41, 21), new(45, 18), new(39, 16), new(39, 12), new(33, 7),
                new(25, 5), new(16, 7), new(8, 7));
            surface.Polygon(Gray(187, 221), new(6, 7), new(16, 10), new(24, 11), new(32, 17), new(34, 21),
                new(27, 26), new(35, 26), new(40, 23), new(37, 19), new(38, 16), new(33, 11), new(26, 8));
            surface.Fill(new PixelRect(33, 24, 3, 2), Gray(252));
            return;
        }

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
