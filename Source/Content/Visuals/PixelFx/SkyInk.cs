using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>日月的亮边跟球面走，地上的日晷、水纹与角色共用真实作用半径。</summary>
internal static class SkyInk
{
    /// <summary>在像素格中预先刻下月海和日斑。盈亏沿球面经线移动，暗部仍有固有色。</summary>
    private static PixelImage Disc(bool sun, float angle)
    {
        const int size = 31;
        var image = new PixelSurface(size, size);
        for (int i = 0; i < size; i++)
        for (int j = 0; j < size; j++)
        {
            float x = (i - 15) / 15.4f, y = (j - 15) / 15.4f;
            float r = x * x + y * y;
            if (r > 1) continue;
            float z = Sqrt(1 - r);
            float grain = Sin(x * 11 + 3 * Sin(y * 4)) * Cos(y * 14 + x * 2) + .32f * Sin(y * 27);
            float light = x * Sin(angle) + z * Cos(angle) + .13f * y + .061f * grain;
            Rgba32 color;
            if (sun)
            {
                float heat = .52f * z + .26f * y - .23f * x + .15f * grain;
                color = r > .85f ? new(255,236,143) : heat > .6f ? new(255,249,191) :
                    heat > .37f ? new(255,217,100) : heat > .15f ? new(249,145,51) : new(191,65,37);
            }
            else
                color = r > .85f ? (light > 0 ? new(249,255,248) : new(108,103,176)) :
                    light < -.27f ? new(36,31,69) : light < -.04f ? new(60,55,108) :
                    light < .08f ? new(132,137,201) : grain < -.38f ? new(169,191,222) :
                    light > .48f ? new(240,247,255) : new(207,222,252);
            image.Set(i, j, color);
        }
        return image.Capture();
    }

    /// <summary>只在首次取用时生成，共用不写入角色或存档。</summary>
    private static readonly PixelImage[] Phases = Moons();
    private static readonly PixelImage Sun = Disc(true, 0);

    /// <summary>二十五帧月相从一侧进蚀。</summary>
    private static PixelImage[] Moons()
    {
        var images = new PixelImage[25];
        for (int i = 0; i < images.Length; i++) images[i] = Disc(false, 2.59f * i / (images.Length - 1));
        return images;
    }

    /// <summary>月华从背光处剥离。月亮随真实法体飞行，朔望沿同一次蓄势与飞行衔接。</summary>
    internal static void Moon(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.ActionAge < 0 ? p.Phase * .19f : .19f + .81f * p.Phase;
        float s = p.Scale, a = p.Working;
        l.Picture(Phases[RoundToInt(t * 24)], p.At, s * 1.89f, 0, a, p.Behind);
        for (int j = -1; j <= 1; j += 2)
        {
            var last = p.At + p.Y * (.94f * j);
            for (int i = 1; i <= 10; i++)
            {
                float f = i / 10f;
                float wave = Sin(f * 6 - t * 9 + j);
                var next = p.At + p.Y * (j * (.94f - .34f * f) + .23f * wave * f) - p.X * (s * f * (1 + t));
                l.Line(last, next, (.093f - .05f * f) * s, j < 0 ? "#b6ceff" : "#8575d7", a * (1 - f), p.Behind);
                last = next;
            }
        }
    }

    /// <summary>朝阳出云，光落在施法范围内。</summary>
    internal static void Dawn(InkLines l, in InkPose p, in Pigment ink) => Horizon(l, p, true);
    /// <summary>寒月沉入潮心，潮头沿实有边界回流。</summary>
    internal static void Night(InkLines l, in InkPose p, in Pigment ink) => Horizon(l, p, false);

    /// <summary>地表的光与水沿地格平面，悬起的天体投向上方，真身仍从前方穿过。</summary>
    private static void Horizon(InkLines l, in InkPose p, bool dawn)
    {
        float s = p.Scale, a = p.Working;
        float t = p.ActionAge < 0 ? (p.Phase - 1) * .38f : p.Time;
        float rise = dawn ? SmoothStep(0, 1, t + .36f) : 1 - SmoothStep(0, 1, t * .6f);
        var at = p.At + Vector2.up * (s * (.18f + .42f * rise));
        string dark = dawn ? "#a8382a" : "#171336", rim = dawn ? "#ffbd51" : "#9a96ea";
        l.Spot(p.At, s, dark, .33f * a, true);
        int n = l.Detail < .33f ? 24 : 44;
        for (int i = 0; i < n; i++)
        {
            float q = i * 2 * PI / n;
            Vector2 radial = new(Cos(q), Sin(q));
            float pulse = .5f + .5f * Sin(7 * q - 5 * t);
            var far = p.At + radial * s;
            l.Line(far, p.At + new Vector2(Cos(q + 2 * PI / n), Sin(q + 2 * PI / n)) * s, .085f, rim, a * (.5f + .34f * pulse), true);
            if (dawn)
            {
                if (radial.y < -.23f || i % 3 == 1) continue;
                var ray = at + radial * (s * .43f);
                l.Line(ray, Vector2.Lerp(ray, far, .13f + .31f * pulse), .11f, "#ffd255", .48f * a, true);
            }
            else
            {
                float u = Repeat(.16f * i + t * .34f, 1);
                var frost = Vector2.Lerp(far, p.At, u);
                l.Line(frost, frost + Vector2.Perpendicular(radial) * (.13f * s), .085f, "#b8e4ff", Sin(u * PI) * a, true);
            }
        }
        l.Picture(dawn ? Sun : Phases[15], at, s * .94f, 0, a, true);
        // 映光随潮起落，短波在圆形落区内交错漂移。
        for (int i = 0; i < (l.Detail < .3f ? 14 : 32); i++)
        {
            float key = global::PixelFx.PixelMotion.Noise(p.Seed, i);
            float q = t * (1.1f + key) - i * 2.4f;
            float y = .11f - .94f * Repeat(i * .271f + .18f * t, 1);
            float edge = Sqrt(1 - y * y);
            float x = (.54f * Sin(q) + .19f * Cos(i * 3.7f)) * edge;
            float w = s * (.052f + .19f * key) * edge;
            var point = p.At + new Vector2(x, y) * s;
            var crest = point + Vector2.up * (.035f * s * Sin(2 * q));
            float opacity = a * (.42f + .42f * Cos(3 * q)) * edge;
            l.Line(point - Vector2.right * w, crest, .123f, dark, opacity, true);
            l.Line(crest, point + Vector2.right * w, .092f, rim, opacity, true);
            if (i % 3 == 0) l.Spot(crest, .08f, dawn ? "#ffec98" : "#c4faff", opacity, true);
        }
    }
}
