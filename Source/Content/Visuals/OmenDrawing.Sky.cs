using Cultiway.Core.Visuals;
using Cultiway.Content.Visuals.Nature;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.CultivationInk;
using static Cultiway.Content.OpportunityWorld;

namespace Cultiway.Content.Visuals;

/// <summary>天象上层的天体、风带、放电和下层的真实落点共用一个行进相位。</summary>
internal static partial class OmenDrawing
{
    private static readonly PixelImage[] StormBanks = { CloudBank(0), CloudBank(7), CloudBank(23) };
    /// <summary>多层云腹、暗槽与光沿。云团形状只在建立共享画稿时计算。</summary>
    private static PixelImage CloudBank(int seed)
    {
        var cloud = new PixelSurface(96, 48);
        cloud.Shade(new PixelRect(0, 0, 96, 48), (x, y) =>
        {
            float u = (x - 47.5f) / 47, v = (y - 20f) / 22;
            float noise = Mathf.PerlinNoise(seed + x * .065f, y * .081f);
            float detail = Mathf.PerlinNoise(x * .19f, seed + y * .18f);
            float d = 1 - u * u - v * v + (noise - .55f) * .75f + (detail - .5f) * .23f;
            if (d < 0 || Mathf.Abs(u) > .985f || y == 0) return null;
            float light = .5f * v + noise * .68f + detail * .29f + .18f * Mathf.Sin(v * 12 + noise * 6);
            if (d < .095f && v > 0) return new Rgba32(199, 217, 255, 196);
            if (light > 1.02f) return new Rgba32(136, 162, 215, 210);
            if (light > .78f) return new Rgba32(84, 104, 165, 216);
            if (light > .56f) return new Rgba32(57, 67, 121, 220);
            return light > .28f ? new Rgba32(36, 41, 78, 222) : new Rgba32(24, 25, 53, 213);
        });
        return cloud.Capture();
    }

    /// <summary>由密到疏的光幕。局部画稿沿带宽拼接，避免远景只剩一排等长光针。</summary>
    private static readonly PixelImage Curtain = LightSheet();
    private static PixelImage LightSheet()
    {
        var sheet = new PixelSurface(48, 32);
        sheet.Shade(new PixelRect(0, 0, 48, 32), (x, y) =>
        {
            float u = x / 47f, v = y / 31f;
            float wave = .15f + .07f * Mathf.Sin(u * 6.28f);
            float depth = v - wave;
            if (depth < 0) return null;
            float grain = Mathf.PerlinNoise(u * 9, 1.6f);
            float edge = Mathf.Sin(u * Mathf.PI);
            float a = edge * Mathf.Pow(Mathf.Max(0, 1 - depth * 1.25f), 2) * (.56f + grain);
            if (depth < .04f) return new Rgba32(229, 255, 255, (byte)(213 * edge));
            return new Rgba32(168, 255, 223, (byte)(Mathf.Clamp01(a) * 174));
        });
        return sheet.Capture();
    }

    private static readonly PixelImage Sun = Sphere(false), Luna = Sphere(true), Shade = SoftDisc();

    /// <summary>阴影半径有八级像素渐隐。边缘保留通透度以免遮蔽主图人物。</summary>
    private static PixelImage SoftDisc()
    {
        var image = new PixelSurface(64, 64);
        image.Shade(new PixelRect(0, 0, 64, 64), (x, y) =>
        {
            float dx = x - 31.5f, dy = y - 31.5f;
            float fall = Mathf.Clamp01(1 - (dx * dx + dy * dy) / 1024);
            if (fall <= 0) return null;
            return new Rgba32(255, 255, 255, (byte)(Mathf.RoundToInt(fall * fall * 15) * 17));
        });
        return image.Capture();
    }

    /// <summary>日轮灼斑与月海按同一个球面取光。离散色阶保留像素轮廓。</summary>
    private static PixelImage Sphere(bool lunar)
    {
        var image = new PixelSurface(48, 48);
        image.Shade(new PixelRect(0, 0, 48, 48), (x, y) =>
        {
            float a = x - 23.5f, b = y - 23.5f, r = Mathf.Sqrt(a * a + b * b);
            if (r > 23.5f) return null;
            if (r > 22.3f) return new Rgba32(255, 255, 241);
            float noise = Mathf.PerlinNoise(x * .115f, y * .115f) + .34f * Mathf.PerlinNoise(y * .34f, x * .24f);
            if (!lunar)
            {
                float heat = noise - r * .012f + .09f * Mathf.Cos(y * .9f);
                return heat > .57f ? new Rgba32(255, 255, 207) : heat > .36f ? new Rgba32(255, 221, 121) :
                    heat > .18f ? new Rgba32(255, 162, 61) : new Rgba32(237, 92, 46);
            }
            float level = noise + .016f * (b - a) - r * .009f;
            return level > .7f ? new Rgba32(255, 252, 225) : level > .41f ? new Rgba32(213, 237, 242) :
                level > .16f ? new Rgba32(148, 186, 220) : new Rgba32(88, 119, 157);
        });
        return image.Capture();
    }

    private static void Atmosphere(MapSpriteEffects low, MapSpriteEffects high, OpportunityWorld world, float t, bool map)
    {
        float lens = map ? Mathf.Clamp(World.world.camera.orthographicSize / 38, 1, 5) : 1;
        UnstableWorlds(low, high, world, t, lens, map);
        foreach (var sky in world.Skies)
        {
            var rule = sky.Rule;
            float age = sky.Phase, radius = sky.Radius;
            var center = sky.Center(age);
            if (!sky.Global && !SpatialVisualEffects.IsRelevant(center, radius * 2, map)) continue;
            float opacity = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(age, 1 - age) * 10));
            Color ink = rule.Has(Gift.Dirty) ? new Color(1, .23f, .19f) : rule.Has(Gift.Hot) ? new Color(1, .65f, .19f) :
                rule.Draw(Figure.Cut) ? new Color(.73f, .45f, 1) : rule.Has(Gift.Insight) ? new Color(.66f, .55f, 1) :
                rule.Has(Gift.Growth) ? new Color(.47f, 1, .83f) : new Color(.49f, .77f, 1);
            Color rim = Color.Lerp(ink, Color.white, .65f);
            var apex = center + Vector2.up * (map ? 4 : 5.3f);
            var tilt = Quaternion.Euler(0, 0, sky.Angle * Mathf.Rad2Deg + 90);
            bool occult = rule.Draw(Figure.Disk) && rule.Draw(Figure.Cut);
            float peak = Mathf.Sin(age * Mathf.PI);
            var dusk = occult ? new Color(.025f, .04f, .12f) :
                rule.Has(Gift.Hot) ? new Color(1, .59f, .18f) :
                rule.Has(Gift.Dirty) ? new Color(.65f, .045f, .1f) : new Color(.075f, .09f, .23f);
            if (sky.Global)
            {
                var size = new Vector2(MapBox.width, MapBox.height);
                low.Add(Shade, size * .5f, size * 3, Fade(dusk, opacity * peak * (occult ? .72f : .38f)), Quaternion.identity);
            }
            low.Add(Shade, center, new Vector2(2.25f, 2.25f * sky.Depth) * radius, Fade(dusk, opacity * (occult ? .87f : .53f)), tilt);
            // 风带横切前进方向，近处留出空隙看人和地面。远处交叠的阴面勾出云锋。
            if (sky.Band && !rule.Has(Gift.Opening))
            {
                for (int j = 0; j < (rule.Has(Gift.Insight) ? 96 : 28); j++)
                {
                    float x = (j + .5f) / (rule.Has(Gift.Insight) ? 48 : 14) - 1;
                    float y = .42f * Mathf.Sin(x * 6 + t * .18f) + .19f * Mathf.Sin(x * 12f + t * .23f);
                    var p = sky.At(age, x, y);
                    float intensity = opacity * sky.Strength(age, p);
                    float width = Mathf.Clamp(radius * .38f, 6, 35) * (1 + .17f * Mathf.Sin(j * 7.41f));
                    low.Stamp(Shade, p, width * 2, Fade(rule.Has(Gift.Insight) ? ink : dusk,
                        (rule.Has(Gift.Insight) ? .038f : .24f) * intensity));
                    if (rule.Has(Gift.Insight))
                    {
                        float ripple = Mathf.Sin(7 * x - t * .35f);
                        float crest = Mathf.Sin(19 * x + t * .21f);
                        float h = (7 + 2 * ripple + 1.4f * crest) * Mathf.Sqrt(lens);
                        var aurora = rule.Draw(Figure.Conjunction) ? new Color(.15f, 1, .74f) : new Color(.91f, .63f, 1);
                        var hue = Color.Lerp(ink, aurora, .5f + .46f * ripple);
                        var foot = p + Vector2.up * (2 + 1.35f * crest);
                        high.Add(Curtain, foot + Vector2.up * h * .25f, new Vector2(radius * .095f, h * 1.65f),
                            Fade(hue, .66f * intensity), Quaternion.Euler(0, 0, ripple * 14));
                        high.Stamp(Stream, foot + Vector2.up * h * .32f, h, Fade(hue, intensity * (.21f + .16f * crest)), 77 + ripple * 8);
                        if (j % 3 == 1) high.Stamp(Star, foot, .68f * lens, Fade(rim, intensity));
                    }
                    if (rule.Draw(Figure.Fork | Figure.Rain))
                    {
                        high.Stamp(StormBanks[j % 3], p + Vector2.up * 4, width,
                            Fade(rule.Draw(Figure.Fork) ? Color.white : rim, intensity * (rule.Draw(Figure.Fork) ? (map ? .65f : .34f) : .28f)));
                        if (rule.Draw(Figure.Fork) && j % 4 == 1)
                        {
                            float flash = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 2.8f + j * 5)), 14);
                            if (flash > .15f) Fissure(high, p + Vector2.up * 4, width * .38f, t, ink, flash * intensity, true, sky.Cross);
                        }
                    }
                }
            }
            if (rule.Draw(Figure.Disk | Figure.Moon))
            {
                // 同一日月相位控制地表明暗和投在地面的冷暖光。
                var light = rule.Has(Gift.Dirty) ? ink : Gold;
                for (int j = 0; j < 12; j++)
                {
                    float u = (j - 5.5f) / 6;
                    var p = center + Vector2.right * (radius * .85f * u) + Vector2.up * Mathf.Sin(2 * u + t * .17f) * radius * .22f;
                    low.Add(Shade, p, new Vector2(.61f, 1.9f) * radius, Fade(light, opacity * .13f * (1 - Mathf.Abs(u)) * (occult ? 1 - peak : 1)),
                        Quaternion.Euler(0, 0, 18 + u * 14));
                }
            }
            if (rule.Draw(Figure.Fork) && !rule.Draw(Figure.Cut))
            {
                for (int j = 0; j < 9; j++)
                {
                    float u = (j * 5 % 9 - 4) * .24f;
                    var head = apex + new Vector2(u * 12 + Mathf.Sin(j + t * .51f) * 1.7f, Mathf.Sin(j * 4.1f + t * .42f) * 1.6f + 2 - u * u * 3);
                    float size = (9 - u * u * 4 + Mathf.Sin(4 * j)) * lens;
                    high.Stamp(StormBanks[j % 3], head, size, Fade(Color.white, opacity * .87f));
                    if (j % 2 == 0) high.Stamp(Shade, head - Vector2.up * .54f, size * .72f,
                        Fade(rim, opacity * (.08f + .52f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(3 * t + j)), 8))));
                }
            }
            if (rule.Draw(Figure.Veil | Figure.Rain))
            {
                for (int i = 0; i < 48; i++)
                {
                    float u = i / 47f, v = u * 9 + t * .57f;
                    float wave = Mathf.Sin(v) + .55f * Mathf.Sin(2.2f * v);
                    var edge = sky.At(age, (u - .5f) * 1.85f, .2f * Mathf.Sin(9 * u + t * .22f)) + Vector2.up * (wave * 1.75f + 6.8f);
                    float strength = opacity * Mathf.Sin(u * Mathf.PI);
                    if (rule.Draw(Figure.Veil) && !rule.Draw(Figure.Moon | Figure.Fork))
                    {
                        var length = 3 + wave * .7f;
                        var color = Color.Lerp(ink, new Color(.21f, 1, .83f), .5f + .5f * Mathf.Sin(v));
                        high.Add(Stream, edge + Vector2.up * length * .5f, new Vector2(length * 2, .93f * lens),
                            Fade(color, .36f * strength), Quaternion.Euler(0, 0, 78 + wave * 6));
                        high.Stamp(Star, edge, lens * .52f, Fade(rim, .87f * strength));
                    }
                    if (rule.Draw(Figure.Conjunction | Figure.Veil) && rule.Has(Gift.Insight))
                    {
                        var trail = edge - Vector2.up * (1.1f + .59f * Mathf.Sin(u * 15 + t));
                        high.Stamp(Stream, trail, lens * 1.7f, Fade(rim, strength * .59f), wave * 15);
                        high.Stamp(Star, trail - Vector2.up * Mathf.Repeat(i * 7.37f - t, 7), .4f * lens, Fade(Gold, strength));
                    }
                    if (i % 3 == 0 && !rule.Draw(Figure.Fork) && !sky.Band)
                    {
                        high.Stamp(CultivationInk.Cloud, edge - Vector2.up * .35f, 3.6f * lens, Fade(Color.black, .17f * strength));
                        high.Stamp(CultivationInk.Cloud, edge, 3.6f * lens, Fade(ink, .42f * strength));
                    }
                }
            }
            if (rule.Draw(Figure.Disk | Figure.Moon))
            {
                bool both = rule.Draw(Figure.Disk) && rule.Draw(Figure.Moon);
                float size = (map ? Mathf.Max(6.5f * lens, radius * .19f) : 7.8f);
                var shift = both ? Vector2.right * (rule.Draw(Figure.Cut) ? (age - .5f) * size * 2.7f : .65f * size) : Vector2.zero;
                var day = apex - (rule.Draw(Figure.Cut) ? Vector2.zero : shift);
                if (rule.Draw(Figure.Disk))
                {
                    high.Stamp(Shade, day, size * 2.7f, Fade(Gold, .75f * opacity));
                    for (int j = 0; j < 24; j++)
                    {
                        float angle = t * .14f + j * .2618f;
                        high.Stamp(Stream, day + Orbit(angle, size * .61f, 1), size * (.25f + .14f * Mathf.Sin(t + j * 2)),
                            Fade(Gold, .82f * opacity), angle * Mathf.Rad2Deg);
                    }
                    high.Stamp(Sun, day, size, Fade(Color.white, .97f * opacity));
                }
                if (rule.Draw(Figure.Moon))
                {
                    Color stone = rule.Draw(Figure.Cut) ? new Color(.09f, .07f, .17f) : rule.Has(Gift.Dirty) ? ink : Color.white;
                    high.Stamp(Shade, apex + shift, size * 2.4f, Fade(ink, .56f * opacity));
                    high.Stamp(Luna, apex + shift, size, Fade(stone, opacity));
                }
            }
            if (rule.Draw(Figure.Conjunction))
            {
                float band = Mathf.Max(7.4f * lens, radius * (map ? .37f : .19f));
                for (int j = 0; j < 5; j++)
                {
                    float a = j * 1.256637f + t * .14f;
                    Arc(high, apex, band, .48f, a, .96f, 13, .68f * lens, Fade(rim, .73f * opacity));
                    if (!rule.Draw(Figure.Conjunction)) continue;
                    var at = apex + Orbit(a, band, .48f);
                    var h = ElementColor(j);
                    high.Stamp(Shade, at, 5 * lens, Fade(h, .85f * opacity));
                    high.Stamp(Luna, at, 1.65f * lens, Fade(h, opacity));
                    high.Stamp(Star, at + Vector2.up * .65f * lens, .67f * lens, Fade(Color.white, opacity));
                }
            }
            if (rule.Draw(Figure.Cut) && !rule.Draw(Figure.Disk))
                Fissure(high, center, radius * (.36f + .49f * peak), t * .32f, ink, opacity, false, sky.Cross);
            for (int j = 0; j < sky.Count; j++)
            {
                float u = age * sky.Count - j + .5f;
                if (u < 0 || u > 1.55f) continue;
                Vector2 at = sky.Point(j);
                if (u < 1)
                {
                    float height = 1 - u;
                    low.Stamp(Shade, at, (2.6f - u) * lens, Fade(Color.black, .62f * opacity));
                    if (rule.Draw(Figure.Rain))
                    {
                        var dir = new Vector2(rule.Has(Gift.Impact) ? -8 : -2, 12);
                        var pos = at + dir * height;
                        var axis = dir.normalized;
                        for (int k = 0; k < 10; k++) high.Stamp(Stream, pos + axis * k * .53f * lens, lens * (1.4f - k * .11f),
                            Fade(ink, (1 - k * .1f) * opacity), Mathf.Atan2(-axis.y, -axis.x) * Mathf.Rad2Deg);
                        high.Stamp(rule.Has(Gift.Impact) ? Sun : Star, pos, lens * 1.15f, Fade(Color.white, opacity));
                    }
                }
                if (rule.Draw(Figure.Fork) && u > .63f && u < 1.32f)
                {
                    float spark = Mathf.Clamp01(1 - Mathf.Abs(1 - u) * 3.1f);
                    float height = rule.Draw(Figure.Cut) ? 5 : 8 * Mathf.Sqrt(lens);
                    low.Stamp(Shade, at, 19 * lens, Fade(rim, spark * .85f * opacity));
                    Fissure(high, at + Vector2.up * height, height, t, ink, opacity * (.27f + .73f * spark), !rule.Draw(Figure.Cut));
                }
                if (u >= 1)
                    Arc(low, at, lens * (.55f + (u - 1) * 5), .48f, t, 6.28f, 19, .55f * lens, Fade(rim, (1.55f - u) * 1.7f));
            }
            if (rule.Draw(Figure.Rain))
                for (int j = 0; j < 64; j++)
                {
                    float h = Mathf.Repeat(j * .618f - t * (.48f + .023f * (j % 7)), 1);
                    var spread = Orbit(j * 2.4f, Mathf.Sqrt(j / 64f), 1);
                    var pos = sky.At(age, spread.x, spread.y) + Vector2.up * (h * 9 - 2);
                    if (rule.Draw(Figure.Streak))
                    {
                        if (j % 4 != 0) continue;
                        pos += new Vector2(-9, 6) * h;
                        high.Add(Stream, pos + new Vector2(-1.6f, 2.2f), new Vector2(7, .62f) * lens, Fade(ink, h * opacity), Quaternion.Euler(0, 0, -54));
                        high.Stamp(Shade, pos, lens * 3.6f, Fade(Gold, opacity * .7f));
                        high.Stamp(Star, pos, lens * .96f, Fade(Color.white, opacity));
                        continue;
                    }
                    if (rule.Draw(Figure.Moon))
                    {
                        high.Stamp(Shade, pos, lens * 2, Fade(Gold, .52f * opacity));
                        high.Stamp(Element(2), pos, lens * .48f, Fade(Gold, opacity));
                    }
                    high.Stamp(Stream, pos, (.55f + .22f * (j % 4)) * lens, Fade(rim, .81f * opacity * Mathf.Sin(h * Mathf.PI)), -80);
                }
        }
        foreach (var lot in world.Finds)
        {
            if (lot.Left == 0 || map && !lot.Ripe) continue;
            Vector2 ground = new(lot.Ground.x + .5f, lot.Ground.y + .5f);
            if (!SpatialVisualEffects.IsRelevant(ground, 7, map)) continue;
            float level = Mathf.Clamp01(lot.Stored / lot.Need);
            var tone = ElementColor(lot.Element);
            if (!map)
            {
                if (lot.Ripe && lot.Kind is Prize.Flame or Prize.Spring or Prize.Dew)
                {
                    for (int j = 0; j < 9; j++)
                    {
                        float up = Mathf.Repeat(t * .68f + j * .618f, 1);
                        var dot = ground + Orbit(j * 2.4f + t, .88f * (1 - up), .35f) + Vector2.up * up * 3.6f;
                        var energy = lot.Kind == Prize.Flame ? new Color(1, .42f, .1f) : new Color(.49f, .9f, 1);
                        high.Stamp(Shade, dot, 2.3f, Fade(energy, .43f * (1 - up)));
                        high.Stamp(Element(lot.Kind == Prize.Flame ? 3 : 2), dot, .7f * (1 - up), Fade(energy, .93f));
                    }
                }
                var sprite = NaturalPictures.HarvestSite(lot.Form, !lot.Ripe, level);
                if (sprite != null) high.Add(sprite, ground, (1.2f + 1.3f * level) / Mathf.Max(.01f, sprite.bounds.size.y), Color.white);
            }
            if (!lot.Ripe) continue;
            Arc(low, ground, 1.6f * lens, .5f, t, 5.6f, 17, .46f * lens, tone);
            high.Stamp(Star, ground + Vector2.up * (2 + .28f * Mathf.Sin(t * 2)), lens * 1.45f, Gold);
        }
    }

    /// <summary>门基和内层使用同一生命状态。中心的裂口只在退场期出现。</summary>
    private static void UnstableWorlds(MapSpriteEffects low, MapSpriteEffects high, OpportunityWorld world, float t, float scale, bool map)
    {
        var manager = ModClass.I.SubWorldManager;
        foreach (var room in manager.Worlds)
        {
            if (!world.Lifetimes.TryGetValue(room.InstanceId, out var life) || life.Stage == 0) continue;
            bool inside = manager.FocusedInstanceId == room.InstanceId;
            if (!inside && room.Layer?.Parent > 0) continue;
            Vector2 center = inside ? manager.WorldBounds(room.InstanceId).center : new Vector2(room.Anchor.X + .5f, room.Anchor.Y + .5f);
            if (!SpatialVisualEffects.IsRelevant(center, inside ? room.MapData.Width : 14, map)) continue;
            float extent = inside ? room.MapData.Width * .42f : 6 * scale;
            float loss = (float)(1 - life.Health);
            var edge = Color.Lerp(new Color(1, .75f, .33f), new Color(.83f, .22f, .67f), loss);
            int count = inside ? 12 : 5;
            for (int j = 0; j < count; j++)
            {
                float angle = j * (Mathf.PI * 2 / count) + t * .05f;
                var p = center + Orbit(angle, extent, inside ? .96f : .57f);
                if (life.Stage >= 2) Fissure(low, p, extent * .16f, t * .16f + j, edge, loss);
                float u = Mathf.Repeat(t * .29f + j * .712f, 1);
                high.Stamp(Element(7), Vector2.Lerp(p, center, u), scale * (1 - u) * 1.2f, Fade(edge, Mathf.Sin(u * Mathf.PI)), t * 57 + j * 30);
                Arc(low, center, extent * .78f, .71f, angle, .37f, 9, .76f * scale, edge);
            }
            if (life.Sealed) Fissure(high, center, Mathf.Min(extent * .62f, 6) * scale, t * .25f, edge, 1);
        }
    }

    /// <summary>弯折路径沿局部切线画边，宽度独立于段长，细枝向两端收束。</summary>
    private static void Fissure(MapSpriteEffects pen, Vector2 center, float radius, float t, Color ink, float opacity, bool arc = false, Vector2 axis = default)
    {
        if (axis.sqrMagnitude < .1f) axis = Vector2.up;
        Vector2 across = new(axis.y, -axis.x);
        var point = center - axis * radius;
        float phase = arc ? Mathf.Floor(t * 7) : t * .56f;
        Color edge = Color.Lerp(ink, Color.white, .62f);
        void Stroke(Vector2 a, Vector2 b, float width, Color color)
        {
            var step = b - a;
            pen.Add(Stream, (a + b) * .5f, new Vector2(step.magnitude * 1.55f, width), Fade(color, opacity),
                Quaternion.Euler(0, 0, Mathf.Atan2(step.y, step.x) * Mathf.Rad2Deg));
        }
        int steps = arc ? 24 : Mathf.Clamp(Mathf.CeilToInt(radius * 1.65f), 24, 144);
        float thickness = Mathf.Min(radius, 14f);
        for (int i = 1; i <= steps; i++)
        {
            float u = i / (float)steps;
            float pulse = Mathf.Sin(u * Mathf.PI);
            float kink = (.094f * Mathf.Sin(u * 15.84f + phase) + .024f * Mathf.Sin(u * 54 + phase * 1.3f) +
                .018f * Mathf.Sin(i * 4.62f + phase)) * pulse;
            var next = center + across * (radius * kink) + axis * (radius * (2 * u - 1));
            float w = thickness * (arc ? .037f : .012f + .134f * pulse * pulse);
            Stroke(point, next, w + thickness * .117f, ink * .84f);
            Stroke(point, next, w + thickness * .052f, edge);
            Stroke(point, next, w, arc ? Color.white : new Color(.12f, .045f, .24f));
            if (i % (steps / 6) == 0)
            {
                var b = point;
                for (int j = 0; j < 5; j++)
                {
                    var a = b + across * ((i % 8 == 0 ? 1 : -1) * radius * .065f) + axis * (radius * (.058f * Mathf.Sin(j * 4 + i) - .036f));
                    Stroke(b, a, thickness * (.05f - .009f * j), j == 0 ? Color.white : ink);
                    b = a;
                }
            }
            if (i % 3 == 0) pen.Stamp(Star, next + across * w * .42f, .063f * thickness, Fade(Color.white, opacity * pulse));
            point = next;
        }
    }
}
