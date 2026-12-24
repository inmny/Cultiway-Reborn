using PixelFx;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static Cultiway.Content.Visuals.CultivationInk;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

internal static partial class OmenDrawing
{
    /// <summary>表面的高空位置与地面中心分离。所有投影按同一世界尺度计算。</summary>
    private readonly struct SkyFace(Vector2 centre, float radius, Vector2 axis, float opacity)
    {
        internal readonly Vector2 Centre = centre, Axis = axis;
        internal readonly float Radius = radius, Alpha = opacity;
        internal Vector2 Normal => new(Axis.y, -Axis.x);
        internal Vector2 Point(float x, float y) => Centre + (Axis * x + Normal * y) * Radius;
    }

    /// <summary>本次视角只改变细节交接，不参与地面计划。</summary>
    private static SkyFace Surface(Sky sky, int index, float phase, float fade)
    {
        while (index >= 0)
        {
            var layer = sky.Plan[index];
            if (layer.Action == Act.Sphere)
            {
                float span = Min(MapBox.width, MapBox.height);
                float radius = Clamp(span * .076f, 8, 34) * layer.Scale;
                Vector2 origin = new(sky.Origin.x + .5f, sky.Origin.y + .5f);
                var drift = sky.Center(phase) - origin;
                Vector2 centre = origin + new Vector2(layer.Offset * radius * 2.65f, radius * 1.15f) + drift * .21f;
                centre.x = Clamp(centre.x, radius, Max(radius, MapBox.width - radius));
                centre.y = Clamp(centre.y, radius, Max(radius, MapBox.height - radius));
                float half = World.world.camera.orthographicSize;
                float alpha = SmoothStep(0, 1, InverseLerp(Max(19, radius * 1.13f), Max(36, radius * 2.24f), half));
                return new SkyFace(centre, radius, new Vector2(.42f, .90752f), fade * alpha);
            }
            if (layer.Action == Act.Cloud)
                return new SkyFace(sky.Center(phase) + new Vector2(-2, 4), Min(19, sky.Radius * .33f) * layer.Scale, sky.Cross, fade);
            if (layer.From < 0) break;
            index = layer.From;
        }
        return new SkyFace(sky.Center(phase) + Vector2.up * 3, sky.Radius * .83f, sky.Cross, fade);
    }

    /// <summary>同一组球面法向、陨坑和噪声生成岩壳、熔核和蚀面。各材质首次使用时建一次。</summary>
    private static readonly PixelImage[] bodies = new PixelImage[4];
    private static PixelImage Orb(Matter material)
    {
        if (bodies[(int)material] is { } old) return old;
        const int size = 144;
        var pixels = new PixelSurface(size, size);
        bool hot = material == Matter.Sun, blood = material == Matter.Blood;
        var shadow = hot ? new Rgba32(167, 39, 10) : blood ? new Rgba32(47, 12, 33) : new Rgba32(43, 59, 104);
        var rock = hot ? new Rgba32(255, 126, 9) : blood ? new Rgba32(162, 31, 42) : new Rgba32(112, 147, 193);
        var lit = hot ? new Rgba32(255, 236, 124) : blood ? new Rgba32(242, 72, 38) : new Rgba32(217, 237, 244);
        var edge = hot ? new Rgba32(255, 255, 219) : blood ? new Rgba32(255, 177, 88) : new Rgba32(249, 255, 255);
        pixels.Shade(new PixelRect(0, 0, size, size), (x, y) =>
        {
            float u = (x - 71.5f) / 70, v = (y - 71.5f) / 70, d = u * u + v * v;
            if (d > 1) return null;
            if (material == Matter.None) return d > .979f ? new Rgba32(57, 35, 59) : new Rgba32(15, 16, 36);
            float z = Sqrt(1 - d);
            float a = Atan2(u, z), b = Asin(v);
            float field = PerlinNoise(12 + 2.4f * a, 8 + 2.4f * b);
            float folds = PerlinNoise(a * 7 + field * 2 + 1, b * 7 + field * 3 + 4);
            float grain = PerlinNoise(x * .26f, y * .26f);
            float value = .46f * z - .24f * u + .22f * v + (field - .5f) * 1.35f + (folds - .5f) * .52f + (grain - .5f) * .37f;
            if (hot) value = .79f + .29f * z - Abs(field - .4f) * .89f - Abs(folds - .5f) * .63f + grain * .14f;
            else
                for (int i = 0; i < 17; i++)
                {
                    float cx = PixelMotion.Noise(14, i) * 1.72f - .86f, cy = PixelMotion.Noise(111, i) * 1.76f - .88f;
                    float r = .026f + .122f * PixelMotion.Noise(85, i);
                    float q = ((u - cx) * (u - cx) + (v - cy) * (v - cy)) / (r * r);
                    if (q < .93f) value -= .21f;
                    else if (q < 1.36f && v > cy) value += .27f;
                }
            if (d > .969f || d > .89f && folds > .66f || blood && Abs(folds - .55f) < .024f && field > .62f) return edge;
            value = Floor(Clamp01(value) * 8) / 8;
            if (d > .87f) value = Max(value, .74f);
            if (value < .5f) return Rgba32.Mix(shadow, rock, value * 2);
            return value > .93f ? edge : Rgba32.Mix(rock, lit, (value - .5f) * 2.38f);
        });
        return bodies[(int)material] = pixels.Capture();
    }

    /// <summary>一颗天体的边缘、外焰和光冠共享同一遮挡比。月体有前后云隙，日体有喷出后回落的焰弧。</summary>
    private static void Globe(MapSpriteEffects pen, Sky sky, int index, float phase, float t, float fade)
    {
        var face = Surface(sky, index, phase, fade);
        if (face.Alpha <= .001f) return;
        var layer = sky.Plan[index];
        bool hot = layer.Material == Matter.Sun;
        Color hue = hot ? new Color(1, .52f, .06f) : layer.Material == Matter.Blood ? new Color(1, .12f, .1f) : Silver;
        var p = face.Centre;
        float r = face.Radius;
        pen.Stamp(Shade, p, r * 4.4f, Fade(hue, .59f * face.Alpha));
        for (int i = 0; i < 72; i++)
        {
            float angle = i * (2 * PI / 72);
            var dir = Orbit(angle, 1, 1);
            float a = .5f + .5f * Sin(angle * 8 + t * .82f + Sin(angle * 3 - t));
            pen.Stamp(Shade, p + dir * r, .64f * r, Fade(hue, (.23f + a * .36f) * face.Alpha));
            if (!hot) continue;
            float length = r * (.12f + .32f * a * PixelMotion.Noise(sky.Seed, i));
            Filament(pen, p + dir * r * .96f, p + dir * (r + length), r * .034f, Fade(Gold, a * .64f * face.Alpha));
            if (i % 9 != 0) continue;
            float life = Repeat(t * .28f + PixelMotion.Noise(sky.Seed, i), 1);
            var last = p + dir * (.96f * r);
            for (int k = 1; k <= 14; k++)
            {
                float u = k / 14f;
                float height = Sin(u * PI) * Sin(life * PI);
                var next = p + Orbit(angle + u * .3f, r * (.96f + height * .39f), 1);
                Filament(pen, last, next, r * (.021f + .045f * (1 - u)), Fade(hue, .9f * face.Alpha));
                Filament(pen, last, next, r * .018f, Fade(Color.white, .87f * height * face.Alpha));
                last = next;
            }
        }
        Plate(pen, Orb(layer.Material), face, sky.Plan.SplitAt(index) >= 0, new Fracture(sky, World.world.getCurWorldTime(), phase));
    }

    private static void Transit(MapSpriteEffects pen, SkyFace face, float phase)
    {
        float f = Clamp((phase - .5f) * 6, -2.4f, 2.4f);
        float a = face.Alpha * SmoothStep(0, 1, InverseLerp(2.4f, 1.72f, Abs(f)));
        if (a <= 0) return;
        var p = face.Centre + new Vector2(f, .041f) * face.Radius;
        pen.Stamp(Orb(Matter.None), p, face.Radius * 2.015f, Fade(Color.white, a));
        float peak = Clamp01(1 - Abs(Abs(f) - .12f) * 6);
        if (peak > 0) Glint(pen, face.Centre - new Vector2(Sign(f) * .92f, .35f) * face.Radius, Gold, a * peak, face.Radius * .7f);
    }
    /// <summary>短动作取模拟秒，长时期开口保持稳定。按裂尖距离延迟显露，断缘先过冲再归位。</summary>
    private readonly struct Fracture
    {
        internal readonly float Age, Width, Travel, Flash, Seal;
        internal Fracture(Sky sky, double now, float phase)
        {
            Age = sky.Born.HasValue ? (float)(now - sky.Born.Value) : 5;
            var elapsed = Max(0, Age - .63f);
            Travel = Clamp01(elapsed / .12f);
            Flash = SmoothStep(0, 1, InverseLerp(.54f, .64f, Age)) * (1 - SmoothStep(0, 1, elapsed / .34f));
            Seal = SmoothStep(0, 1, Clamp01((1 - phase) * 15));
            Width = Seal * SmoothStep(0, 1, elapsed / .17f) * (1 + .35f * Exp(-4.7f * Max(0, elapsed - .17f)) * Cos(18 * (elapsed - .17f)));
        }

        internal float At(float f) => SmoothStep(0, 1, Clamp01((Travel - Abs(f + .15f) * .8f) * 16)) * SmoothStep(0, 1, Clamp01((Seal - Abs(f) * .9f) * 9));
    }

    /// <summary>固定断边只按材质缓存一次，所有视角、碎片和出口取同一条路径。</summary>
    private static float Fault(float f)
    {
        float u = (f + 1) * 10;
        int i = FloorToInt(u);
        return .084f * Sin(6 * f) + .132f * (Lerp(PixelMotion.Noise(871, i), PixelMotion.Noise(871, i + 1), u - i) - .5f);
    }

    /// <summary>两块确实从原形剖开的像素，分离时露出身后的世界。</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PixelImage, PixelImage[]> halves = new();
    private static PixelImage[] Sever(PixelImage image)
    {
        var a = new PixelSurface(image.Width, image.Height);
        var b = new PixelSurface(image.Width, image.Height);
        for (int y = 0; y < image.Height; y++)
        {
            float f = (y + .5f) * 2 / image.Height - 1;
            float cut = (1 + Fault(f)) * .5f * image.Width;
            for (int x = 0; x < image.Width; x++) (x < cut ? a : b).Set(x, y, image.Get(x, y));
        }
        return [a.Capture(), b.Capture()];
    }

    private static void Plate(MapSpriteEffects pen, PixelImage image, SkyFace face, bool split, Fracture cut)
    {
        if (face.Alpha <= 0) return;
        if (!split || cut.Width <= .001f)
        {
            pen.Stamp(image, face.Centre, face.Radius * 2.05f, Fade(Color.white, face.Alpha), split ? Atan2(face.Normal.y, face.Normal.x) * Rad2Deg : 0);
            return;
        }
        var parts = halves.GetValue(image, Sever);
        var shift = (face.Normal * .158f + face.Axis * .049f) * (face.Radius * cut.Width);
        for (int side = 0; side < 2; side++)
            pen.Stamp(parts[side], face.Centre + shift * (side == 0 ? -1 : 1), face.Radius * 2.05f, Fade(Color.white, face.Alpha),
                Atan2(face.Normal.y, face.Normal.x) * Rad2Deg);
    }

    /// <summary>开口中央位置供下一级动作取得。云、月、天空同用局部断边坐标。</summary>
    private static Vector2 Seam(SkyFace face, float f) => face.Point(f, Fault(f));

    /// <summary>先聚拢后贯通，惯性碎片短时外喷，之后才内吸。阴影和开口共享同一个波前。</summary>
    private static void Rupture(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light, Sky sky,
        SkyFace face, Fracture cut, float t, float fade, bool aerial)
    {
        float scale = Min(1, face.Radius / 19);
        Vector2 axis = face.Axis, normal = face.Normal, centre = face.Centre;
        float alpha = face.Alpha;
        if (alpha < .001f) return;
        float r = face.Radius;
        float aperture = aerial ? .18f * r : Min(4.6f, r * .093f);
        Color dark = new(.039f, .018f, .11f), edge = new(.65f, .28f, 1);
        if (!aerial) light.Add(centre, axis, r * 1.15f, r * .46f, new Color(.64f, .53f, .78f), fade);
        light.Add(centre, axis, r, r * .41f, new Color(1.66f, 1.34f, 1.94f), alpha * cut.Flash);
        int count = Clamp(CeilToInt(4 * r), 48, 200);
        Vector2 last = Seam(face, -1);
        float old = 0;
        for (int i = 0; i <= count; i++)
        {
            float x = 2 * i / (float)count - 1;
            float pulse = Sin((x + 1) * PI * .5f);
            Vector2 point = Seam(face, x);
            float front = cut.At(x);
            float show = alpha * front;
            float depth = .48f + .52f * Pow(Sin(x * 5 + t * .42f), 2);
            float gap = aperture * (aerial ? 1 : depth * pulse) * cut.Width * front;
            if (i > 0 && show > .002f)
            {
                if (!aerial) ground.Stamp(Shade, point - Vector2.up * 3, 3 + gap * 2, Fade(dark, .32f * show));
                Filament(air, point - normal * gap, point + normal * gap, r * 4.6f / count, Fade(dark, show));
                float sparkle = Repeat(i * .713f + t * .16f, 1);
                if (i % 3 == 0) air.Stamp(Star, point + normal * ((sparkle * 2 - 1) * gap), .34f + .33f * depth, Fade(Silver, Sin(sparkle * PI) * show));
                for (int side = -1; side <= 1; side += 2)
                {
                    var a = last + normal * old * side;
                    var b = point + normal * gap * side;
                    Color tint = side < 0 ? Silver : edge;
                    Filament(air, a, b, scale * (.65f + cut.Flash * 1.8f), Fade(tint, show * .69f));
                    Filament(air, a, b, scale * (.18f + cut.Flash * .77f), Fade(Color.white, show));
                    if (PixelMotion.Noise(sky.Seed + side * 31, i) < .082f)
                    {
                        var spur = b + (normal * side * (1 + depth * 1.9f) - axis * 1.65f) * scale;
                        Filament(air, b, spur, .22f, Fade(tint, show));
                        Filament(air, spur, spur + (normal * side - axis * 2) * scale, .11f, Fade(tint, show));
                    }
                }
            }
            last = point;
            old = gap;
            if (i % 2 != 0) continue;
            float sideNear = i % 4 == 0 ? -1 : 1;
            float flight = Clamp01((cut.Age - .63f - Abs(x) * .1f) / .9f);
            float u = Repeat(i * .319f + t * .59f, 1);
            bool outwards = flight > 0 && flight < 1;
            float d = outwards ? PixelMotion.EaseOut(flight) : 1 - u;
            float intensity = alpha * (outwards ? (1 - flight) : Sin(u * PI) * .83f) * pulse;
            var at = point + normal * sideNear * (gap + d * d * (outwards ? 11 : 7) * scale) + axis * d * 2;
            if (outwards) air.Stamp(Cinder, at, .25f + .76f * (1 - flight), Fade(Silver, intensity), flight * 380 + i);
            else Filament(air, at, at + normal * sideNear * d * 1.9f, .18f, Fade(edge, intensity));
            air.Stamp(Star, at, .67f, Fade(Color.white, intensity));
        }
        if (cut.Travel < 1) Glint(air, Seam(face, -.15f + cut.Travel), Silver, alpha * cut.Flash, 6);
    }
}
