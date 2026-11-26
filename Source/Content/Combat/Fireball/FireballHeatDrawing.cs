using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.Fireball;

/// <summary>小火的暖白内芯、透光火舌与接触余势。</summary>
internal sealed partial class FireballDrawing
{
    private static readonly Rgba32[] HeatPalette = MakeHeatPalette();

    /// <summary>以实际飞行半径定位发光内芯。两层向后流动的纹理拉开火舌与低亮尾焰。</summary>
    private void PaintFireCore(PixelWorldCanvas canvas, Vector2 point, Vector2 axis, float radius,
        float age, int seed, float stretch, float trail, float opacity)
    {
        axis = ScreenAxis(axis);
        Vector2 side = new(-axis.y, axis.x);
        float wakeLength = 1.1f + 2.35f * trail;
        float drift = (seed & 63) * .37f;
        float phase = age * 8.3f;
        float extent = radius * (wakeLength + .2f);
        var (left, top, right, bottom) = BoundsAt(point, extent, extent);
        uint[] pixels = canvas.Pixels;
        for (int y = top; y < bottom; y++)
        {
            int row = (height - 1 - y) * width;
            for (int x = left; x < right; x++)
            {
                Vector2 offset = new Vector2(x + .5f - point.x, y + .5f - point.y) / radius;
                float u = Vector2.Dot(offset, axis), v = Vector2.Dot(offset, side);
                if (u < -wakeLength || u > 1.17f * stretch || Abs(v) > 1.25f) continue;
                float curl = FireNoise(u * 2.3f + phase, v * 2f + drift);
                float grain = FireNoise(u * 4.6f + phase * 1.7f + curl, v * 5.1f + drift);
                float tilt = (curl - .5f) * .29f;
                float lengthwise = (u - .03f) / stretch;
                float breadth = (v + tilt * .7f) / .91f;
                float coreEdge = Sqrt(lengthwise * lengthwise + breadth * breadth);
                float rim = coreEdge + (grain - .5f) * .22f + (curl - .5f) * .15f;
                float body = 1f - Smooth(.76f, 1.08f, rim);

                float tail = 0f;
                if (trail > .001f && u < -.36f)
                {
                    float progress = Clamp01((-u - .36f) / (wakeLength - .36f));
                    float bent = tilt * (.6f + progress * 1.8f);
                    float taper = Lerp(.82f, .16f, progress);
                    float bands = FireNoise(u * 2.8f + phase * 1.38f, (v + bent) * 6.8f + drift);
                    float sheet = 1f - Smooth(taper * .38f, taper, Abs(v + bent) + .24f * (grain - .5f));
                    tail = sheet * Smooth(.23f, .72f, bands + .21f * curl) * (1f - progress) * .88f * Min(1f, trail);
                }

                float alpha = Max(body, tail) * opacity;
                if (alpha <= .028f) continue;
                float centreHeat = 1f - Smooth(.10f, .96f, coreEdge);
                float wrap = Smooth(.39f, .72f, curl + grain * .15f);
                float temperature = body > tail
                    ? .31f + .61f * centreHeat + .19f * wrap - .075f * v
                    : .23f + .52f * tail + .23f * wrap;
                Blend(ref pixels[row + x], Heat(temperature), alpha);
            }
        }
    }

    /// <summary>地面的瞬时受光取已确认的爆区。余热收缩到实际灼伤范围。</summary>
    private void PaintImpactLight(Vector2 point, in CombatFootprint shape, float radius, float area,
        float age, float hot, int seed)
    {
        float flash = 1f - Smooth(.09f, .36f, age);
        float heat = hot > age ? .16f * (1f - age / hot) : 0f;
        float embers = heat > 0f ? Min(area, radius) * .86f : 0f;
        float reach = Max(flash > .005f ? area : 0f, embers);
        if (reach < .5f) return;
        var (left, top, right, bottom) = BoundsAt(point, reach, reach);
        uint[] pixels = ground.Pixels;
        for (int y = top; y < bottom; y++)
        {
            int row = (height - 1 - y) * width;
            for (int x = left; x < right; x++)
            {
                Vector2 offset = new(x + .5f - point.x, y + .5f - point.y);
                float distance = Sqrt(shape.DistanceSquared(offset));
                if (distance >= reach) continue;
                float texture = FireNoise(x * .23f + seed * .23f, y * .25f - age);
                float roll = area > .01f ? 1f - Smooth(.73f, 1f, distance / area) : 0f;
                float glow = flash * roll * (.16f + .29f * texture);
                if (embers > .01f) glow += heat * (1f - Smooth(.68f, 1f, distance / embers)) * (.48f + .52f * texture);
                Blend(ref pixels[row + x], Heat(.29f + .30f * flash + .16f * texture), glow);
            }
        }
    }

    /// <summary>普通火球接触时短闪。之后火沿来势翻出数层，火舌底部取实际接触半径。</summary>
    private void PaintContactFire(Vector2 point, Vector2 axis, in CombatFootprint shape, float radius,
        float area, float age, int seed)
    {
        float strength = 1f - Smooth(.11f, .37f, age);
        if (area >= .55f && strength > .015f)
        {
            float rise = Smooth(.009f, .147f, age);
            float lift = radius * (.12f + .62f * rise);
            float flash = 1f - Smooth(.021f, .098f, age);
            float phase = age * 12.5f;
            var (left, top, right, bottom) = BoundsAt(point, area + lift * .28f, area, lift);
            uint[] pixels = front.Pixels;
            for (int y = top; y < bottom; y++)
            {
                int row = (height - 1 - y) * width;
                for (int x = left; x < right; x++)
                {
                    Vector2 pixel = new(x + .5f - point.x, y + .5f - point.y);
                    float energy = 0f, warmth = 0f;
                    for (int slice = 0; slice < 5; slice++)
                    {
                        float h = (slice + .4f) / 5f;
                        Vector2 foot = pixel + Vector2.up * (lift * h) - axis * (lift * h * .27f);
                        float distance = Sqrt(shape.DistanceSquared(foot)) / area;
                        float wall = 1f - .42f * h * h;
                        if (distance >= wall) continue;
                        float curl = FireNoise(foot.x / radius * 3.3f + seed * .22f + h, foot.y / radius * 3.2f - phase + h * 1.4f);
                        float twist = h * (curl - .30f) * .93f;
                        float spread = 1f + h * .41f;
                        float flowX = (foot.x - foot.y * twist) / (radius * spread);
                        float flowY = (foot.y + foot.x * twist) / (radius * spread);
                        float ribbon = FireNoise(flowX * 9.1f + h * 2.3f, flowY * 8.9f + seed * .18f - phase * 1.45f);
                        float weight = curl * .54f + ribbon * .46f + .15f * (1f - distance) + .22f * flash - h * .15f;
                        float cover = strength * Smooth(.46f, .81f, weight) * Smooth(0f, .26f, wall - distance);
                        float live = cover * (1f - energy);
                        float hotCore = flash * (1f - Smooth(.12f, .62f, distance));
                        warmth += live * Clamp01(.17f + cover * .44f + hotCore * .47f + (1f - h) * .13f + ribbon * .17f);
                        energy += live;
                    }
                    if (energy >= .03f) Blend(ref pixels[row + x], Heat(warmth / energy), energy);
                }
            }
        }
        PaintHotFragments(point, axis, radius, age, seed, 14, false);
    }

    /// <summary>陨火触地的重心在底部。短暂亮核被压散，热碎屑沿低角度甩向四周。</summary>
    private void PaintMeteorImpact(Vector2 point, Vector2 axis, float radius, float area,
        float age, int seed, bool touchesGround)
    {
        float force = 1f - Smooth(.092f, .33f, age);
        if (area >= .55f && force > .015f)
        {
            float first = 1f - Smooth(.019f, .084f, age);
            float rebound = Smooth(.018f, .077f, age);
            float rise = radius * (touchesGround ? .40f : .56f) * rebound;
            float spread = Smooth(.017f, .15f, age);
            Vector2 side = new(-axis.y, axis.x);
            var (left, top, right, bottom) = BoundsAt(point, area, area, rise);
            uint[] pixels = front.Pixels;
            for (int y = top; y < bottom; y++)
            {
                int row = (height - 1 - y) * width;
                for (int x = left; x < right; x++)
                {
                    Vector2 screen = new(x + .5f - point.x, y + .5f - point.y);
                    float reach = screen.magnitude / area;
                    float fuse = 0f;
                    if (reach < 1f)
                    {
                        float stripe = FireNoise(screen.x / radius * 9.8f + seed * .31f, screen.y / radius * 8.9f - 3f * age);
                        float driving = reach > .02f ? Vector2.Dot(screen, axis) / (reach * area) : 0f;
                        float rim = 1f - Smooth(.085f, .29f, Abs(reach - Lerp(.40f, .78f, spread)));
                        fuse = Smooth(.28f, .74f, stripe + .23f * driving) * rim * (1f - Smooth(.86f, 1f, reach));
                    }
                    Vector2 foot = screen + Vector2.up * (rise * .63f);
                    float forward = Vector2.Dot(foot, axis) / area;
                    float lateral = Vector2.Dot(foot, side) / area;
                    float curl = FireNoise(foot.x / radius * 4.7f + seed * .16f, foot.y / radius * 5.9f - age * 12f);
                    float grain = FireNoise(foot.x / radius * 10.6f + curl, foot.y / radius * 11.8f + seed * .12f - age * 14f);
                    float lip = Sqrt(forward * forward * 1.12f + lateral * lateral * 1.38f) + .31f * (grain - .5f);
                    float trough = 1f - Smooth(.16f, .60f + .17f * spread, lip);
                    float splash = trough * Smooth(.35f, .83f, curl * .67f + grain * .33f + .24f * first);
                    float alpha = force * Max(splash, fuse * .88f);
                    if (alpha >= .028f)
                        Blend(ref pixels[row + x], Heat(.18f + .48f * splash + .19f * fuse + .22f * first + .16f * grain), alpha);
                }
            }
        }
        PaintHotFragments(point, axis, radius, age, seed, 20, touchesGround);
    }

    /// <summary>火星按初速甩出，逐渐变暗。地面落点还会带起几粒重而暗的炽屑。</summary>
    private void PaintHotFragments(Vector2 point, Vector2 forward, float radius, float age, int seed, int count, bool grit)
    {
        if (age < .021f || age > .49f) return;
        for (int i = 0; i < count; i++)
        {
            float t = (age - .021f) / (.21f + Noise(i, seed + 19) * .26f);
            if (t >= 1f) continue;
            float angle = i * 2.39996f + seed * .083f;
            Vector2 ray = new Vector2(Cos(angle), Sin(angle)) * .81f + forward * .19f;
            float distance = radius * (.29f + Noise(i, seed + 4) * .73f) * (1f - (1f - t) * (1f - t));
            bool heavy = grit && i % 4 == 0;
            float lift = 4f * t * (1f - t) * radius * (heavy ? .19f : .26f + Noise(i, seed + 38) * .22f);
            Vector2 chip = point + ray * distance - Vector2.up * lift;
            string color = heavy ? (t < .34f ? "#ad5935" : "#64382a") : t < .25f ? "#ffe4aa" : t < .63f ? "#fb9b48" : "#b83d23";
            float size = Max(1f, radius * (heavy ? .072f : .039f));
            front.Box(chip.x, chip.y, size, heavy ? size * .65f : size, color, (1f - t) * (heavy ? .90f : .74f));
        }
    }

    /// <summary>裁切逐像素绘制的矩形，包含上升火焰的投影。</summary>
    private (int Left, int Top, int Right, int Bottom) BoundsAt(Vector2 centre, float horizontal, float vertical, float rise = 0f) =>
        (Max(0, FloorToInt(centre.x - horizontal)), Max(0, FloorToInt(centre.y - vertical - rise)),
            Min(width, CeilToInt(centre.x + horizontal)), Min(height, CeilToInt(centre.y + vertical)));

    private static Vector2 ScreenAxis(Vector2 direction) => direction.sqrMagnitude < .0001f ? Vector2.right : direction.normalized;

    /// <summary>从火舌薄边的暗红过渡到炽橙、浅金和暖白。</summary>
    private static Rgba32[] MakeHeatPalette()
    {
        Rgba32[] stops =
        [
            new(92, 21, 15), new(164, 44, 23), new(230, 79, 30), new(254, 135, 48),
            new(255, 191, 88), new(255, 233, 166), new(255, 251, 228)
        ];
        var palette = new Rgba32[192];
        for (int i = 0; i < palette.Length; i++)
        {
            float temperature = i * (stops.Length - 1f) / (palette.Length - 1f);
            int index = Min((int)temperature, stops.Length - 2);
            palette[i] = Rgba32.Mix(stops[index], stops[index + 1], temperature - index);
        }
        return palette;
    }

    private static Rgba32 Heat(float temperature) => HeatPalette[(int)(Clamp01(temperature) * (HeatPalette.Length - 1))];

    /// <summary>连续采样允许纹理在火体内流动，同一位置不会每帧重抽。</summary>
    private static float FireNoise(float u, float v)
    {
        int x = FloorToInt(u), y = FloorToInt(v);
        float a = u - x, b = v - y;
        a *= a * (3f - 2f * a);
        b *= b * (3f - 2f * b);
        int low = unchecked(x + y * 3251);
        int high = low + 3251;
        return LerpUnclamped(LerpUnclamped(PixelMotion.Noise(67349, low), PixelMotion.Noise(67349, low + 1), a),
            LerpUnclamped(PixelMotion.Noise(67349, high), PixelMotion.Noise(67349, high + 1), a), b);
    }

    /// <summary>同一画布允许多个火团与火星重叠，沿用直通透明度。</summary>
    private static void Blend(ref uint pixel, Rgba32 color, float alpha)
    {
        if (alpha < .012f) return;
        float portion = (1f - alpha) * (pixel >> 24) / 255f;
        float total = alpha + portion;
        pixel = new Rgba32(
            (byte)((color.R * alpha + (byte)pixel * portion) / total),
            (byte)((color.G * alpha + (byte)(pixel >> 8) * portion) / total),
            (byte)((color.B * alpha + (byte)(pixel >> 16) * portion) / total), (byte)(255f * total)).Packed;
    }
}
