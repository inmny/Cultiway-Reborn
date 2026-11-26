using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.Lightning;

/// <summary>一处落点的地面受光和空中主闪分别提交到原版画层。</summary>
internal sealed partial class LightningDrawing : IDisposable
{
    private const float Density = 12f;
    private readonly PixelWorldCanvas ground, air;
    private readonly Vector2 centre;
    private readonly Vector2 anchor;
    private readonly float height;
    private readonly int width, rows;
    /// <summary>接通后的稳定放电路径，在同一通道上改变亮度。</summary>
    private readonly Vector2[] joints = new Vector2[25];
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
        ground = new PixelWorldCanvas(parent, "落雷 · 地表", RenderSortingLayerNames.Objects_4, -108, width, rows, Density, WorldVisualResources.AdditiveEnergyMaterial);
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

    /// <summary>先铺出分岔，随后短促照亮同一条主通道，原来的接触点保持稳定。</summary>
    private void DrawChannel(Vector2 end, float length, float radius, float age, int seed, bool finalWave)
    {
        if (age >= .19f || length <= .5f) return;
        float peak = 1f - Smooth(.032f, .079f, age);
        float remnant = 1f - Smooth(.062f, .19f, age);
        float size = Sqrt(radius / 2f) * (finalWave ? 1.13f : 1f);
        joints[0] = end;
        for (int i = 1; i < joints.Length; i++)
        {
            float along = i / (float)(joints.Length - 1);
            float bend = (Lerp(Noise(seed, i / 4 + 8), Noise(seed, i / 4 + 9), i % 4 * .25f) - .5f) * 37f +
                (Noise(seed, i + 47) - .5f) * 19f + (Noise(seed, i + 71) - .5f) * 7f;
            joints[i] = end + new Vector2(bend * size * Sin(PI * along), -length * along);
        }

        // 亮芯附近有较宽的透光过渡，暗下去时不会保留一条均匀的描边。
        for (int i = 1; i < joints.Length; i++)
        {
            float section = Lerp(1.34f, 3.22f, Noise(seed, i + 17)) * size;
            float light = peak * Lerp(.79f, 1f, Noise(seed, i + 99)) + remnant * .17f;
            Trace(air, joints[i - 1], joints[i], section, light);
        }

        for (int i = 3; i < 23; i += 4)
        {
            Vector2 start = joints[i];
            float side = Noise(seed, i + 58) < .5f ? -1f : 1f;
            float span = Lerp(14f, 39f, Noise(seed, i + 63)) * size;
            float depth = length * Lerp(.065f, .22f, Noise(seed, i + 82)) * (i % 8 == 3 ? 1f : -.52f);
            for (int j = 1; j <= 6; j++)
            {
                float t = j / 6f;
                Vector2 next = joints[i] + new Vector2(side * span * t + (Noise(seed, 113 + i * 7 + j) - .5f) * 10f,
                    depth * t + (Noise(seed, 175 + i * 7 + j) - .5f) * 6f);
                float light = (peak * .64f + remnant * .11f) * (1f - t * .68f);
                Trace(air, start, next, size * Lerp(1.18f, .44f, t), light);
                if (j == 3)
                    Trace(air, next, next + new Vector2(side * span * .31f, -depth * .26f), .58f, light * .64f);
                start = next;
            }
        }
    }

    /// <summary>像素中心的光强随电弧距离降低，交接处保留较亮的一段。</summary>
    private void Trace(PixelWorldCanvas canvas, Vector2 a, Vector2 b, float core, float intensity)
    {
        if (intensity < .012f) return;
        float halo = core * 3.8f + 1f;
        Vector2 delta = b - a;
        float inverse = 1f / Max(.01f, delta.sqrMagnitude);
        int left = Max(0, FloorToInt(Min(a.x, b.x) - halo)), right = Min(width, CeilToInt(Max(a.x, b.x) + halo));
        int top = Max(0, FloorToInt(Min(a.y, b.y) - halo)), bottom = Min(rows, CeilToInt(Max(a.y, b.y) + halo));
        uint[] pixels = canvas.Pixels;
        for (int y = top; y < bottom; y++)
        {
            int row = (rows - 1 - y) * width;
            for (int x = left; x < right; x++)
            {
                Vector2 offset = new(x + .5f - a.x, y + .5f - a.y);
                float fraction = Clamp01(Vector2.Dot(offset, delta) * inverse);
                float d2 = (offset - delta * fraction).sqrMagnitude;
                if (d2 >= halo * halo) continue;
                float distance = Sqrt(d2);
                float hot = 1f - Smooth(core * .43f, core * 1.22f, distance);
                float near = 1f - Smooth(0f, halo, distance);
                float opacity = Clamp01(intensity * (hot * .91f + near * near * .40f));
                byte alpha = (byte)(255f * opacity);
                if (alpha <= pixels[row + x] >> 24) continue;
                pixels[row + x] = new Rgba32((byte)Lerp(154f, 255f, hot), (byte)Lerp(182f, 254f, hot),
                    (byte)Lerp(217f, 255f, hot), alpha).Packed;
            }
        }
    }

    /// <summary>盾面接触只在确认的高度局部回闪。</summary>
    private void ShieldLight(Vector2 at, float age, int seed)
    {
        float flash = 1f - Smooth(.035f, .16f, age);
        float reach = Lerp(2f, 12f, Smooth(0f, .095f, age));
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 crest = at + new Vector2(i * reach * .59f, -1f - Noise(seed, i + 4) * 3f);
            Trace(air, at, crest, 1.6f, flash);
            Trace(air, crest, at + new Vector2(i * reach, 0f), .64f, flash * .72f);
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
