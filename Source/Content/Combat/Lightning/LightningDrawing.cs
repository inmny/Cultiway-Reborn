using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.Lightning;

/// <summary>一处落点的地面受光和空中主闪分别提交到原版画层。</summary>
internal sealed class LightningDrawing : IDisposable
{
    private const float Density = 12f;
    private readonly PixelWorldCanvas ground, air;
    private readonly Vector2 centre;
    private readonly Vector2 anchor;
    private readonly float height;
    private readonly int width, rows;
    /// <summary>竖向电柱各截面的中心、左右宽度和可直接填充的外形。</summary>
    private readonly Vector2[] joints = new Vector2[13];
    private readonly Vector2[] widths = new Vector2[13];
    private readonly Vector2[] ribbon = new Vector2[26];
    private static Sprite icon;

    internal static Sprite Icon => icon ??= CreateIcon();

    internal LightningDrawing(Transform parent, Vector2 centre, float height, float radius, bool water)
    {
        this.centre = centre;
        this.height = height;
        float reach = water ? LightningWater.Steps + 1.5f : Max(3.7f, radius + .6f);
        float sky = Max(reach, height * .83f + 1f);
        anchor = centre + Vector2.up * ((sky - reach) * .5f);
        width = CeilToInt(reach * 2f * Density);
        rows = CeilToInt((reach + sky) * Density);
        ground = new PixelWorldCanvas(parent, "落雷 · 地表", RenderSortingLayerNames.Objects_4, -108, width, rows, Density);
        air = new PixelWorldCanvas(parent, "落雷 · 放电", RenderSortingLayerNames.EffectsTop_5, 1, width, rows, Density);
        ground.Place(anchor, false);
        air.Place(anchor, false);
    }

    /// <summary>根据真实阶段画预告、一次接触或余电。每个落点都有自己的时钟。</summary>
    internal void Draw(LightningPoint point, float time, float radius, float interruptedAt, bool finalWave)
    {
        ground.Clear();
        air.Clear();
        Vector2 foot = Pixel(centre);
        float age = time - point.Flashed;
        if (point.Flashed < 0f)
        {
            float strength = interruptedAt >= 0f ? 1f - Clamp01((time - interruptedAt) / .17f) : 1f;
            float progress = Clamp01(1f - (point.At - time) / .45f);
            Warning(foot, radius * Density, progress, strength, point.Seed);
            WaterLight(point.Water, time, strength * .78f, false);
        }
        else
        {
            if (age < .28f && (point.GroundFraction > 0f || point.Shields.Count > 0))
            {
                Vector3 end = point.GroundFraction > 0f ? (Vector3)centre : point.Shields[point.Shields.Count - 1];
                DrawChannel(Air(end), (height - end.z) * Density * .83f, radius, age, point.Seed, finalWave);
                foreach (Vector3 shield in point.Shields) ShieldLight(Air(shield), age, point.Seed);
            }

            if (point.GroundFraction > 0f)
            {
                float impact = Sqrt(point.GroundFraction);
                if (age < .38f) GroundContact(foot, radius * Density, age, impact, point.Seed);
                if (point.Water?.Advancing == true) WaterLight(point.Water, age, impact, true);
                foreach (Vector2 location in point.DamagedBuildings)
                    BrokenEdge(Pixel(location), age, point.Seed);
            }
        }

        ground.Publish();
        air.Publish();
    }

    /// <summary>稳定的可躲避边界，收向中心的冷亮碎片预示何时接通。</summary>
    private void Warning(Vector2 at, float span, float charge, float strength, int seed)
    {
        WarningSurface(at, span, Lerp(.37f, .50f, charge) * strength, seed);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 2.3999f + Noise(seed, i) * .4f;
            float reach = span * Lerp(.75f + Noise(seed, i + 14) * .15f, .14f, charge);
            Vector2 p = at + new Vector2(Cos(angle), Sin(angle)) * reach;
            ground.Box(p.x, p.y, i % 2 == 0 ? 3f : 2f, 1f, "#9dc8f0", strength * Lerp(.22f, .75f, charge));
        }

        float seedLight = InverseLerp(.77f, 1f, charge);
        ground.Disc(at, 2f + seedLight * 2f, 1.5f, "#dceefe", seedLight * strength * .59f);
    }

    /// <summary>接通时先填满不对称的电柱，亮芯退去后只留撕开的薄边。</summary>
    private void DrawChannel(Vector2 end, float length, float radius, float age, int seed, bool finalWave)
    {
        if (age >= .23f || length <= .5f) return;
        float peak = 1f - Smooth(.04f, .098f, age);
        float body = 1f - Smooth(.045f, .17f, age);
        float fringe = 1f - Smooth(.09f, .23f, age);
        float retreat = 1f - .48f * Smooth(.10f, .22f, age);
        float size = Sqrt(radius / 2f) * (finalWave ? 1.22f : 1f);
        for (int i = 0; i < joints.Length; i++)
        {
            float t = i / (float)(joints.Length - 1);
            float bend = i == 0 || i == joints.Length - 1 ? 0f
                : (Noise(seed, i / 2 + 7) - .5f) * 31f + (Noise(seed, i + 61) - .5f) * 18f;
            float squash = Lerp(.33f, 1f, Smooth(0f, .18f, t));
            joints[i] = end + new Vector2(bend * squash * size, -length * t * retreat);
            float opening = Lerp(.65f, 1f, body);
            float waist = Lerp(4.4f, 11.8f, Noise(seed, i + 13)) * size * opening * squash;
            float swell = 3.4f * Sin(PI * Clamp01(t + .09f)) * body * size;
            widths[i] = new Vector2(waist + swell, waist * Lerp(.48f, 1.51f, Noise(seed, i + 37)));
        }

        FillChannel(1.38f, -.12f, "#4643af", fringe * .39f);
        FillChannel(1f, 0f, "#7568de", fringe * .70f);
        FillChannel(.71f, -.10f, "#9eb8ff", body * .90f);
        FillChannel(.46f, .16f, "#d7e9ff", peak * .97f);
        FillChannel(.19f, .20f, "#fbfdff", peak);
        if (fringe <= .01f) return;

        // 只从三个转折翻出薄片，留下大块高对比主体。
        for (int i = 2; i <= 9; i += 3)
        {
            Vector2 root = joints[i];
            float side = Noise(seed, i + 22) < .5f ? -1f : 1f;
            float reach = Lerp(15f, 33f, Noise(seed, i + 47)) * size;
            Vector2 shoulder = root + new Vector2(side * reach * .56f, -length * .047f);
            Vector2 tip = shoulder + new Vector2(side * reach * .44f, length * .08f);
            air.Poly("#7668d7", fringe * .78f, root + new Vector2(0f, -5f), shoulder + new Vector2(0f, -2f),
                tip, shoulder + new Vector2(0f, 2f), root + new Vector2(0f, 5f));
            air.Poly("#c5d8ff", body * .84f, root + new Vector2(0f, -2f), shoulder, tip,
                shoulder + new Vector2(0f, 1.5f), root + new Vector2(0f, 2.5f));

            Vector2 split = shoulder + new Vector2(side * reach * .36f, -length * .035f);
            air.Poly("#9885e8", fringe * .68f, shoulder - new Vector2(0f, 1.5f), split, shoulder + new Vector2(2f * side, 2f));
        }
    }

    /// <summary>逐截面填满一层电光，保留偏向一侧的亮面与错开的边缘。</summary>
    private void FillChannel(float spread, float bias, string color, float opacity)
    {
        if (opacity <= .01f) return;
        for (int i = 0; i < joints.Length; i++)
        {
            Vector2 width = widths[i];
            Vector2 joint = joints[i] + Vector2.right * (width.x + width.y) * bias;
            ribbon[i] = joint - Vector2.right * width.x * spread;
            ribbon[ribbon.Length - 1 - i] = joint + Vector2.right * width.y * spread;
        }

        air.Poly(color, opacity, ribbon);
    }

    /// <summary>接地同一拍照遍真实半径，亮面随即拉到边缘并断成低伏的余电。</summary>
    private void GroundContact(Vector2 at, float span, float age, float strength, int seed)
    {
        float white = strength * (1f - Smooth(.025f, .105f, age));
        float lit = strength * (1f - Smooth(.075f, .25f, age));
        float after = strength * (1f - Smooth(.16f, .38f, age));
        float sweep = Lerp(.30f, .96f, 1f - Pow(1f - Clamp01(age / .10f), 3f));
        float inv = 1f / span;
        for (int y = Max(0, FloorToInt(at.y - span)); y < Min(rows, CeilToInt(at.y + span)); y++)
        {
            float v = (y + .5f - at.y) * inv;
            int row = (rows - 1 - y) * width;
            for (int x = Max(0, FloorToInt(at.x - span)); x < Min(width, CeilToInt(at.x + span)); x++)
            {
                float u = (x + .5f - at.x) * inv;
                float distance = Sqrt(u * u + v * v);
                if (distance >= 1f) continue;

                float sector = Noise(seed, FloorToInt(Atan2(v, u) * 2.2f) + 83);
                float facets = Noise(seed, x / 3 + y / 3 * 197);
                float core = 1f - Smooth(.06f, .55f, distance);
                float band = 1f - Smooth(.07f, .24f, Abs(distance - sweep + (sector - .5f) * .14f));
                float strips = Smooth(.31f, .84f, sector * .57f + facets * .43f);
                float edge = 1f - Smooth(.965f, 1f, distance);
                float alpha = edge * Clamp01(lit * (.31f + band * (.30f + strips * .31f)) +
                    white * (.13f + .32f * core) + after * strips * .10f);
                float heat = Clamp01(white * (.32f + core * .64f) + lit * band * (.20f + strips * .48f));
                var color = new Rgba32((byte)Lerp(116f, 245f, heat), (byte)Lerp(137f, 252f, heat),
                    255, (byte)(alpha * 255f));
                ground.Pixels[row + x] = color.Packed;
            }
        }

        // 接触点迸开的低电冠留在地表附近，让冲力从竖向转为横向。
        float kick = 1f - Smooth(.045f, .15f, age);
        float spread = span * Lerp(.34f, .72f, Smooth(0f, .085f, age));
        air.Disc(at, spread * .57f, spread * .19f, "#abbaff", kick * strength * .80f);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 2.3999f + Noise(seed, i + 107) * .9f;
            Vector2 direction = new(Cos(angle), Sin(angle) * .47f);
            float distance = spread * Lerp(.48f, 1f, Noise(seed, i + 20));
            Vector2 tip = at + direction * distance;
            Vector2 root = at + direction * distance * .28f;
            Vector2 wing = at + direction * distance * .68f - Vector2.up * span * Lerp(.09f, .24f, Noise(seed, i + 71));
            air.Poly("#b7cbff", kick * strength * .73f, root + Vector2.up * 2f, wing, tip, root - Vector2.up * 2f);
            air.Poly("#f1fbff", white * .85f, root + Vector2.up, wing, root - Vector2.up * 1.6f);
        }

        air.Disc(at, span * .19f, span * .108f, "#fbffff", white);
    }

    /// <summary>以真实圆面裁切明暗色块，让地面纹理透过照明层。</summary>
    private void WarningSurface(Vector2 at, float span, float light, int seed)
    {
        float inv = 1f / span;
        for (int y = Max(0, FloorToInt(at.y - span)); y < Min(rows, CeilToInt(at.y + span)); y++)
        {
            float v = (y + .5f - at.y) * inv;
            int row = (rows - 1 - y) * width;
            for (int x = Max(0, FloorToInt(at.x - span)); x < Min(width, CeilToInt(at.x + span)); x++)
            {
                float u = (x + .5f - at.x) * inv;
                float distance = Sqrt(u * u + v * v);
                if (distance >= 1f) continue;
                float block = Noise(seed, x / 3 + (y / 3) * 191);
                float edge = 1f - Smooth(.96f, 1f, distance);
                bool rim = distance > .86f + (block > .66f ? .022f : 0f);
                float inner = 1f - Smooth(0f, .75f, distance);
                float alpha = light * edge * (rim ? .89f : .22f + inner * .60f + (block > .60f ? .19f : 0f));
                var color = rim
                    ? new Rgba32(117, 157, 255, (byte)(255f * alpha))
                    : new Rgba32((byte)(142 + 97f * inner), (byte)(153 + 90f * inner), 255, (byte)(255f * alpha));
                ground.Pixels[row + x] = color.Packed;
            }
        }
    }

    /// <summary>上方防护的银紫接触随真实高度摆放。</summary>
    private void ShieldLight(Vector2 at, float age, int seed)
    {
        float flash = 1f - Smooth(.05f, .18f, age);
        float reach = Lerp(2f, 11f, Smooth(0f, .16f, age));
        air.Disc(at, reach * .65f, 3f + reach * .25f, "#6aa9fc", flash * .44f);
        air.Disc(at, 3.5f, 2.5f, "#fefbff", flash);
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 crest = at + new Vector2(i * reach * .61f, -3f + Noise(seed, i + 4));
            air.Bar(at, crest, 1.1f, "#e2d2ff", flash);
            air.Bar(crest, at + new Vector2(i * reach, 0f), .68f, "#a986fa", flash * .72f);
        }
    }

    /// <summary>水面照明来自预告格子或真实推进的格子，水岸保持可读。</summary>
    private void WaterLight(LightningWater water, float time, float strength, bool active)
    {
        if (water == null) return;
        bool energized = active && water.VisibleStep >= 0;
        var locations = energized ? water.Visible : water.Preview;
        foreach (var part in locations)
        {
            float opacity = energized
                ? .88f * (1f - Smooth(.033f, .19f, time - LightningWater.Delay - part.Step * LightningWater.Interval))
                : .30f;
            if (opacity <= .01f) continue;
            Vector2 p = Pixel(new Vector2(part.Cell.x + .5f, part.Cell.y + .5f));
            float texture = Noise(part.Cell.x, part.Cell.y);
            ground.Box(p.x - Density * .48f, p.y - Density * .49f, Density * .96f, Density * .95f, "#687bc6", opacity * strength * .51f);
            ground.Poly("#a4bbff", opacity * strength * .82f, p + new Vector2(-5f, -3.8f + texture * 2f),
                p + new Vector2(5f, -1.5f - texture * 2f), p + new Vector2(1.8f + texture, 2.5f), p + new Vector2(-4f, 1f));
            ground.Box(p.x - 3f + texture * 4f, p.y - 3f + texture * 2f, 5f, 1f, "#e0f1ff", opacity * strength);
            ground.Box(p.x - 1.9f, p.y + 2f + texture * 2f, 5f, 1f, "#9dbbff", opacity * strength * .6f);
        }
    }

    /// <summary>只在真正受损的建筑位置给少量落屑。</summary>
    private void BrokenEdge(Vector2 at, float age, int seed)
    {
        if (age > .42f) return;
        for (int i = 0; i < 6; i++)
        {
            Vector2 p = at + new Vector2((Noise(seed, i) - .5f) * age * 48f, -Sin(age / .42f * PI) * (3f + (i % 3) * 3f));
            air.Box(p.x, p.y, 2f + i % 3, 2f, i % 2 == 0 ? "#bfc8d0" : "#66627f", 1f - age / .42f);
        }
    }

    private Vector2 Pixel(Vector2 point) => new(width * .5f + (point.x - anchor.x) * Density, rows * .5f - (point.y - anchor.y) * Density);
    private Vector2 Air(Vector3 point) => Pixel(new Vector2(point.x, point.y + point.z * .83f));
    private static float Noise(int seed, int sample) => PixelMotion.Noise(seed, sample);

    private static float Smooth(float from, float to, float value)
    {
        float t = InverseLerp(from, to, value);
        return t * t * (3f - 2f * t);
    }

    private static Sprite CreateIcon()
    {
        var surface = new PixelRaster(24, 24);
        Vector2[] flash = [new(13, 2), new(21, 2), new(14, 10), new(18, 10), new(6, 22), new(9, 13), new(4, 13)];
        surface.Polygon(new Rgba32(131, 149, 243), flash, static p => p.x, static p => p.y);
        Vector2[] inner = [new(14, 4), new(17, 4), new(12, 11), new(15, 11), new(8, 19), new(11, 12), new(8, 12)];
        surface.Polygon(new Rgba32(229, 248, 255), inner, static p => p.x, static p => p.y);
        var texture = new Texture2D(24, 24, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixelData(surface.Pixels, 0);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, 24f, 24f), new Vector2(.5f, .5f), 1f);
    }

    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
