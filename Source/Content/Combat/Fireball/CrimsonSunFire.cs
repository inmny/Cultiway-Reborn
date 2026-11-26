using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.Fireball;

/// <summary>用圆形地表热浪和向上翻动的火焰体积绘制赤日的撞击。</summary>
internal static class CrimsonSunFire
{
    private const int NoiseSide = 64, Slices = 10;
    private static readonly float[] NoiseCells = BuildNoise();
    private static readonly Color32[] HeatColors = BuildColors();

    /// <summary>地面以确认的爆区半径取样，火焰根据实际根部位置向上投影。</summary>
    internal static void Draw(PixelWorldCanvas ground, PixelWorldCanvas air, int width, int height,
        Vector2 centre, float radius, float front, float age, float heatTime, int seed)
    {
        float drift = (seed & 63) + 5f;
        float afterglow = heatTime > 0f ? 1f - Clamp01(age / heatTime) : 0f;
        float shock = 1f - Smooth(.068f, .28f, age);
        if (front >= 1f && (shock > .001f || afterglow > .001f))
            PaintGround(ground.Pixels, width, height, centre, front, age, shock, afterglow, drift);

        if (front < 1f) return;
        float flame = 1f - Smooth(.15f, .43f, age);

        // 每一层都是同一处圆形火场的水平截面。火根所在的位置始终受实际前沿约束。
        float lift = radius * Lerp(.10f, .67f, Smooth(0f, .23f, age));
        if (flame > .01f) PaintVolume(air.Pixels, width, height, centre, front, lift, age, flame, drift);
        ThrowEmbers(air, centre, radius, front, age, seed);
    }

    /// <summary>用贴地的亮浪勾出爆区。起火后的暖光退到游戏实际余火之下。</summary>
    private static void PaintGround(uint[] pixels, int width, int height, Vector2 centre, float front,
        float age, float shock, float afterglow, float drift)
    {
        float inverse = 1f / front;
        int left = Max(0, FloorToInt(centre.x - front)), right = Min(width, CeilToInt(centre.x + front));
        int top = Max(0, FloorToInt(centre.y - front)), bottom = Min(height, CeilToInt(centre.y + front));
        for (int y = top; y < bottom; y++)
        {
            float v = (y + .5f - centre.y) * inverse;
            int row = (height - 1 - y) * width;
            for (int x = left; x < right; x++)
            {
                float u = (x + .5f - centre.x) * inverse;
                float distance = Sqrt(u * u + v * v);
                if (distance >= 1f) continue;
                float detail = Noise(u * 10f + drift, v * 10f - age * 1.4f);
                float rim = 1f - Smooth(.04f, .21f, Abs(distance - .88f));
                float edge = 1f - Smooth(.94f, 1f, distance);
                float reflected = Smooth(.37f, .7f, detail);
                float flash = shock * (.09f + .13f * reflected + .28f * rim);
                float heat = afterglow * (1f - Smooth(.74f, .86f, distance)) * (.06f + .08f * reflected);
                float opacity = (flash + heat) * edge;
                Color32 color = HeatColors[Clamp(FloorToInt((.36f + rim * .23f + detail * .15f) * 255f), 0, 255)];
                pixels[row + x] = Pack(color, opacity);
            }
        }
    }

    /// <summary>沿镜头方向叠加不同高度的发光截面。透明薄焰让背后和下方的火仍可见。</summary>
    private static void PaintVolume(uint[] pixels, int width, int height, Vector2 centre, float front,
        float lift, float age, float flame, float drift)
    {
        float invFront = 1f / front;
        float vertical = lift * invFront;
        float flash = 1f - Smooth(.025f, .13f, age);
        float opening = Smooth(.05f, .28f, age);
        int left = Max(0, FloorToInt(centre.x - front)), right = Min(width, CeilToInt(centre.x + front));
        int top = Max(0, FloorToInt(centre.y - front - lift)), bottom = Min(height, CeilToInt(centre.y + front));

        for (int y = top; y < bottom; y++)
        {
            int row = (height - 1 - y) * width;
            float groundY = (y + .5f - centre.y) * invFront;
            for (int x = left; x < right; x++)
            {
                float u = (x + .5f - centre.x) * invFront;
                float layerOffset = .5f + (Noise(u * 24f + drift, groundY * 24f) - .5f) * .73f;
                float opacity = 0f, red = 0f, green = 0f, blue = 0f;
                for (int i = Slices - 1; i >= 0 && opacity < .97f; i--)
                {
                    float z = (i + layerOffset) / Slices;
                    float v = groundY + z * vertical;
                    float distance = Sqrt(u * u + v * v);
                    float reach = 1f - (.26f + .17f * (1f - opening)) * z * z;
                    if (distance >= reach) continue;

                    // 大片涡流带动火舌。薄焰之间留出空隙，窄亮纹沿着火舌向上跑。
                    float curl = Noise(u * 4f + drift - z * .54f, v * 4f + z * 1.2f - age * 3.8f);
                    float spread = 1f / (1f + z * (.52f + opening * .40f));
                    float roll = (curl - .44f) * z * .89f;
                    float localX = u * spread + v * roll;
                    float localY = v * spread - u * roll;
                    float tongues = Noise(localX * 12.3f + curl * 1.85f + z * 2.1f,
                        localY * 10.8f + drift + z * 1.54f - age * 7f);
                    float streaks = Noise(localX * 23f + curl * 3f + z * .91f,
                        localY * 20f - z * 2.8f - age * 11f);
                    float frontBand = 1f - Smooth(.06f, .55f, Abs(distance - Lerp(.33f, .72f, opening)));
                    float support = Smooth(0f, .21f, reach - distance);
                    float density = curl * .35f + tongues * .49f + streaks * .16f + frontBand * .14f - z * .17f;
                    float intensity = Smooth(.53f, .82f, density);
                    float coverage = intensity * intensity * support * flame * (.72f + flash * .22f);
                    if (coverage < .017f) continue;
                    float core = (1f - distance) * flash * .36f;
                    float vein = Smooth(.48f, .84f, streaks) * .20f;
                    float temperature = Clamp01(.20f + coverage * .39f + (1f - z) * .18f + vein + core);
                    Color32 color = HeatColors[(int)(temperature * 255f)];
                    float visible = coverage * (1f - opacity);
                    red += visible * color.r;
                    green += visible * color.g;
                    blue += visible * color.b;
                    opacity += visible;
                }
                if (opacity >= .025f)
                    pixels[row + x] = Pack(new Color32((byte)(red / opacity), (byte)(green / opacity),
                        (byte)(blue / opacity), 255), opacity);
            }
        }
    }

    /// <summary>短促的炽热颗粒从四周飞散，末端只有零星暗红。</summary>
    private static void ThrowEmbers(PixelWorldCanvas canvas, Vector2 centre, float radius, float front, float age, int seed)
    {
        if (age < .05f || age >= .58f) return;
        for (int i = 0; i < 49; i++)
        {
            float life = .26f + PixelMotion.Noise(seed + 17, i) * .27f;
            float travel = (age - .05f) / life;
            if (travel >= 1f) continue;
            float angle = i * 2.399963f + seed;
            Vector2 ray = new(Cos(angle), Sin(angle));
            float stride = front * (.26f + PixelMotion.Noise(seed + 31, i) * .72f);
            Vector2 p = centre + ray * (stride * Lerp(.43f, 1f, Sqrt(travel)));
            p.y -= radius * (.09f + PixelMotion.Noise(seed + 93, i) * .23f) * Sin(travel * PI);
            float opacity = (1f - travel) * .77f;
            canvas.Box(p.x, p.y, i % 7 == 0 ? 2f : 1f, 1f, travel < .36f ? "#ffcf8e" : "#d96229", opacity);
        }
    }

    /// <summary>平方网格的平滑随机采样，可连续平移。</summary>
    private static float Noise(float x, float y)
    {
        int ix = FloorToInt(x), iy = FloorToInt(y);
        float u = x - ix, v = y - iy;
        u *= u * (3f - 2f * u);
        v *= v * (3f - 2f * v);
        int left = ix & (NoiseSide - 1), right = (ix + 1) & (NoiseSide - 1);
        int near = (iy & (NoiseSide - 1)) * NoiseSide, far = ((iy + 1) & (NoiseSide - 1)) * NoiseSide;
        return LerpUnclamped(LerpUnclamped(NoiseCells[near + left], NoiseCells[near + right], u),
            LerpUnclamped(NoiseCells[far + left], NoiseCells[far + right], u), v);
    }

    /// <summary>同一份只读底纹用于不同的火焰层。</summary>
    private static float[] BuildNoise()
    {
        var cells = new float[NoiseSide * NoiseSide];
        for (int i = 0; i < cells.Length; i++) cells[i] = PixelMotion.Noise(27863, i);
        return cells;
    }

    /// <summary>温度从深红过渡到橙金和暖白。薄处靠透明度融入地图。</summary>
    private static Color32[] BuildColors()
    {
        Color32[] stops =
        [
            new(67, 19, 15, 255), new(150, 43, 26, 255), new(228, 87, 31, 255),
            new(255, 151, 60, 255), new(255, 218, 146, 255), new(255, 248, 222, 255)
        ];
        var colors = new Color32[256];
        for (int i = 0; i < colors.Length; i++)
        {
            float t = i * (stops.Length - 1f) / 255f;
            int lead = Min((int)t, stops.Length - 2);
            colors[i] = Color32.Lerp(stops[lead], stops[lead + 1], t - lead);
        }
        return colors;
    }

    /// <summary>从零到一连续过渡。</summary>
    private static float Smooth(float from, float to, float value)
    {
        float t = Clamp01((value - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    /// <summary>保留直通透明度，交给游戏把火光与原版地块合成。</summary>
    private static uint Pack(Color32 color, float opacity) =>
        new Rgba32(color.r, color.g, color.b, (byte)(255f * Clamp01(opacity))).Packed;
}
