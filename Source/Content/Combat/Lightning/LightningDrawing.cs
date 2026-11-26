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
    private readonly Vector2[] joints = new Vector2[9];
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
    internal void Draw(LightningPoint point, float time, float radius, float interruptedAt)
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
                DrawChannel(Air(end), (height - end.z) * Density * .83f, radius, age, point.Seed);
                foreach (Vector3 shield in point.Shields) ShieldLight(Air(shield), age, point.Seed);
            }

            if (point.GroundFraction > 0f)
            {
                float impact = Sqrt(point.GroundFraction);
                if (age < .34f) GroundContact(foot, radius * Density, age, impact, point.Seed);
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
        Surface(at, span, 0f, Lerp(.37f, .50f, charge) * strength, true, seed);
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

    /// <summary>分段宽度、转折处的实色和收窄的分支决定闪电轮廓。</summary>
    private void DrawChannel(Vector2 end, float length, float radius, float age, int seed)
    {
        if (age > .19f || length <= .5f) return;
        float bright = 1f - Smooth(.045f, .105f, age);
        float echo = 1f - Smooth(.065f, .19f, age);
        for (int i = 0; i < joints.Length; i++)
        {
            float t = i / (float)(joints.Length - 1);
            float sway = (Noise(seed, i + 7) - .5f) * (16f + t * 22f);
            joints[i] = end + new Vector2(i == 0 ? 0f : sway, -length * t);
        }

        for (int i = 1; i < joints.Length; i++)
        {
            float width = Lerp(2f, 4.5f, Noise(seed, i + 22)) * Lerp(.75f, 1.22f, i / 8f) * Sqrt(radius / 1.7f);
            Vector2 low = joints[i - 1], high = joints[i];
            if (bright > 0f) air.Bar(low, high, width * 2.9f, "#7168ec", bright * .26f);
            float fade = echo * (.6f + .4f * Noise(seed, i + 37));
            air.Bar(low, high, width * 1.32f, "#898cff", fade * .74f);
            if (bright > 0f)
            {
                air.Bar(low, high, width * .66f, "#edf9ff", bright);
                air.Disc(low, width * .72f, width * .62f, "#e8f4ff", bright);
            }
        }

        Branch(joints[2], 1f, bright, echo, seed + 59);
        Branch(joints[4], -1f, bright, echo, seed + 25);
        Branch(joints[6], 1f, bright * .75f, echo * .65f, seed + 80);
    }

    /// <summary>短枝由实边逐步变细，沿各自方向留下一点回光。</summary>
    private void Branch(Vector2 root, float side, float bright, float echo, int seed)
    {
        float extension = Lerp(14f, 28f, Noise(seed, 1));
        Vector2 elbow = root + new Vector2(side * extension * .45f, 8f - Noise(seed, 2) * 15f);
        Vector2 tip = root + new Vector2(side * extension, 10f + Noise(seed, 3) * 14f);
        air.Bar(root, elbow, 2.2f, "#9b9eff", echo * .68f);
        air.Bar(elbow, tip, 1.15f, "#882eed", echo * .56f);
        air.Bar(root, elbow, 1f, "#e8f2ff", bright * .84f);
        air.Bar(elbow, tip, .62f, "#c4d8ff", bright * .75f);
        Vector2 split = elbow + new Vector2(side * extension * .34f, -4f - Noise(seed, 4) * 7f);
        air.Bar(elbow, split, .64f, "#a9adf9", bright * .60f + (1f - bright) * echo * .35f);
    }

    /// <summary>接地瞬间把范围内的纹理照亮，并在真实接触中心回闪。</summary>
    private void GroundContact(Vector2 at, float span, float age, float strength, int seed)
    {
        float flash = strength * (1f - Smooth(.035f, .116f, age));
        float trail = strength * (1f - Smooth(.10f, .33f, age));
        Surface(at, span, age, flash * .82f + trail * .09f, false, seed);
        air.Disc(at, span * .28f, span * .14f, "#959aff", flash * .68f);
        air.Disc(at, span * .132f, span * .087f, "#faffff", flash);
        for (int i = 0; i < 7; i++)
        {
            float angle = i * 2.3999f + Noise(seed, i + 110) * .8f;
            Vector2 dir = new(Cos(angle), Sin(angle));
            float outward = span * Lerp(.14f, .64f + Noise(seed, i + 18) * .17f, Smooth(0f, .16f, age));
            Vector2 root = at + dir * outward;
            Vector2 tangent = new(-dir.y, dir.x);
            Vector2 joint = root + dir * 3f + tangent * 1.6f;
            ground.Bar(root, joint, 1.25f, "#bac3ff", trail * (.37f + flash * .53f));
            ground.Bar(joint, joint + dir * 2.4f - tangent * 1.8f, .66f, "#8e71e5", trail * .57f);
        }
    }

    /// <summary>以真实圆面裁切明暗色块，让地面纹理透过照明层。</summary>
    private void Surface(Vector2 at, float span, float age, float light, bool warning, int seed)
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
                bool rim = warning && distance > .86f + (block > .66f ? .022f : 0f);
                float inner = 1f - Smooth(.0f, Lerp(.75f, .29f, age * 3f), distance);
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
