#if PIXELFX_LIBRARY
using System;
using System.Collections.Generic;
using System.Numerics;
using PixelFx;

namespace PixelFx.Cultiway;

/// <summary>模组默认的像素表现，外部模块可登记自己的部位画法。</summary>
public sealed partial class OfficialEffects : IPixelFxModule
{
    /// <summary>施放当中的形体画法。</summary>
    private enum Shape
    {
        Shard, Blade, Sword, Palm, Flame, Vapor, Wave, Wall, Shield, Growth, Lightning, Seal, Field, Whale,
        Colossus, Orbit, Portal, Leaf, Bloom, Beam, Crack, Ring, Spark, PoisonStain, Binding, Frost, Bell, Dragon, SectVein,
        Veil, FoldedWard, Wake
    }

    /// <summary>同种运动复用绘制结果，只为实际用到的阶段生成贴片。</summary>
    private readonly Dictionary<(Shape, int, string), PixelImage> images = new();

    /// <summary>注册共用画法和实际结果反馈。</summary>
    public void Register(EffectRegistry registry)
    {
        foreach (Shape shape in Enum.GetValues(typeof(Shape)))
        {
            Shape selected = shape;
            registry.AddPainter(Key(selected), (in EffectPose pose, List<PixelDraw> output) =>
                Draw(selected, pose, output));
        }

        registry.Add("cultiway:contact", input => new ContactEffect(input, Get(Shape.Shard, 0), Get(Shape.Seal, 0)));
        RegisterSkillPainters(registry);
        RegisterFormationPainters(registry);
        RegisterArtifactPainters(registry);
    }

    /// <summary>按作用形体选像素轮廓。精确编号允许由作者直接登记覆盖。</summary>
    public static string ShapeFor(string form)
    {
        if (PublishedShape(form) is Shape published) return Key(published);
        if (Has(form, "water_whale")) return Key(Shape.Whale);
        if (Has(form, "colossus", "thunder_god")) return Key(Shape.Colossus);
        if (Has(form, "palm")) return Key(Shape.Palm);
        if (Has(form, "sword_grave", "sword_curtain", "flying_sword", "short_sword", "shared_sword", "energy_sword") ||
            form == "sword") return Key(Shape.Sword);
        if (Has(form, "blade", "sword_qi", "shear", "scythe", "entropy_wedge")) return Key(Shape.Blade);
        if (Has(form, "aegis", "shield", "ice_shell", "entropy_guard")) return Key(Shape.Shield);
        if (Has(form, "wall", "curtain", "bulwark")) return Key(Shape.Wall);
        if (Has(form, "wave", "surge", "spill", "water_flow", "sky_furnace_stream")) return Key(Shape.Wave);
        if (Has(form, "ridge", "folding_ground", "earth_spikes", "mountain_slab", "fracture", "terrain_")) return Key(Shape.Crack);
        if (Has(form, "lightning", "thunder", "electric")) return Key(Shape.Lightning);
        if (Has(form, "ray", "beam", "column", "solar_scale")) return Key(Shape.Beam);
        if (Has(form, "fireball", "flame", "fire_burst", "fox_breath", "sky_furnace")) return Key(Shape.Flame);
        if (Has(form, "fog", "mist", "cloud", "steam", "drape")) return Key(Shape.Vapor);
        if (Has(form, "gate", "mirror", "rift_opening", "space_fold")) return Key(Shape.Portal);
        if (Has(form, "tree", "vine", "branch", "root", "timber")) return Key(Shape.Growth);
        if (Has(form, "leaf", "haste_vanes")) return Key(Shape.Leaf);
        if (Has(form, "healing", "rejuvenation", "frost_flower", "tissue", "life_wood")) return Key(Shape.Bloom);
        if (Has(form, "field", "pool", "domain", "pit", "mantle", "ground", "arena")) return Key(Shape.Field);
        if (Has(form, "seal", "talisman", "packet", "signal", "ritual")) return Key(Shape.Seal);
        if (Has(form, "orb", "vortex", "pole", "yin_transfer", "five_phase", "polarity")) return Key(Shape.Orbit);
        return Key(Shape.Shard);
    }

    /// <summary>按用途选取色阶主色，已有显式染色时可被覆盖。</summary>
    public static Rgba32 ColorFor(string form)
    {
        if (string.IsNullOrEmpty(form)) return new Rgba32(192, 226, 229);
        if (Has(form, "ice", "frost")) return new Rgba32(171, 233, 255);
        if (Has(form, "water", "wave", "steam")) return new Rgba32(115, 212, 226);
        if (Has(form, "fire", "flame", "furnace", "fox_breath", "solar", "yang")) return new Rgba32(255, 165, 70);
        if (Has(form, "lightning", "thunder", "colossus")) return new Rgba32(151, 215, 255);
        if (Has(form, "wood", "leaf", "tree", "vine", "root", "healing", "rejuvenation")) return new Rgba32(136, 225, 120);
        if (Has(form, "poison")) return new Rgba32(144, 189, 82);
        if (Has(form, "earth", "stone", "rock", "mountain", "palm", "fracture")) return new Rgba32(231, 176, 114);
        if (Has(form, "gold", "seal")) return new Rgba32(255, 224, 135);
        if (Has(form, "yin", "shadow", "entropy", "chaos", "rift")) return new Rgba32(189, 142, 235);
        return new Rgba32(192, 226, 229);
    }

    /// <summary>定位共用画法名称。</summary>
    private static string Key(Shape shape) => "cultiway:shape/" + shape.ToString().ToLowerInvariant();

    /// <summary>辨认旧形体声明里的稳定用途。</summary>
    private static bool Has(string form, params string[] words)
    {
        foreach (string word in words)
            if (form.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    /// <summary>按照当前确认的世界大小、位置和成形进度摆放像素图。</summary>
    private void Draw(Shape shape, in EffectPose pose, List<PixelDraw> output)
    {
        int phase = (int)Math.Floor(Math.Max(0, pose.Time) * 12) % 12;
        Vector3 direction = FlatDirection(pose.Forward);
        Vector3 across = new(-direction.Y, direction.X, 0);
        float longSide = Math.Max(.2f, pose.Size.Y);
        float wide = Math.Max(.18f, pose.Size.X);
        float tall = Math.Max(.15f, pose.Size.Z);
        float build = Math.Max(.04f, PixelMotion.Clamp01(pose.Build));
        Rgba32 tint = pose.Tint.WithAlpha((byte)(pose.Tint.A * Math.Min(1, .28f + build)));
        PixelPlacement plane = PixelPlacement.Oriented;
        Vector3 x = direction * longSide;
        Vector3 y = Vector3.UnitZ * Math.Max(tall, wide * .64f);
        switch (shape)
        {
            case Shape.Field:
            case Shape.Seal:
            case Shape.Crack:
            case Shape.Ring:
                plane = PixelPlacement.Ground;
                x = direction * longSide;
                y = across * wide;
                break;
            case Shape.Blade:
            case Shape.Sword:
                y = across * Math.Max(wide, tall * .48f);
                break;
            case Shape.Beam:
                if (pose.Forward.LengthSquared() > .0001f)
                    x = Vector3.Normalize(pose.Forward) * longSide;
                y = across * wide;
                break;
            case Shape.Wall:
                x = across * Math.Max(wide, longSide);
                y = Vector3.UnitZ * tall;
                break;
            case Shape.Shield:
            case Shape.Vapor:
            case Shape.Orbit:
            case Shape.Portal:
            case Shape.Bloom:
            case Shape.Flame:
            case Shape.Shard:
            case Shape.Spark:
                plane = PixelPlacement.Billboard;
                x = across * Math.Max(wide, longSide);
                y = Vector3.UnitZ * Math.Max(tall, wide);
                break;
        }

        string material = null;
        if (shape is Shape.Sword or Shape.Blade or Shape.Shard && pose.Material != null)
        {
            if (Has(pose.Material, "fire", "flame", "ember")) material = "fire";
            else if (Has(pose.Material, "ice", "frost")) material = "ice";
        }
        if (shape is Shape.Sword or Shape.Blade && material == "fire") phase = Math.Min(11, (int)(build * 12));

        output.Add(new PixelDraw(Get(shape, phase, material), pose.Center, x, y, plane, tint,
            light: shape is Shape.Spark or Shape.Beam or Shape.Lightning,
            relativeHeight: pose.RelativeHeight));
    }

    /// <summary>取得一张不随实例移动而改变的像素图。</summary>
    private PixelImage Get(Shape shape, int phase, string material = null)
    {
        if (material != "fire" && shape is Shape.Sword or Shape.Blade or Shape.Shard or Shape.Seal or Shape.Wall or
                Shape.Ring or Shape.Spark or Shape.Binding or Shape.Frost or Shape.Bell or Shape.Dragon or Shape.SectVein or
                Shape.Veil or Shape.FoldedWard or Shape.Wake)
            phase = 0;
        var key = (shape, phase, material);
        if (images.TryGetValue(key, out PixelImage previous)) return previous;
        const int width = 48, height = 32;
        var surface = new PixelSurface(width, height);
        Rgba32 edge = new(46, 51, 61), dark = new(95, 103, 113), mid = new(164, 177, 181), light = new(244, 249, 241);
        void Polygon(Rgba32 color, params Vector2[] points) => surface.Polygon(color, points);
        var bounds = new PixelRect(0, 0, width, height);
        switch (shape)
        {
            case Shape.Veil:
            case Shape.FoldedWard:
            case Shape.Wake:
                PaintArtifactSilhouette(shape, surface);
                break;
            case Shape.Dragon:
            case Shape.SectVein:
                PaintFormationSilhouette(shape, surface);
                break;
            case Shape.PoisonStain:
            case Shape.Binding:
            case Shape.Frost:
            case Shape.Bell:
                PaintSkillSilhouette(shape, surface, phase);
                break;
            case Shape.Sword:
            case Shape.Blade:
                if (material == "fire")
                {
                    FireBlade(surface, phase);
                    break;
                }
                if (material == "ice")
                {
                    IceBody(surface, blade: true);
                    break;
                }
                Polygon(edge, new(1, 11), new(10, 11), new(10, 5), new(14, 7), new(16, 10),
                    new(31, 13), new(47, 17), new(34, 24), new(17, 23), new(14, 27), new(10, 28),
                    new(10, 22), new(2, 21));
                Polygon(mid, new(14, 13), new(32, 13), new(47, 17), new(33, 22), new(15, 21));
                Polygon(light, new(15, 16), new(38, 16), new(47, 17), new(30, 22), new(15, 20));
                Polygon(dark, new(3, 13), new(10, 13), new(13, 9), new(13, 26), new(10, 19), new(3, 19));
                break;
            case Shape.Palm:
                Polygon(edge, new(2, 10), new(13, 8), new(25, 3), new(36, 5), new(45, 12), new(46, 18),
                    new(43, 27), new(38, 30), new(34, 24), new(31, 29), new(25, 25), new(18, 20), new(6, 19));
                Polygon(dark, new(3, 11), new(18, 10), new(28, 6), new(38, 8), new(44, 14),
                    new(44, 21), new(39, 28), new(34, 19), new(26, 25), new(17, 17));
                Polygon(light, new(21, 13), new(32, 10), new(41, 14), new(42, 20), new(38, 25),
                    new(35, 16), new(26, 20));
                break;
            case Shape.Whale:
                Whale(surface, phase);
                break;
            case Shape.Colossus:
                Colossus(surface, phase);
                break;
            case Shape.Wall:
                for (int i = 0; i < 6; i++)
                {
                    int x = i * 8;
                    int top = 23 + (int)(PixelMotion.Noise(12, i) * 8);
                    Polygon(edge, new(x, 2), new(x + 8, 2), new(x + 8, top - 5), new(x + 5, top), new(x, top - 3));
                    Polygon(mid, new(x + 1, 6), new(x + 8, 8), new(x + 8, top - 5), new(x + 5, top), new(x + 1, top - 4));
                    Polygon(light, new(x + 1, top - 7), new(x + 5, top - 1), new(x + 8, top - 5), new(x + 5, top - 4));
                    Polygon(dark, new(x + 1, 6), new(x + 6, 19), new(x + 7, 9), new(x + 6, 4));
                }
                break;
            case Shape.Lightning:
                for (int row = 1; row < height; row++)
                {
                    int x = 18 + (int)(PixelMotion.Noise(57 + phase, row / 3) * 12);
                    surface.Fill(new PixelRect(x - 2, row, 6, 1), dark);
                    surface.Fill(new PixelRect(x - 1, row, 3, 1), light);
                    if (row % 4 == 0) surface.Set(x + row / 2, row, mid);
                }
                break;
            case Shape.Growth:
                Polygon(edge, new(20, 0), new(32, 0), new(30, 16), new(37, 28), new(26, 31), new(21, 24), new(11, 25),
                    new(14, 16), new(21, 14));
                Polygon(mid, new(22, 2), new(28, 2), new(24, 16), new(28, 26), new(23, 30), new(17, 21), new(22, 14));
                Polygon(light, new(12, 21), new(19, 25), new(23, 20), new(20, 16));
                break;
            case Shape.Shard:
            case Shape.Leaf:
                if (material == "ice")
                {
                    IceBody(surface, blade: false);
                    break;
                }
                Polygon(edge, new(3, 12), new(8, 5), new(27, 1), new(41, 4), new(47, 18), new(41, 27), new(23, 31),
                    new(12, 27));
                Polygon(mid, new(3, 12), new(13, 24), new(23, 31), new(41, 27), new(38, 19), new(20, 16));
                Polygon(dark, new(8, 5), new(27, 1), new(41, 4), new(47, 18), new(38, 19), new(20, 16));
                Polygon(light, new(13, 24), new(23, 31), new(41, 27), new(33, 23), new(22, 24));
                break;
            default:
                DrawSurface(shape, phase, surface, bounds);
                break;
        }

        PixelImage image = surface.Capture();
        images.Add(key, image);
        return image;
    }

    /// <summary>热芯由剑格向剑尖连成，边缘继续移动，剑体仅由火形成。</summary>
    private static void FireBlade(PixelSurface surface, int phase)
    {
        surface.Shade(new PixelRect(0, 0, surface.Width, surface.Height), (x, y) =>
        {
            float length = .24f + phase * .069f;
            float u = x / 47f;
            if (u > length) return null;
            float blade = PixelMotion.Clamp01((u - .26f) / Math.Max(.03f, length - .26f));
            double bend = Math.Sin(u * 18 + phase * .9f) * (1 + blade * 2);
            double width = u < .24f ? 4.3 : 5.5 * Math.Pow(1 - blade, .7);
            if (Math.Abs(u - .24f) < .04f) width = 10.1;
            double ripple = Math.Sin(y * .56f + x * .37f - phase) * 2.4;
            double distance = Math.Abs(y - 15.5 - bend);
            double heat = width - distance + ripple;
            if (heat < -.45) return null;
            return heat > width * .52 ? new Rgba32(255, 247, 195) :
                heat > 1.2 ? new Rgba32(255, 191, 98) : new Rgba32(224, 92, 28, 173);
        });
    }

    /// <summary>成片透明的内部留出背景，冰缘和裂面保持明亮。</summary>
    private static void IceBody(PixelSurface surface, bool blade)
    {
        Rgba32 ice = new(156, 224, 250, 174);
        Rgba32 edge = new(244, 255, 255, 237);
        Rgba32 depth = new(103, 163, 205, 114);
        if (blade)
        {
            surface.Polygon(ice, new(2, 13), new(10, 11), new(12, 5), new(18, 10), new(35, 13),
                new(47, 17), new(38, 23), new(17, 24), new(12, 29), new(10, 23), new(2, 20));
            surface.Polygon(depth, new(16, 13), new(35, 13), new(47, 17), new(18, 19));
            surface.Polygon(edge, new(16, 20), new(39, 19), new(47, 17), new(39, 22), new(18, 23));
            surface.Polygon(edge, new(10, 11), new(12, 5), new(16, 11), new(12, 14));
        }
        else
        {
            surface.Polygon(ice, new(4, 11), new(10, 4), new(29, 1), new(43, 9), new(47, 19), new(38, 28),
                new(21, 31), new(9, 24));
            surface.Polygon(depth, new(5, 11), new(19, 16), new(36, 15), new(47, 19), new(41, 9), new(28, 2));
            surface.Polygon(edge, new(8, 24), new(24, 28), new(38, 25), new(46, 19), new(38, 28), new(22, 31));
            surface.Polygon(edge, new(19, 16), new(36, 15), new(28, 18), new(24, 23), new(25, 18));
        }
    }

    /// <summary>程序画出水、光、雾、结界和地裂的内部明暗。</summary>
    private static void DrawSurface(Shape shape, int phase, PixelSurface surface, PixelRect bounds)
    {
        float age = phase / 12f;
        surface.Shade(bounds, (x, y) =>
        {
            double u = (x - 23.5) / 23.5, v = (y - 15.5) / 15.5;
            double r = Math.Sqrt(u * u + v * v);
            double angle = Math.Atan2(v, u);
            double wave = Math.Sin(u * 9 + age * Math.PI * 2);
            float noise = PixelMotion.Noise(91 + phase / 3, y * 79 + x);
            switch (shape)
            {
                case Shape.Flame:
                    double core = Math.Sqrt(Math.Pow((u - .24) * 1.24, 2) + v * v * 1.2);
                    double tail = Math.Abs(v + Math.Sin(u * 16 - age * 6) * .16) * (1.3 + Math.Max(0, -u));
                    double heat = Math.Max(1 - core, (1 + u) * .56 - tail);
                    return heat < .07 ? null : Gray(heat > .61 ? 255 : heat > .34 ? 200 : 125);
                case Shape.Wave:
                    double crest = .33 * wave + .30 * (1 - u * u);
                    if (Math.Abs(u) > .98 || v > crest || v < crest - .66 + (1 - u * u) * -.24) return null;
                    return Gray(v > crest - .14 ? (noise > .34f ? 251 : 192) : v > crest - .30 ? 171 : 102,
                        (byte)(v < crest - .53 ? 185 : 255));
                case Shape.Crack:
                    double seam = .19 * wave + Math.Sin(u * 28) * .07;
                    double d = Math.Abs(v - seam);
                    return d > .19 * (1 - Math.Abs(u) * .65) && (d > .39 || noise < .96f)
                        ? null : Gray(d < .09 ? 56 : 141 + (int)(noise * 78));
                case Shape.Shield:
                case Shape.Portal:
                case Shape.Seal:
                case Shape.Field:
                case Shape.Orbit:
                    double rim = .86 + .058 * Math.Sin(angle * 10 + age * 6.28);
                    if (r > rim) return null;
                    if (r > rim - .12) return Gray(r > rim - .055 ? 230 : 135);
                    if (shape == Shape.Field || shape == Shape.Seal)
                        return r > .46 && r < .53 || Math.Abs(u) + Math.Abs(v) < .16 ? Gray(188) : null;
                    if (shape == Shape.Orbit && r < .28 + .06 * wave) return Gray(231);
                    return noise > .33f ? Gray(shape == Shape.Portal ? 64 : 125, 76) : null;
                case Shape.Beam:
                    double band = Math.Abs(v - wave * .12);
                    return band > .29 * (1 - u * u) ? null : Gray(band < .075 ? 255 : band < .15 ? 187 : 115);
                case Shape.Ring:
                    double border = .91 + .022 * Math.Sin(angle * 13);
                    if (r < border - .19 || r >= border) return null;
                    return Gray(r > border - .07 ? 240 : 160, (byte)(r > border - .12 ? 239 : 115));
                case Shape.Spark:
                    double spark = Math.Abs(u) * .76 + Math.Abs(v);
                    return spark > .82 ? null : Gray(spark < .28 ? 255 : spark < .54 ? 214 : 141);
                case Shape.Bloom:
                    double petal = .49 + .34 * Math.Cos(angle * 6 + age * 1.2);
                    return r > petal ? null : Gray(r < .23 ? 251 : r > petal - .10 ? 221 : 143);
                default:
                    double cloud = .86 + .07 * Math.Cos(angle * 7 + age * 6.28) - .12 * noise;
                    return r >= cloud ? null : Gray(r < .26 ? 209 : 146, (byte)(135 * (1 - r)));
            }
        });
    }

    /// <summary>绘制分色鲸体与摆动的尾鳍。</summary>
    private static void Whale(PixelSurface surface, int phase)
    {
        float tail = (float)Math.Sin(phase * Math.PI / 6) * 3;
        surface.Polygon(Gray(49), new(2, 17), new(7, 23), new(17, 26), new(28, 24), new(36, 20),
            new(41, 21 + tail), new(44, 28 + tail), new(47, 29 + tail), new(45, 22 + tail),
            new(47, 19 + tail), new(45, 16 + tail), new(40, 18 + tail), new(33, 13), new(23, 9), new(13, 8), new(5, 11));
        surface.Polygon(Gray(150), new(3, 16), new(8, 22), new(21, 25), new(30, 22), new(39, 18), new(30, 15),
            new(22, 12), new(12, 12), new(5, 13));
        surface.Polygon(Gray(231), new(4, 14), new(12, 15), new(21, 13), new(30, 15), new(24, 11), new(13, 9), new(5, 11));
        surface.Polygon(Gray(87), new(15, 15), new(23, 16), new(33, 7), new(29, 4), new(24, 5));
        surface.Fill(new PixelRect(8, 18, 2, 2), Gray(40));
    }

    /// <summary>用灰阶和色块画出脚掌、石甲和头部。</summary>
    private static void Colossus(PixelSurface surface, int phase)
    {
        float sway = (phase % 5) * .4f;
        surface.Polygon(Gray(45), new(3, 0), new(20, 0), new(24, 12), new(34, 0), new(45, 0), new(35, 17),
            new(41, 23), new(33, 26), new(28, 23), new(28, 29), new(21, 31), new(16, 28), new(15, 23),
            new(9, 24), new(5, 18), new(13, 13));
        surface.Polygon(Gray(135), new(12, 18), new(18, 24), new(28, 24), new(34, 18), new(25, 11), new(19, 12));
        surface.Polygon(Gray(191), new(9, 23), new(13, 24), new(19, 19), new(14, 16), new(7, 17));
        surface.Polygon(Gray(165), new(28, 22), new(34, 25), new(41 + sway, 22), new(40, 17), new(33, 16));
        surface.Fill(new PixelRect(19, 27, 7, 2), Gray(247));
        surface.Polygon(Gray(114), new(7, 2), new(15, 14), new(20, 11), new(17, 2));
        surface.Polygon(Gray(88), new(31, 10), new(35, 12), new(42, 1), new(35, 2));
    }

    /// <summary>像素明暗同一个色阶，材质颜色最后在实例染色。</summary>
    private static Rgba32 Gray(int value, byte alpha = 255) => new((byte)value, (byte)value, (byte)value, alpha);

    /// <summary>仅在方向存在时沿当前实际输出的朝向摆放。</summary>
    internal static Vector3 FlatDirection(Vector3 value)
    {
        var flat = new Vector3(value.X, value.Y, 0);
        return flat.LengthSquared() > .0001f ? Vector3.Normalize(flat) : Vector3.UnitX;
    }
}
#endif
