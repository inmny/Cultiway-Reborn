using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.Lightning;

internal sealed partial class LightningDrawing
{
    /// <summary>接地一拍的原版地表样本，后续余光读取同一批格子。</summary>
    private SurfaceKind[] surface;
    private int surfaceX, surfaceY, surfaceWidth;

    /// <summary>只有真正接地时才采样，分清水面、坚硬地表和植被、泥土。</summary>
    /// <param name="map">本次施放所属世界。</param>
    /// <param name="radius">实际放电半径。</param>
    /// <param name="scope">可选的实际生效地块限制。</param>
    internal void CaptureSurface(MapBox map, float radius, ConstructionWorldScope scope)
    {
        surfaceX = FloorToInt(centre.x - radius);
        surfaceY = FloorToInt(centre.y - radius);
        surfaceWidth = FloorToInt(centre.x + radius) - surfaceX + 1;
        int surfaceRows = FloorToInt(centre.y + radius) - surfaceY + 1;
        surface = new SurfaceKind[surfaceWidth * surfaceRows];
        for (int y = 0; y < surfaceRows; y++)
        for (int x = 0; x < surfaceWidth; x++)
        {
            WorldTile tile = map.GetTileSimple(surfaceX + x, surfaceY + y);
            if (tile == null || scope?.Allows("lightning.strike", tile) == false) continue;
            surface[y * surfaceWidth + x] = tile.Type.liquid && !tile.Type.lava ? SurfaceKind.Water
                : tile.Type.block || tile.top_type == TopTileLibrary.road ? SurfaceKind.Hard : SurfaceKind.Earth;
        }
    }

    /// <summary>按实际地表叠光。最亮的一拍照出范围，地面纹理在回暗时先后显露。</summary>
    private void GroundContact(Vector2 at, float span, float age, float strength, int seed)
    {
        float flash = strength * (1f - Smooth(.03f, .115f, age));
        float scatter = strength * (1f - Smooth(.06f, .23f, age));
        float inv = 1f / span;
        for (int y = Max(0, FloorToInt(at.y - span)); y < Min(rows, CeilToInt(at.y + span)); y++)
        {
            float dy = y + .5f - at.y;
            int cellRow = (FloorToInt(centre.y - dy / Density) - surfaceY) * surfaceWidth;
            int row = (rows - 1 - y) * width;
            for (int x = Max(0, FloorToInt(at.x - span)); x < Min(width, CeilToInt(at.x + span)); x++)
            {
                float dx = x + .5f - at.x;
                float distance = (dx * dx + dy * dy) * inv * inv;
                if (distance >= 1f) continue;
                SurfaceKind material = surface[cellRow + FloorToInt(centre.x + dx / Density) - surfaceX];
                if (material == SurfaceKind.Hidden) continue;

                float core = 1f - Smooth(.03f, .83f, distance);
                float fleck = Noise(seed, x + y * 541);
                float patches = Noise(seed + 19, x / 3 + y / 3 * 277);
                float diffusion = 1f - Smooth(.68f, 1f, distance);
                float amount = flash * (.13f + core * .49f) + scatter * patches * .10f;
                Rgba32 color;
                if (material == SurfaceKind.Water)
                {
                    float reflection = WaterGlints(centre.x * Density + dx, centre.y * Density - dy, age);
                    amount = flash * (.15f + core * .25f) + scatter * reflection * (.13f + core * .38f);
                    color = new Rgba32(179, 204, 228, (byte)(255f * diffusion * amount));
                }
                else if (material == SurfaceKind.Hard)
                {
                    amount += flash * (.085f + fleck * .09f) * (.5f + core * .5f);
                    color = new Rgba32(221, 227, 237, (byte)(255f * diffusion * amount));
                }
                else
                {
                    amount *= .65f + patches * .28f + fleck * .12f;
                    color = new Rgba32(188, 212, 221, (byte)(255f * diffusion * amount));
                }

                ground.Pixels[row + x] = color.Packed;
            }
        }

        // 回光只沿真实落点附近短暂分岔。水上的余光由水纹接手。
        int origin = (FloorToInt(centre.y) - surfaceY) * surfaceWidth + FloorToInt(centre.x) - surfaceX;
        Trace(air, at, at, Lerp(1.8f, 3f, strength), flash);
        if (surface[origin] != SurfaceKind.Water) SurfaceDischarge(at, span, age, strength, seed);
    }

    /// <summary>细小贴地电丝迅速回暗，少量明点按来势甩离落点。</summary>
    private void SurfaceDischarge(Vector2 at, float span, float age, float strength, int seed)
    {
        float current = strength * (1f - Smooth(.06f, .19f, age));
        float sparks = strength * (1f - Smooth(.08f, .29f, age));
        float opening = Lerp(.51f, 1f, Smooth(0f, .07f, age));
        for (int i = 0; i < 7; i++)
        {
            float angle = i * 2.399963f + Noise(seed, i + 111) * .81f;
            Vector2 direction = new(Cos(angle), Sin(angle));
            Vector2 side = new(-direction.y, direction.x);
            float reach = span * Lerp(.29f, .61f, Noise(seed, i + 127)) * opening;
            Vector2 root = at + direction * reach * .07f;
            Vector2 elbow = at + direction * reach * .46f + side * (Noise(seed, i + 204) - .5f) * reach * .47f;
            Vector2 end = at + direction * reach;
            Trace(ground, root, elbow, .56f, current * .47f);
            Trace(ground, elbow, end, .35f, current * .35f);
            Trace(ground, elbow, elbow + direction * reach * .3f + side * reach * .30f, .32f, current * .27f);

            Vector2 spark = at + direction * (reach * (.23f + age * 1.3f)) - Vector2.up * (age * (1f - age * 2.8f) * span);
            float bright = sparks * Lerp(.23f, .85f, Noise(seed, i + 257));
            Trace(air, spark, spark - direction * Lerp(1.1f, 2.7f, Noise(seed, i + 319)), .48f, bright);
        }
    }

    /// <summary>保留实际范围预告，亮边随像素肌理逐段显露。</summary>
    private void WarningSurface(Vector2 at, float span, float light, int seed)
    {
        float inverse = 1f / span;
        for (int y = Max(0, FloorToInt(at.y - span)); y < Min(rows, CeilToInt(at.y + span)); y++)
        {
            float v = (y + .5f - at.y) * inverse;
            int row = (rows - 1 - y) * width;
            for (int x = Max(0, FloorToInt(at.x - span)); x < Min(width, CeilToInt(at.x + span)); x++)
            {
                float u = (x + .5f - at.x) * inverse;
                float distance = Sqrt(u * u + v * v);
                if (distance >= 1f) continue;
                float patches = Noise(seed, x / 3 + y / 3 * 191);
                float boundary = Smooth(.855f, .95f, distance) * (1f - Smooth(.974f, 1f, distance));
                float alpha = light * (boundary * (.26f + patches * .32f) + (1f - distance) * .09f);
                ground.Pixels[row + x] = new Rgba32(136, 174, 213, (byte)(255f * alpha)).Packed;
            }
        }
    }

    /// <summary>沿实际导通水格画连贯的条纹，水边和干隙使用同一裁切条件。</summary>
    private void WaterLight(LightningWater water, float time, float strength, bool active)
    {
        if (water == null) return;
        bool energized = active && water.VisibleStep >= 0;
        var locations = energized ? water.Visible : water.Preview;
        foreach (var part in locations)
        {
            float age = energized ? time - LightningWater.Delay - part.Step * LightningWater.Interval : time;
            float opacity = energized ? .80f * (1f - Smooth(.023f, .20f, age)) : .105f;
            if (opacity <= .01f) continue;

            Vector2 middle = Pixel(new Vector2(part.Cell.x + .5f, part.Cell.y + .5f));
            int left = Max(0, CeilToInt(middle.x - Density * .5f - .5f));
            int right = Min(width, CeilToInt(middle.x + Density * .5f - .5f));
            int top = Max(0, CeilToInt(middle.y - Density * .5f - .5f));
            int bottom = Min(rows, CeilToInt(middle.y + Density * .5f - .5f));
            for (int y = top; y < bottom; y++)
            {
                float worldY = (part.Cell.y + .5f) * Density - (y + .5f - middle.y);
                int row = (rows - 1 - y) * width;
                for (int x = left; x < right; x++)
                {
                    float worldX = (part.Cell.x + .5f) * Density + x + .5f - middle.x;
                    float gleam = WaterGlints(worldX, worldY, time);
                    byte alpha = (byte)(255f * strength * opacity * (.10f + gleam * .78f));
                    if (alpha <= ground.Pixels[row + x] >> 24) continue;
                    ground.Pixels[row + x] = new Rgba32(181, 213, 237, alpha).Packed;
                }
            }
        }
    }

    /// <summary>以世界坐标对齐的长短水纹，两侧格子沿用同一相位。</summary>
    private static float WaterGlints(float x, float y, float age)
    {
        float drift = age * 17f;
        float ripple = Sin(y * 1.48f + Sin(x * .20f + drift * .26f) * .90f - drift);
        float ribbon = Sin(x * .43f - y * .20f + drift * .26f);
        return Smooth(.23f, .96f, ripple) * Lerp(.25f, 1f, Smooth(-.62f, .85f, ribbon));
    }

    /// <summary>用于挑选受光方式的原版材质类别。</summary>
    private enum SurfaceKind : byte { Hidden, Earth, Hard, Water }
}
