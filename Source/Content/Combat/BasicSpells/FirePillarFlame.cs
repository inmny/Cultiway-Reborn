using PixelFx;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.FirePillarCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>按世界时间生成喷焰画格。每一档像素密度只生成一次，同拍阵位共享画格和上传数据。</summary>
internal static class FirePillarFlame
{
    // 起焰和断焰跟随世界的短拍。岩层只在受热、冷却时变化，采样间隔加倍。
    private const int FramesPerSecond = 50, HearthRate = FramesPerSecond / 2;
    private static readonly int WarningFrames = CeilToInt(WarningTime * HearthRate);
    private static readonly PixelImage[,] Images = new PixelImage[3, CeilToInt((RiseTime + .50f) * FramesPerSecond) + 2];
    private static readonly Rgba32[] Heat =
    [
        new(85, 25, 36, 210), new(144, 31, 37), new(199, 42, 24), new(238, 65, 18),
        new(255, 106, 19), new(255, 154, 27), new(255, 199, 52), new(255, 224, 98),
        new(255, 244, 166), new(255, 254, 225)
    ];

    /// <summary>画格底边留一格给近侧火舌，最高处留一格给离体碎焰。</summary>
    internal static PixelImage At(float elapsed, int detail)
    {
        int frame = Max(0, RoundToInt(elapsed * FramesPerSecond));
        if (frame >= Images.GetLength(1)) return null;
        int level = detail == 1 ? 0 : detail <= 3 ? 1 : 2;
        return Images[level, frame] ??= Paint(12 * (level + 1), (float)frame / FramesPerSecond);
    }

    /// <summary>用三股错开的火流给出剪影。热纹向上穿过各股火流，断焰时从根部掏空。</summary>
    private static PixelImage Paint(int density, float elapsed)
    {
        int width = 4 * density, height = 5 * density;
        var pixels = new Rgba32[width * height];
        float age = elapsed - RiseTime;
        float rise = Clamp01(elapsed / RiseTime);
        float surge = rise * (2f - rise);
        float flash = surge * (1f - InverseLerp(.018f, .17f, age));
        float loss = InverseLerp(BreakAfter, .50f, age);
        float lift = .10f + .90f * rise;
        float crown = lift + .16f * loss;
        float phase = elapsed * 13f;
        for (int row = 0; row < height; row++)
        {
            float z = ((row + .5f) / density - 1f) / PeakHeight;
            if (z < -.23f || z > crown + .17f) continue;
            float up = Max(0f, z) / crown;
            float wave = z * 9f - phase;
            float sway = (.06f + .11f * up) * Sin(wave) + .055f * Sin(wave * 2.15f + .7f);
            float waist = (.51f + .13f * Exp(-5f * up)) * (1f - .78f * up * up);
            float left = -.47f + .14f * Sin(wave - 1.7f) - up * .27f;
            float right = .46f + .13f * Sin(wave + .47f) + up * .12f;
            float leftWidth = .38f - .43f * up + .07f * Cos(wave * 1.6f);
            float rightWidth = .35f - .49f * up + .07f * Sin(wave * 1.9f);
            float bottom = loss * loss * 1.36f - .095f;
            float flow = z * 5.8f - elapsed * 10.8f;
            for (int col = 0; col < width; col++)
            {
                float x = ((col + .5f) / density - 2f) / Radius;
                if (Abs(x) > 1.24f) continue;
                float fold = PerlinNoise(28f + x * 2.9f + sway, 20f + flow) - .5f;
                float curl = PerlinNoise(50f + x * 6.7f + fold * 2.8f, 24f + flow * 1.55f) - .5f;
                float grain = PerlinNoise(36f + x * 15f, 35f + flow * 4.3f) - .5f;
                float plume = x + .39f * fold + .14f * curl;
                float core = waist - Abs(plume - sway);
                float outside = Max(leftWidth - Abs(plume - left), rightWidth - Abs(plume - right));
                float baseFire = .79f - x * x - z * z * 20f;
                float edge = Max(Max(core, outside), baseFire);
                float breakUp = bottom + loss * (.46f * fold + .26f * curl);
                edge = Min(edge, Min((crown - z) * 1.7f, (z - breakUp) * 2.5f));
                edge += fold * .28f + curl * .25f + grain * .12f - loss * .30f;
                if (edge <= 0f) continue;
                // 明芯在喷发瞬间贯通，冷却后裂成独立的橙红色碎焰。
                float hot = Max(core * 1.25f, outside * .93f);
                float light = Min(edge * 2.85f, hot + .07f + flash * .235f + fold * .68f + curl * .32f);
                light += .07f + grain * .13f - loss * .24f - .10f * up;
                int index = Clamp(FloorToInt(light * Heat.Length), 0, Heat.Length - 1);
                pixels[row * width + col] = Heat[index];
            }
        }
        return new PixelImage(width, height, pixels);
    }

    private static readonly PixelImage[,] Hearths = new PixelImage[3, WarningFrames + CeilToInt((RiseTime + FinishAfter) * HearthRate) + 1];
    private static readonly Rgba32[] Coal =
    [
        new(43, 31, 40), new(68, 37, 40), new(104, 43, 35), new(155, 48, 30),
        new(214, 56, 20), new(255, 107, 17), new(255, 186, 37), new(255, 238, 125)
    ];

    /// <summary>热度在同一片岩层里进退。裂口形状固定，让火焰退去后露出原来的炭片。</summary>
    internal static PixelImage Hearth(float elapsed, int detail)
    {
        int level = Min(3, detail) - 1;
        int frame = Clamp(RoundToInt(elapsed * HearthRate) + WarningFrames, 0, Hearths.GetLength(1) - 1);
        return Hearths[level, frame] ??= PaintHearth(12 * (level + 1), (float)(frame - WarningFrames) / HearthRate);
    }

    private static PixelImage PaintHearth(int density, float elapsed)
    {
        int side = 4 * density;
        var pixels = new Rgba32[side * side];
        float age = elapsed - RiseTime;
        float rise = SmoothStep(0f, 1f, (elapsed + WarningTime) / (WarningTime + RiseTime));
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.21f, FinishAfter, age));
        float lava = rise * (1f - InverseLerp(.025f, .39f, age));
        float reach = .12f + .88f * Sqrt(rise);
        for (int row = 0; row < side; row++)
        for (int column = 0; column < side; column++)
        {
            float x = ((column + .5f) / density - 2f) / Radius;
            float y = ((row + .5f) / density - 2f) / Radius;
            float r = Sqrt(x * x + y * y);
            if (r >= reach) continue;
            float rock = PerlinNoise(31f + 4f * x, 42f + 4f * y);
            float ash = PerlinNoise(20f + 11f * x, 39f + 11f * y);
            float fracture = Abs(rock + .31f * (ash - .5f) - .52f);
            float seam = 1f - SmoothStep(0f, 1f, fracture / (.042f + .098f * lava));
            float rim = Clamp01((reach - r) * 5f + rock + ash - 1.62f);
            float fuel = Max(seam, 1f - r * 1.25f);
            float opacity = rim * fade * Clamp01(rise * 1.9f + fuel + ash - 1.2f);
            if (opacity <= .01f) continue;
            float light = lava * (fuel * .69f + .50f - r * .32f) + .28f * seam * fade + ash * .21f;
            int index = Clamp(FloorToInt(light * Coal.Length), 0, Coal.Length - 1);
            pixels[row * side + column] = Coal[index].WithAlpha((byte)(opacity * 250f));
        }
        return new PixelImage(side, side, pixels);
    }
}
