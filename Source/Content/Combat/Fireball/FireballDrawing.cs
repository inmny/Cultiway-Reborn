using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.Fireball;

/// <summary>火系原版画法。实体、亮芯、阴影和撞击分别掌握明暗重心。</summary>
internal sealed class FireballDrawing : IDisposable
{
    private readonly PixelWorldCanvas ground, behind, front;
    private readonly int width, height;
    private readonly float density;
    private readonly Vector2 baseCentre;
    private readonly bool broadSun;
    private readonly Vector2[] outline = new Vector2[24];
    private Vector2 centre;
    private static Sprite icon;

    internal static Sprite Icon => icon ??= CreateIcon();

    /// <summary>根据真实作用区域准备透明绘图范围。</summary>
    internal FireballDrawing(Transform parent, FireballSpec spec, Vector2 source, Vector2 aim)
    {
        baseCentre = (source + aim) * .5f + Vector2.up * (spec.Broad ? 3f : 1.6f);
        broadSun = spec.Path == FireballPath.Sun;
        density = spec.Broad ? 8f : 12f;
        float margin = spec.Broad ? 23f : spec.Path == FireballPath.Ember ? 13f : 9f;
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
        Flame(front, centrePixel, facing, r, time, 3557, Lerp(.72f, .59f, compact), 1f,
            Clamp01(progress * 2f), FireballPath.Straight);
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
        if (path != FireballPath.Orbit)
            for (int i = 6; i >= 1; i--)
            {
                float fade = 1f - i / 7f;
                Vector2 side = new(-axis.y, axis.x);
                float twist = Sin(i * 1.7f - age * 12f + seed) * r * .27f * i / 4f;
                Vector2 tail = p - axis * r * (.52f + i * .51f) + side * twist;
                canvas.Disc(tail, Max(1f, r * (.16f + fade * .49f)), Max(1f, r * (.16f + fade * .29f)),
                    i < 3 ? "#fb7b2d" : "#a53326", .57f * fade * roll);
            }

        Flame(canvas, p, axis, r, age, seed, stretch, path == FireballPath.Orbit ? .78f : 1.0f, rear ? .73f : 1f, path);
    }

    /// <summary>在同一批厚片中画亮面和阴面，保留卷动时的饱满剪影。</summary>
    private static void Flame(PixelWorldCanvas canvas, Vector2 at, Vector2 axis, float r, float age, int seed,
        float stretch, float tail, float alpha, FireballPath path)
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
        canvas.Poly(path == FireballPath.Pierce ? "#ffffe3" : "#ffe298", alpha,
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
        FireballFootprint shape = new(new Vector2(forward.x, -forward.y), width);
        GroundArea(p, r, shape, "#bb441b", .22f * (1f - lead) + .15f);
        GroundArea(p, r * .79f, shape, "#702a1f", .36f);
        GroundArea(p, Max(2f, r * .27f), shape, "#f98d30", .20f + .32f * (1f - lead));
        ground.Box(p.x - 1, p.y - 1, 3f, 3f, "#ffbb64", .85f);
    }

    /// <summary>烬星先向内收，再化为厚壳浮核。</summary>
    internal void Ember(Vector2 foot, float age, float stage)
    {
        Vector2 p = Pixel(foot);
        float held = Smooth(.17f, .83f, stage);
        float r = density * Lerp(.18f, 2.08f, held);
        float lift = density * Lerp(.1f, 2.37f, held);
        Glow(ground, p, density * 6.35f, density * 6.35f, .22f * Smooth(0f, .23f, age));
        for (int i = 0; i < 48; i++)
        {
            float a = i * 2.399f + age * (1.25f + Noise(i, 24) * 2.4f);
            float travel = (age * (.53f + Noise(i, 21) * .41f) + Noise(i, 120)) % 1f;
            float distance = density * (5.98f - 5.83f * travel);
            Vector2 spot = p + new Vector2(Cos(a), Sin(a)) * distance;
            float rise = Smooth(.67f, 1f, travel) * lift;
            var layer = rise > 0f ? front : ground;
            int size = i % 4 == 0 ? 4 : 2;
            layer.Box(spot.x, spot.y - rise, size, size, i % 4 == 0 ? "#66413a" : "#f58139",
                (.30f + .62f * Smooth(.05f, .37f, stage)) * (1f - travel * .48f));
        }
        Vector2 core = p - Vector2.up * lift;
        ground.Disc(p, r * 1.28f, r * .68f, "#39211d", .60f);
        front.Disc(core, r * 1.10f, r, "#6c2d21", .90f);
        front.Disc(core + Vector2.up * (r * .14f), r, r * .89f, "#271a20", 1f);
        for (int j = 0; j < 9; j++)
        {
            float a = j * 2.399f - age * .9f;
            var side = new Vector2(Cos(a), Sin(a));
            var turn = new Vector2(-side.y, side.x);
            var middle = core + side * r * (.32f + Noise(j, 101) * .60f);
            front.Poly(j % 3 == 0 ? "#ffb342" : "#ee4e25", .92f,
                middle - turn * r * .31f, middle + turn * r * .2f + side * r * .20f,
                middle + turn * r * .36f - side * r * .10f, middle - side * r * .11f);
        }
    }

    /// <summary>向外真实扩张后的收势形态。热区只在还有效时继续亮。</summary>
    internal void Impact(Vector3 at, Vector2 forward, float radius, float limit, float age, int seed,
        FireballCast.BurstKind kind, float hot, float width)
    {
        Vector2 p = Air(at), foot = Pixel(at);
        float r = Max(2f, radius * density);
        if (kind != FireballCast.BurstKind.Fire)
        {
            OtherImpact(p, foot, forward, r, age, seed, kind);
            return;
        }

        float fade = 1f - Smooth(.092f, .40f, age);
        float area = limit * density;
        FireballFootprint shape = new(new Vector2(forward.x, -forward.y), width);
        if (hot > age)
            GroundGlow(foot, r * .86f, shape, .25f * (1f - age / hot), "#cc572d");
        if (fade > 0f)
        {
            GroundGlow(foot, Max(1f, area), shape, .66f * fade, "#ff962a");
            if (broadSun) SunBreak(p, foot, forward, r, area, fade, age, seed);
            else for (int i = 0; i < 12; i++)
            {
                float angle = i * PI * 2f / 12f + seed * .07f;
                Vector2 ray = shape.Project(new Vector2(Cos(angle), Sin(angle)));
                float reach = area * (.36f + Noise(i, seed) * .28f);
                float timing = Smooth(0f, .11f, age + Noise(i, seed + 3) * .045f);
                Vector2 body = p + ray * reach;
                float roll = r * (.17f + Noise(i, seed + 7) * .14f);
                body.y -= roll * timing * (.22f + Noise(i, seed + 4) * .75f);
                front.Disc(body, roll * 1.2f * timing, roll * .9f * timing, "#ad3420", fade * .90f);
                front.Disc(body + ray * roll * .12f, roll * .84f * timing, roll * .69f * timing, "#ff6d21", fade);
                front.Disc(body - ray * roll * .13f, roll * .61f * timing, roll * .55f * timing, "#ffb842", fade * .90f);
            }
        }
        float flash = 1f - Smooth(.025f, .109f, age);
        if (flash > 0f)
        {
            front.Disc(p, r * .42f * flash, r * .32f * flash, "#ffcf68", flash);
            front.Disc(p, r * .27f * flash, r * .20f * flash, "#fff6ce", flash);
        }
        for (int i = 0; i < 27; i++)
        {
            float progress = Clamp01(age / (.32f + Noise(i, seed + 5) * .33f));
            if (progress >= 1f) continue;
            float a = i * 2.399f + seed * .074f;
            Vector2 ray = new(Cos(a), Sin(a));
            float push = (.34f + Noise(i, seed) * .72f) * r * Pow(progress, .6f);
            float loft = Sin(progress * PI) * (.14f + Noise(i, seed + 9) * .31f) * r;
            Vector2 chip = p + ray * push - Vector2.up * loft;
            float scale = Max(1f, r * (.045f + Noise(i, seed + 12) * .063f) * (1f - progress * .65f));
            front.Box(chip.x, chip.y, scale * 1.35f, scale,
                progress < .3f ? "#ffcf76" : progress < .61f ? "#db6028" : "#7b3028", 1f - progress);
        }
    }

    private void GroundGlow(Vector2 centre, float radius, in FireballFootprint shape, float alpha, string color)
    {
        GroundArea(centre, radius, shape, color, alpha * .36f);
        GroundArea(centre, radius * .76f, shape, color, alpha * .53f);
        GroundArea(centre, radius * .47f, shape, "#ffc14d", alpha * .64f);
    }

    private void GroundArea(Vector2 centre, float radius, in FireballFootprint shape, string color, float alpha)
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

    /// <summary>赤日先贴着巷道向外推火，再由焰根升起一整片不规则火冠。</summary>
    private void SunBreak(Vector2 p, Vector2 foot, Vector2 forward, float r, float frontEdge, float fade, float age, int seed)
    {
        Vector2 axis = new(forward.x, -forward.y);
        for (int i = 0; i < 18; i++)
        {
            float a = i * PI * 2f / 18f;
            Vector2 ray = new(Cos(a), Sin(a));
            Vector2 tangent = new(-ray.y, ray.x);
            float push = .71f + .24f * Noise(i, seed);
            Vector2 rim = foot + ray * (frontEdge * push);
            float span = frontEdge * (.11f + .08f * Noise(i, seed + 1));
            ground.Poly(i % 3 == 0 ? "#ffd06b" : "#f77a29", fade * (.33f + .18f * Max(0f, Vector2.Dot(ray, axis))),
                rim - tangent * span - ray * span * .8f, rim - tangent * span * .32f,
                rim + tangent * span * .48f + ray * span * .25f, rim + tangent * span,
                rim + tangent * span * .54f - ray * span * 1.25f);
        }

        float up = Smooth(.025f, .165f, age);
        float split = Smooth(.12f, .30f, age);
        for (int i = 0; i < 11; i++)
        {
            float lane = (i - 5) / 5f;
            float core = 1f - Abs(lane);
            float pull = Noise(i, seed + 10);
            float length = r * (.23f + .57f * core + .55f * pull) * up;
            float width = r * (.093f + .102f * Noise(i, seed + 12));
            Vector2 root = p + new Vector2(lane * frontEdge * .66f, r * (.09f - pull * .16f));
            float bend = r * ((pull - .5f) * .46f + lane * split * .25f);
            Vector2 P(float x, float y) => root + new Vector2(x * width + bend * y, -y * length);
            front.Poly("#be3d24", fade * .97f,
                P(-1.05f, 0), P(-.93f, .26f), P(-.43f, .51f), P(-.64f, .79f), P(-.16f, 1.06f),
                P(.41f, .99f), P(.61f, .80f), P(.37f, .6f), P(.88f, .44f), P(1.13f, .09f), P(.64f, -.11f));
            front.Poly(i % 3 == 1 ? "#ffa332" : "#ff7628", fade,
                P(-.83f, .04f), P(-.63f, .34f), P(-.16f, .55f), P(-.32f, .77f),
                P(.12f, .92f), P(.35f, .77f), P(.21f, .51f), P(.67f, .36f), P(.89f, .02f));
            front.Poly(i % 3 == 2 ? "#ffb74d" : "#ffe197", fade * (1f - split * .50f),
                P(-.64f, .02f), P(-.3f, .34f), P(.06f, .48f), P(.12f, .7f),
                P(.29f, .42f), P(.60f, .18f), P(.56f, .00f));
        }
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
