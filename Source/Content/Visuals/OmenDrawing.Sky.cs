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
            float age = sky.Phase, radius = rule.Radius;
            var center = sky.Center(age);
            if (!SpatialVisualEffects.IsRelevant(center, radius * 2, map)) continue;
            float opacity = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(age, 1 - age) * 10));
            Color ink = rule.Has(Gift.Dirty) ? new Color(1, .23f, .19f) : rule.Has(Gift.Hot) ? new Color(1, .65f, .19f) :
                rule.Draw(Figure.Cut) ? new Color(.73f, .45f, 1) : rule.Has(Gift.Insight) ? new Color(.66f, .55f, 1) :
                rule.Has(Gift.Growth) ? new Color(.47f, 1, .83f) : new Color(.49f, .77f, 1);
            Color rim = Color.Lerp(ink, Color.white, .65f);
            var apex = center + Vector2.up * (map ? 4 : 5.3f);
            low.Stamp(Shade, center, 2.5f * radius, Fade(new Color(.07f, .06f, .17f), opacity * .47f));
            for (int j = 0; j < 6; j++)
                Arc(low, center, radius, .93f, j * 1.0472f + t * .052f, .86f, map ? 5 : 12, .88f * lens, Fade(ink, opacity * .58f));
            if (rule.Draw(Figure.Fork) && !rule.Draw(Figure.Cut))
            {
                for (int j = 0; j < 9; j++)
                {
                    float u = (j * 5 % 9 - 4) * .24f;
                    var head = apex + new Vector2(u * 12 + Mathf.Sin(j + t * .51f) * 1.7f, Mathf.Sin(j * 4.1f + t * .42f) * 1.6f + 2 - u * u * 3);
                    float size = (10 - u * u * 4 + Mathf.Sin(4 * j)) * lens;
                    high.Stamp(StormBanks[j % 3], head, size, Fade(Color.white, opacity));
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
                    var edge = apex + new Vector2((u - .5f) * radius * 1.85f, wave * 1.75f + 1.6f);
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
                    if (i % 3 == 0 && !rule.Draw(Figure.Fork))
                    {
                        high.Stamp(CultivationInk.Cloud, edge - Vector2.up * .35f, 3.6f * lens, Fade(Color.black, .17f * strength));
                        high.Stamp(CultivationInk.Cloud, edge, 3.6f * lens, Fade(ink, .42f * strength));
                    }
                }
            }
            if (rule.Draw(Figure.Disk | Figure.Moon))
            {
                bool both = rule.Draw(Figure.Disk) && rule.Draw(Figure.Moon);
                float size = 5.5f * lens;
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
            if (rule.Draw(Figure.Conjunction | Figure.Ring))
            {
                float band = 6.4f * lens;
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
                Fissure(high, center, 8 * lens, t * .32f, ink, opacity);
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
                    Fissure(high, at + Vector2.up * 5, 5, t, ink, opacity, !rule.Draw(Figure.Cut));
                if (u >= 1)
                    Arc(low, at, lens * (.55f + (u - 1) * 5), .48f, t, 6.28f, 19, .55f * lens, Fade(rim, (1.55f - u) * 1.7f));
            }
            if (rule.Draw(Figure.Rain))
                for (int j = 0; j < 64; j++)
                {
                    float h = Mathf.Repeat(j * .618f - t * (.48f + .023f * (j % 7)), 1);
                    var pos = center + Orbit(j * 2.4f, radius * Mathf.Sqrt(j / 64f), .69f) + Vector2.up * (h * 9 - 2);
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
    private static void Fissure(MapSpriteEffects pen, Vector2 center, float radius, float t, Color ink, float opacity, bool arc = false)
    {
        var point = center - Vector2.up * radius;
        float phase = arc ? Mathf.Floor(t * 7) : t * .56f;
        Color edge = Color.Lerp(ink, Color.white, .62f);
        void Stroke(Vector2 a, Vector2 b, float width, Color color)
        {
            var step = b - a;
            pen.Add(Stream, (a + b) * .5f, new Vector2(step.magnitude * 1.55f, width), Fade(color, opacity),
                Quaternion.Euler(0, 0, Mathf.Atan2(step.y, step.x) * Mathf.Rad2Deg));
        }
        for (int i = 1; i <= 24; i++)
        {
            float u = i / 24f;
            float pulse = Mathf.Sin(u * Mathf.PI);
            float kink = (.115f * Mathf.Sin(i * .66f + phase) + .048f * Mathf.Sin(i * 4.62f + phase)) * pulse;
            var next = center + new Vector2(radius * kink, radius * (2 * u - 1));
            float w = radius * (arc ? .037f : .017f + .22f * pulse * pulse);
            Stroke(point, next, w + radius * .18f, ink * .84f);
            Stroke(point, next, w + radius * .09f, edge);
            Stroke(point, next, w, arc ? Color.white : new Color(.12f, .045f, .24f));
            if (i % 4 == 0)
            {
                var b = point;
                for (int j = 0; j < 5; j++)
                {
                    var a = b + new Vector2((i % 8 == 0 ? 1 : -1) * radius * .065f, radius * (.058f * Mathf.Sin(j * 4 + i) - .036f));
                    Stroke(b, a, radius * (.05f - .009f * j), j == 0 ? Color.white : ink);
                    b = a;
                }
            }
            if (i % 3 == 0) pen.Stamp(Star, next + Vector2.right * w * .42f, .09f * radius, Fade(Color.white, opacity));
            point = next;
        }
    }
}
