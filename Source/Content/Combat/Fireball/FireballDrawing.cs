using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.Fireball;

/// <summary>火系原版画法。实体、亮芯、阴影和撞击分别掌握明暗重心。</summary>
internal sealed partial class FireballDrawing : IDisposable
{
    private readonly PixelWorldCanvas ground, behind, front;
    private readonly int width, height;
    private readonly float density;
    private readonly Vector2 baseCentre;
    private readonly FireballPath style;
    private bool IsSun => style == FireballPath.Sun;
    private readonly Vector2[] outline = new Vector2[24];
    private Vector2 centre;
    private static Sprite icon;

    internal static Sprite Icon => icon ??= CreateIcon();

    /// <summary>根据真实作用区域准备透明绘图范围。</summary>
    internal FireballDrawing(Transform parent, FireballSpec spec, Vector2 source, Vector2 aim)
    {
        baseCentre = (source + aim) * .5f + Vector2.up * (spec.Broad ? 3f : 1.6f);
        style = spec.Path;
        density = spec.Broad ? 8f : 12f;
        float margin = spec.Broad ? 23f : 9f;
        float dx = Abs(aim.x - source.x), dy = Abs(aim.y - source.y);
        width = CeilToInt((Max(18f, dx) + margin * 2f) * density);
        height = CeilToInt((Max(12f, dy) + margin * 2f) * density);
        ground = new PixelWorldCanvas(parent, "火球 · 地面", RenderSortingLayerNames.Objects_4, -110, width, height, density);
        behind = new PixelWorldCanvas(parent, "火球 · 背面", RenderSortingLayerNames.Objects_4, -62, width, height, density);
        front = new PixelWorldCanvas(parent, "火球 · 前景", RenderSortingLayerNames.EffectsTop_5, 1, width, height, density);
        Centre(baseCentre);
    }

    /// <summary>环绕时让世界画布随实际施术者移动。</summary>
    internal void Begin(Vector2? orbitCentre = null)
    {
        if (orbitCentre.HasValue) Centre(orbitCentre.Value + Vector2.up * 1.2f);
        ground.Clear();
        behind.Clear();
        front.Clear();
    }

    private void Centre(Vector2 at)
    {
        if (at == centre) return;
        centre = at;
        ground.Place(centre, false);
        behind.Place(centre, false);
        front.Place(centre, false);
    }

    public void Dispose()
    {
        front.Dispose();
        behind.Dispose();
        ground.Dispose();
    }

    internal void Publish()
    {
        ground.Publish();
        behind.Publish();
        front.Publish();
    }

    private Vector2 Pixel(Vector2 point) => new(width * .5f + (point.x - centre.x) * density,
        height * .5f - (point.y - centre.y) * density);

    private Vector2 Air(Vector3 point) => Pixel(new Vector2(point.x, point.y + point.z * .83f));

    /// <summary>起手从离散火点开始，最后把火核在送出方向上压扁。</summary>
    internal void Gather(Vector3 at, Vector2 forward, float radius, float progress, float time)
    {
        Vector2 centrePixel = Air(at);
        Vector2 facing = new Vector2(forward.x, -forward.y).normalized;
        float reach = density * (radius * 1.7f + .6f);
        for (int n = 0; n < 13; n++)
        {
            float a = n * 2.39996f + time * 1.8f;
            float shift = 1f - Pow(progress, .82f);
            Vector2 point = centrePixel + new Vector2(Cos(a), Sin(a) * .66f) *
                (reach * shift * (.45f + Noise(n, 7) * .65f));
            float size = (1f + Noise(n, 8) * 2f) * Min(2.8f, radius + .5f);
            front.Box(point.x, point.y, size, size, n % 3 == 0 ? "#ffdf96" : "#ed6725",
                Clamp01(progress * 6f) * (1f - progress * .28f));
        }
        if (progress < .22f) return;
        float compact = Smooth(.50f, 1f, progress);
        float r = Max(1f, radius * density * Lerp(.22f, 1f, compact));
        float opacity = Clamp01(progress * 2f);
        if (IsSun)
            SunCore(front, centrePixel, facing, r, time, 3557, Lerp(.72f, .59f, compact), 1f, opacity);
        else
            PaintFireCore(front, centrePixel, facing, r, time, 3557, Lerp(.90f, .74f, compact), 0f, opacity);
        Glow(ground, Pixel(at), radius * density * 1.6f, radius * density * .7f, .17f * progress);
    }

    /// <summary>影子指向实际地面，火舌轨迹用实体当前速度。</summary>
    internal void Orb(Vector3 at, Vector2 forward, Vector3 velocity, float radius, float age, int seed,
        FireballPath path, bool rear = false)
    {
        Vector2 axis = new Vector2(velocity.x, -velocity.y - velocity.z * .83f).normalized;
        if (axis.sqrMagnitude < .5f) axis = new Vector2(forward.x, -forward.y).normalized;
        var canvas = rear ? behind : front;
        float r = Max(2.4f, radius * density);
        var foot = Pixel(at);
        ground.Disc(foot, r * .95f, r * .40f, "#3e211a", .29f / (1f + at.z * .22f));
        Glow(ground, foot, r * 1.9f, r * .82f, (rear ? .18f : .26f) / (1f + at.z * .22f));

        float roll = Min(1f, age * 9f);
        float stretch = path == FireballPath.Orbit ? .94f : Lerp(.70f, 1.18f, roll);
        Vector2 p = Air(at);
        if (!IsSun)
        {
            float trail = path == FireballPath.Orbit ? 0f : (path == FireballPath.Rain ? 1.34f : 1f) * roll;
            PaintFireCore(canvas, p, axis, r, age, seed, stretch, trail, rear ? .73f : 1f);
            return;
        }

        for (int i = 6; i >= 1; i--)
        {
            float fade = 1f - i / 7f;
            Vector2 side = new(-axis.y, axis.x);
            float twist = Sin(i * 1.7f - age * 12f + seed) * r * .27f * i / 4f;
            Vector2 tail = p - axis * r * (.52f + i * .51f) + side * twist;
            canvas.Disc(tail, Max(1f, r * (.16f + fade * .49f)), Max(1f, r * (.16f + fade * .29f)),
                i < 3 ? "#fb7b2d" : "#a53326", .57f * fade * roll);
        }

        SunCore(canvas, p, axis, r, age, seed, stretch, 1f, 1f);
    }

    /// <summary>赤日已验收的聚火和飞行火核。</summary>
    private static void SunCore(PixelWorldCanvas canvas, Vector2 at, Vector2 axis, float r, float age, int seed,
        float stretch, float tail, float alpha)
    {
        Vector2 side = new(-axis.y, axis.x);
        if (axis.sqrMagnitude < .5f) { axis = Vector2.right; side = Vector2.up; }
        float beat = Sin(age * 32f + seed * .19f);
        float roll = Sin(age * 26f + seed * .71f);
        Vector2 P(float x, float y) => at + axis * (x * r * stretch) + side * (y * r);
        canvas.Poly("#752d21", alpha,
            P(-1.9f * tail, -.72f + beat * .20f), P(-.82f, -.54f), P(-1.13f, -1.07f), P(-.31f, -.84f),
            P(.19f, -1.03f), P(.76f, -.68f), P(1.02f, -.31f), P(1.08f, .27f), P(.75f, .72f), P(.16f, .99f),
            P(-.54f, .77f), P(-1.48f * tail, 1.08f - roll * .22f), P(-.93f, .28f),
            P(-2.14f * tail, .09f + beat * .14f), P(-1.06f, -.18f));
        canvas.Poly("#ed5524", alpha,
            P(-1.61f * tail, -.45f + beat * .14f), P(-.57f, -.31f), P(-.79f, -.83f), P(.05f, -.65f),
            P(.38f, -.83f), P(.93f, -.39f), P(1f, .14f), P(.69f, .65f), P(.10f, .82f), P(-.52f, .63f),
            P(-1.33f * tail, .83f - roll * .1f), P(-.64f, .11f));
        canvas.Poly("#ffad39", alpha,
            P(-.93f * tail, -.42f), P(-.27f, -.37f), P(.12f, -.62f), P(.62f, -.54f), P(.92f, -.23f),
            P(.91f, .16f), P(.49f, .53f), P(-.06f, .52f), P(-.68f, .33f), P(-.33f, .04f));
        canvas.Poly("#ffe298", alpha,
            P(-.42f + roll * .17f, -.12f), P(.13f, -.47f), P(.54f, -.36f), P(.78f, -.15f),
            P(.71f, .11f), P(.31f, .38f), P(-.07f, .28f));
        canvas.Poly("#fff6ce", alpha,
            P(.07f, -.22f), P(.37f, -.36f), P(.61f, -.24f), P(.61f, -.06f), P(.32f, .14f));
        if (r < 4f) return;
        for (int i = 0; i < 5; i++)
        {
            float travel = (age * (2.8f + Noise(i, seed) * 1.1f) + Noise(i, seed + 19)) % 1f;
            Vector2 p = P(-.44f - travel * 3.0f * tail, (Noise(i, seed + 38) - .5f) * (1f + travel * .62f));
            canvas.Box(p.x, p.y, Max(1f, r * .13f * (1f - travel)), Max(1f, r * .10f),
                i % 2 == 0 ? "#ffc85e" : "#ea542b", alpha * (.8f - travel * .7f));
        }
    }

    /// <summary>落点预告贴着实际地面，近落时中心渐亮。</summary>
    internal void Warn(Vector2 point, float radius, float lead, Vector2 forward = default, float width = 1f)
    {
        Vector2 p = Pixel(point);
        float r = radius * density;
        CombatFootprint shape = new(new Vector2(forward.x, -forward.y), width);
        GroundArea(p, r, shape, "#bb441b", .22f * (1f - lead) + .15f);
        GroundArea(p, r * .79f, shape, "#702a1f", .36f);
        GroundArea(p, Max(2f, r * .27f), shape, "#f98d30", .20f + .32f * (1f - lead));
        ground.Box(p.x - 1, p.y - 1, 3f, 3f, "#ffbb64", .85f);
    }

    /// <summary>向外真实扩张后的收势形态。热区只在还有效时继续亮。</summary>
    internal void Impact(Vector3 at, Vector2 forward, float radius, float limit, float age, int seed,
        FireballCast.BurstKind kind, float hot, float footprintWidth)
    {
        Vector2 p = Air(at), foot = Pixel(at);
        float r = Max(2f, radius * density);
        if (kind != FireballCast.BurstKind.Fire)
        {
            OtherImpact(p, foot, forward, r, age, seed, kind);
            return;
        }
        if (IsSun)
        {
            CrimsonSunFire.Draw(ground, front, width, height, foot, r, limit * density, age, hot, seed);
            return;
        }

        float area = limit * density;
        Vector2 axis = ScreenAxis(new Vector2(forward.x, -forward.y));
        var shape = new CombatFootprint(axis, footprintWidth);
        PaintImpactLight(foot, shape, r, area, age, hot, seed);
        if (style == FireballPath.Rain)
            PaintMeteorImpact(p, axis, r, area, age, seed, at.z <= .24f);
        else
            PaintContactFire(p, axis, shape, r, area, age, seed);
    }

    private void GroundArea(Vector2 centre, float radius, in CombatFootprint shape, string color, float alpha)
    {
        if (shape.Width == 1f)
        {
            ground.Disc(centre, radius, radius, color, alpha);
            return;
        }
        for (int i = 0; i < outline.Length; i++)
        {
            float a = i * (2f * PI / outline.Length);
            outline[i] = centre + shape.Project(new Vector2(Cos(a), Sin(a)) * radius);
        }
        ground.Poly(color, alpha, outline);
    }

    private void OtherImpact(Vector2 p, Vector2 foot, Vector2 forward, float r, float age, int seed,
        FireballCast.BurstKind kind)
    {
        float f = 1f - Clamp01(age / .38f);
        if (kind == FireballCast.BurstKind.Water)
        {
            for (int i = 0; i < 6; i++)
            {
                float x = (Noise(i, seed) - .5f) * r * (1f + age * 8f);
                float drift = Noise(i, seed + 3) * age * r * 3f;
                front.Disc(foot + new Vector2(x, -drift), r * .38f, r * .22f, "#cedcd1", .66f * f);
            }
            return;
        }
        float light = Max(0f, 1f - age * 17f);
        if (light > 0f && kind != FireballCast.BurstKind.Ash)
            front.Disc(p, r * .68f * light, r * .65f * light, kind == FireballCast.BurstKind.Shield ? "#fff6bd" : "#ff943f", light);
        for (int i = 0; i < 12; i++)
        {
            float a = i * 2.4f + seed * .02f;
            Vector2 path = new Vector2(Cos(a), Sin(a)) * r;
            Vector2 point = p + path * age * 3.7f + new Vector2(forward.x, -forward.y) * r * age;
            front.Box(point.x, point.y, Max(1f, r * .19f), Max(1f, r * .13f), i % 3 == 0 ? "#ffb84f" : "#981e22", f);
        }
    }

    internal void Dissolve(Vector3 point, float age, float size) =>
        OtherImpact(Air(point), Pixel(point), Vector2.zero, size * density * 1.6f, age, 53, FireballCast.BurstKind.Ash);

    private static void Glow(PixelWorldCanvas canvas, Vector2 p, float rx, float ry, float alpha, string color = "#ff8322")
    {
        canvas.Disc(p, rx, ry, color, alpha * .36f);
        canvas.Disc(p, rx * .76f, ry * .76f, color, alpha * .53f);
        canvas.Disc(p, rx * .47f, ry * .47f, "#ffc14d", alpha * .64f);
    }

    private static float Smooth(float a, float b, float v)
    {
        float t = InverseLerp(a, b, v);
        return t * t * (3f - 2f * t);
    }

    private static float Noise(int i, int seed) => PixelMotion.Noise(seed, i);

    private static Sprite CreateIcon()
    {
        var canvas = new PixelRaster(24, 24);
        canvas.Disc(10, 13, 7, 6, new Rgba32(113, 38, 32));
        canvas.Disc(12, 13, 6, 5, new Rgba32(232, 79, 36));
        canvas.Disc(14, 12, 4, 4, new Rgba32(255, 167, 61));
        canvas.Disc(15, 11, 2.6f, 2.6f, new Rgba32(255, 234, 161));
        canvas.Box(5, 11, 5, 3, new Rgba32(240, 107, 43));
        canvas.Box(3, 16, 6, 2, new Rgba32(164, 52, 34));
        var texture = new Texture2D(24, 24, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixelData(canvas.Pixels, 0);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, 24f, 24f), new Vector2(.5f, .5f), 1f);
    }
}
