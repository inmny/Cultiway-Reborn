using Cultiway.Core.Visuals;
using Cultiway.Content.Visuals.Nature;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.CultivationInk;
using static Cultiway.Content.OpportunityWorld;

namespace Cultiway.Content.Visuals;

/// <summary>天空用的共享像素图和地上机缘标记。</summary>
internal static partial class OmenDrawing
{
    /// <summary>熔壳由亮边、裂纹和冷却岩片构成，与火尾独立转动。</summary>
    private static readonly PixelImage Cinder = EmberCore();

    private static PixelImage EmberCore()
    {
        var body = new PixelSurface(32, 32);
        body.Shade(new PixelRect(0, 0, 32, 32), (x, y) =>
        {
            float grain = Mathf.PerlinNoise(x * .21f, y * .21f);
            float r = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) + (grain - .5f) * 4;
            if (r > 15) return null;
            if (r > 13) return new Rgba32(244, 92, 23, 208);
            if (r > 11 || Mathf.Abs(grain - .5f) < .039f) return new Rgba32(255, 244, 173);
            if (r > 9 || grain > .61f) return new Rgba32(255, 155, 44);
            if (grain > .5f) return new Rgba32(162, 62, 31);
            return grain > .36f ? new Rgba32(99, 49, 43) : new Rgba32(62, 36, 43);
        });
        return body.Capture();
    }

    private static readonly PixelImage[] StormBanks = { CloudBank(0), CloudBank(7), CloudBank(23) };
    /// <summary>把有前后遮挡的云瓣压成顶视像素图。每瓣保留背阴轮廓、云顶和受光的薄边。</summary>
    private static PixelImage CloudBank(int seed)
    {
        var cloud = new PixelSurface(112, 80);
        cloud.Shade(new PixelRect(0, 0, 112, 80), (x, y) =>
        {
            float height = -2f;
            float light = 0;
            float rough = Mathf.PerlinNoise(x * .084f + seed, y * .087f) - .5f;
            float grain = Mathf.PerlinNoise(x * .25f, y * .28f + seed) - .5f;
            // 以云瓣共同的最高表面决定明暗。交叠处只留一段受光缘，不勾完整圆圈。
            for (int i = 0; i < 24; i++)
            {
                float f = Mathf.Sqrt(1 - i / 24f);
                float radius = 9 + (1 - f) * 14 + PixelMotion.Noise(seed, i) * 6;
                float angle = i * 2.4f + seed;
                float u = (x - 55 - Mathf.Cos(angle) * f * 34) / (radius * 1.28f);
                float v = (y - 39 - Mathf.Sin(angle) * f * 22) / radius;
                float d = 1 - u * u - v * v + rough * .85f + grain * .27f - .27f * f;
                if (d <= height) continue;
                height = d;
                light = .31f * (v - u) + .51f * d + .49f * rough + .17f * grain;
            }
            if (height < 0) return null;
            float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(x, 111 - x), Mathf.Min(y, 79 - y)) * .16f);
            byte a = (byte)(edge * (118 + Mathf.Clamp01(height * 1.4f) * 84));
            if (height < .17f && light > .37f) return new Rgba32(196, 213, 236, a);
            if (light > .78f) return new Rgba32(148, 164, 195, a);
            if (light > .58f) return new Rgba32(100, 121, 161, a);
            if (light > .39f) return new Rgba32(72, 88, 127, a);
            if (light > .19f) return new Rgba32(42, 55, 89, a);
            return new Rgba32(22, 31, 61, a);
        });
        return cloud.Capture();
    }

    /// <summary>折叠的单束光丝从亮脊上方逐渐褪去，上下边界不留整块矩形。</summary>
    private static readonly PixelImage Curtain = LightSheet();
    private static PixelImage LightSheet()
    {
        var sheet = new PixelSurface(12, 64);
        sheet.Shade(new PixelRect(0, 0, 12, 64), (x, y) =>
        {
            float f = y / 63f;
            float a = Mathf.Sin(x / 11f * Mathf.PI) * Mathf.Pow(1 - f, 2.2f);
            return new Rgba32(219, 255, 251, (byte)(Mathf.Clamp01(a) * 243));
        });
        return sheet.Capture();
    }

    private static readonly PixelImage Shade = SoftDisc();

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

    private static void Landmarks(MapSpriteEffects low, MapSpriteEffects high, OpportunityWorld world, float t, bool map)
    {
        float lens = map ? Mathf.Clamp(World.world.camera.orthographicSize / 38, 1, 5) : 1;
        UnstableWorlds(low, high, world, t, lens, map);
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
