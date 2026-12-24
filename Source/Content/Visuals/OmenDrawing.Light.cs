using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static Cultiway.Content.Visuals.CultivationInk;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

internal static partial class OmenDrawing
{
    /// <summary>用于连成光脊、雨丝和细长反光的白色笔触，颜色完全取自光源。</summary>
    private static readonly PixelImage ThreadInk = Ink("..34444443..", "344444444443", "..34444443..");
    private static readonly Color Silver = new(.61f, .86f, 1);
    private static readonly Color Vermilion = new(1, .32f, .19f);

    /// <summary>两点之间有方向的细光，不经过相机坐标。</summary>
    private static void Filament(MapSpriteEffects pen, Vector2 start, Vector2 end, float width, Color tint)
    {
        var d = end - start;
        pen.Add(ThreadInk, (start + end) * .5f, new Vector2(d.magnitude * 1.28f, width), tint,
            Quaternion.Euler(0, 0, Atan2(d.y, d.x) * Rad2Deg));
    }

    /// <summary>一束亮光的折射。尖端先亮，边缘逐层衰减。</summary>
    private static void Glint(MapSpriteEffects pen, Vector2 at, Color hue, float energy, float width)
    {
        pen.Stamp(Shade, at, width * 2.1f, Fade(hue, .4f * energy));
        pen.Stamp(Shade, at, width, Fade(hue, energy));
        pen.Add(ThreadInk, at, new Vector2(width * 1.9f, width * .068f), Fade(hue, .76f * energy), Quaternion.identity);
        pen.Add(ThreadInk, at, new Vector2(width * .94f, width * .087f), Fade(Color.white, energy), Quaternion.Euler(0, 0, 90));
        pen.Stamp(Shade, at, width * .39f, Fade(Color.white, energy));
    }

    /// <summary>远处五列光照与近处的星芒共用先后顺序。合相时五颗星串成一线。</summary>
    private static float Alignment(float phase) => SmoothStep(0, 1, Min(phase, 1 - phase) * 2.8f);
    private static Vector2 StarSlot(Sky sky, int i, float phase)
    {
        float width = Min(sky.Radius * .16f, 7.4f);
        float offset = (1 - Alignment(phase)) * Sin(i * 2.4f + phase * 5) * width * 1.6f;
        return sky.Center(phase) + sky.Direction * ((i - 2) * width) + sky.Cross * offset;
    }

    private static void Converge(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light,
        Sky sky, float phase, float time, float opacity)
    {
        float lockIn = Alignment(phase);
        float width = Min(sky.Radius * .16f, 7.4f);
        Vector2 axis = sky.Direction;
        Vector2 origin = sky.Center(phase);
        float passage = Repeat(time * .52f, 1) * 7 - 1;
        var previous = origin;
        for (int i = 0; i < 5; i++)
        {
            float j = i - 2;
            float advance = Clamp01(1 - Abs(passage - i) * 1.1f);
            float energy = opacity * (.65f + .35f * advance);
            Color hue = ElementColor(i);
            Vector2 far = origin + axis * (j * sky.Radius * .33f);
            Vector2 at = StarSlot(sky, i, phase);
            light.Add(far, sky.Cross, sky.Radius * .55f, sky.Radius * .265f,
                new Color(.66f + .69f * hue.r, .66f + .69f * hue.g, .66f + .69f * hue.b), energy);
            light.Add(at, axis, width, width * .7f, Color.white + hue, energy * .43f);
            if (i != 0)
            {
                float f = Clamp01(passage - i + 1);
                Vector2 spark = Vector2.Lerp(previous, at, f);
                Filament(ground, previous, at, .19f, Fade(hue, .52f * lockIn * opacity));
                if (f > 0 && f < 1) Glint(air, spark, Gold, lockIn * opacity, 1.2f);
            }
            previous = at;
            // 地面散射落在树后，主星浮在树梢上。传亮时轨道收紧，避免五个相同的阵盘。
            ground.Stamp(Shade, at, width * .94f, Fade(hue, .41f * opacity));
            for (int n = 0; n < 10; n++)
            {
                float f = Repeat(n * .618f + time * .27f, 1);
                float spin = n * 5.38f + time * .48f;
                Vector2 point = at + Orbit(spin, (1 - f) * width * .56f, .66f);
                air.Stamp(Star, point, .21f + .32f * f, Fade(Color.Lerp(hue, Color.white, f), energy * Sin(f * PI)));
            }
            Glint(air, at, hue, opacity * (.82f + .18f * advance), width * (.5f + .26f * advance));
        }
    }

    /// <summary>树冠间的针孔投影随遮挡方向残缺，影心不再发光。</summary>
    private static void Pinhole(MapSpriteEffects ground, Vector2 p, float side, float glow)
    {
        for (int i = -3; i <= 3; i++)
        {
            float y = i * .128f;
            float x = Sqrt(.23f - y * y);
            float cut = Max(-x, x - .24f);
            Filament(ground, p + new Vector2(cut * side, y), p + new Vector2(x * side, y), .157f, Fade(Gold, glow));
        }
    }

    /// <summary>借原版建筑正在使用的轮廓压向地面，双向投影随日月升落错开。</summary>
    private static void TwoShadows(MapSpriteEffects ground, Building building, Vector2 p, Vector2 axis, float phase, float amount)
    {
        var sprite = building.last_main_sprite;
        if (sprite == null) return;
        var size = sprite.bounds.size;
        var scale = building.getCurrentScale();
        float length = Clamp(size.y * scale.y, 1.3f, 6);
        float breadth = Clamp(size.x * scale.x, .8f, 6);
        var mask = Core.PixelFx.PixelFxMeshView.SpriteImage(sprite);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1 : 1;
            Vector2 ray = new Vector2(axis.x * side, axis.y * side - .42f).normalized;
            float h = length * (0.78f + .27f * side * Cos(phase * PI));
            var at = p + ray * (h * .45f);
            var tint = i == 0 ? new Color(.13f, .19f, .41f) : new Color(.42f, .21f, .08f);
            ground.Add(mask, at, new Vector2(breadth * (building.flip_x ? -.82f : .82f), h), Fade(tint, .37f * amount),
                Quaternion.Euler(0, 0, Atan2(ray.y, ray.x) * Rad2Deg - 90));
        }
    }

    /// <summary>日光与月光各自在可见水格上形成窄亮的破碎水路。反光在瓦片内部随波摆动。</summary>
    private static void Reflection(MapSpriteEffects pen, Vector2 p, int seed, Vector2 origin, float t,
        float strength, float width, Color hue, float direction, float occult)
    {
        float line = origin.x + direction * width + Sin(p.y * .88f + t * 1.3f) * .47f;
        float d = Abs(p.x - line);
        float glint = Clamp01(1 - d / (1.4f + width * .51f));
        float beat = .5f + .5f * Sin(seed % 451 + t * 2 + p.y * .94f);
        float a = (glint * glint * .91f + (seed % 5 == 0 ? .19f : 0)) * strength * beat;
        if (a < .055f) return;
        var at = p + new Vector2((beat - .5f) * .32f, Sin(seed + t * 1.53f) * .21f);
        pen.Add(ThreadInk, at, new Vector2(.36f + .61f * beat, .12f + .11f * beat), Fade(hue, a), Quaternion.identity);
        if (beat > .92f && glint > .58f && occult < .6f)
            pen.Stamp(Star, at, .54f, Fade(Color.white, a));
    }

    /// <summary>在热地上方画断开的空气折线，水上留蒸汽。血月的逆行微光从林下升起。</summary>
    private static void Updraft(MapSpriteEffects ground, MapSpriteEffects air, Vector2 p, int seed, float t,
        float amount, bool red, bool water)
    {
        float u = Repeat(t * (red ? .39f : .63f) + seed * .0383f, 1);
        float a = amount * Sin(u * PI);
        float drift = Sin(t * 2.1f + seed);
        var at = p + new Vector2(.44f * drift * u, u * (red ? 4.1f : 2));
        if (red)
        {
            ground.Stamp(Shade, p, 1.7f, Fade(Vermilion, .34f * a));
            air.Stamp(Shade, at, 1.2f, Fade(Vermilion, .8f * a));
            air.Add(ThreadInk, at, new Vector2(.46f, .17f), Fade(new Color(1, .56f, .26f), a),
                Quaternion.Euler(0, 0, 90 - 23 * drift));
        }
        else if (water)
            air.Stamp(Shade, at, .75f + u, Fade(Color.white, a * .42f));
        else
        {
            var tip = at + new Vector2(.18f * drift, .37f);
            Filament(air, at, tip, .12f, Fade(Gold, .52f * a));
            Filament(air, tip, at + Vector2.up * .86f, .1f, Fade(Gold, .35f * a));
        }
    }
    /// <summary>在异象原点附近选择能接住倒影的水面。同一片水只取一处，不跟随观察者。</summary>
    private static void WaterLight(MapSpriteEffects ground, Sky sky, float phase, float t, float opacity)
    {
        var rule = sky.Rule;
        bool sun = sky.Plan.Sun, moon = sky.Plan.Moon, cut = sky.Plan.Occult;
        bool twin = sun && moon && !cut;
        if (!sun && !sky.Plan.Red) return;
        Vector2 anchor = new(sky.Origin.x + .5f, sky.Origin.y + .5f);
        static bool Water(Vector2 p) => World.world.GetTile(FloorToInt(p.x), FloorToInt(p.y))?.Type is { liquid: true, lava: false };
        for (int i = 0; i < 140; i++)
        {
            Vector2 centre = anchor + Orbit(i * 2.4f, Sqrt(i) * 2.3f, 1);
            if (twin && (!Water(centre + Vector2.right * 4) || !Water(centre - Vector2.right * 4))) continue;
            if (!Water(centre) || !Water(centre + Vector2.up * 2) || !Water(centre - Vector2.up * 2)
                || !Water(centre + Vector2.right * 2) || !Water(centre - Vector2.right * 2)) continue;
            float strength = sky.Strength(phase, centre) * opacity;
            if (strength < .01f) return;
            for (int j = 0; j < (twin ? 2 : 1); j++)
            {
                var at = centre + (twin ? new Vector2(2.3f, .59f) * (j == 0 ? -1 : 1) : Vector2.zero);
                bool crescent = twin && j == 1;
                Color hue = !sun ? new Color(1, .23f, .14f) : crescent ? Silver : Gold;
                float r = twin ? 1.85f : 2.14f;
                float along = Vector2.Dot(centre - sky.Center(phase), sky.Direction) / sky.Radius;
                float cover = cut ? Clamp(along * 3.6f, -2, 2) : crescent ? .64f : 2;
                for (int row = -31; row <= 23; row++)
                {
                    float v = row / 13f, y = v * r * .72f;
                    float wave = Sin(t * 2.8f + row * 1.7f);
                    float slide = .22f * wave + .19f * Sin(row * .59f + t * 3.9f);
                    float rim = Sqrt(Max(0, 1 - v * v));
                    var p = at + new Vector2(slide, y);
                    if (!Water(p)) continue;
                    float len = 1.36f + .77f * Sin(row * 8.7f + t * 1.73f);
                    float gain = strength * (.86f + .14f * wave);
                    if (Abs(v) > 1)
                    {
                        if (Abs(cover) > .18f)
                            ground.Add(ThreadInk, p, new Vector2(len, .114f), Fade(hue, gain * .47f * Max(0, 2.1f - Abs(v))), Quaternion.identity);
                        continue;
                    }
                    float a = cover < 0 ? Max(-rim, cover + rim) : -rim;
                    float b = cover < 0 ? rim : Min(rim, cover - rim);
                    if (b - a < .04f) continue;
                    // 按行截断在岸边。波峰偶尔将长反光分开，允许水底纹理透出。
                    float half = (b - a) * r * .5f;
                    var mid = p + Vector2.right * ((a + b) * r * .5f);
                    if (!Water(mid)) continue;
                    if (!Water(mid - Vector2.right * half) || !Water(mid + Vector2.right * half)) half *= .47f;
                    float bright = Max(0, Sin(t * 2.24f + row * 1.82f));
                    ground.Add(ThreadInk, mid, new Vector2(half * (1.71f + .41f * bright), .115f),
                        Fade(Color.Lerp(hue, Color.white, bright * (sun ? .56f : .2f)), gain), Quaternion.identity);
                    if (bright > .84f) ground.Stamp(Shade, mid, .81f, Fade(hue, .55f * gain));
                }
            }
            return;
        }
    }

    /// <summary>日光穿过稀疏的云隙，亮条沿受光方向错开。落在地面底层，保留树冠剪影。</summary>
    private static void Sunbreak(MapSpriteEffects ground, Sky sky, float phase, float t, float opacity)
    {
        var centre = sky.Center(phase);
        var axis = new Vector2(.55f, -.84f);
        float breadth = Min(32, sky.Radius * .44f);
        for (int i = 0; i < 31; i++)
        {
            float k = PixelMotion.Noise(sky.Seed, i);
            float band = Repeat(i * .618f + t * .042f, 1);
            float a = Sin(band * PI) * (.17f + .14f * Cos(t * .54f + i)) * opacity;
            var p = centre + Vector2.Perpendicular(axis) * ((band * 2 - 1) * breadth) + axis * ((k - .5f) * 24);
            float span = 7 + k * 17;
            ground.Add(Shade, p, new Vector2(2 * span, 1.3f + 2.8f * k), Fade(Gold, a), Quaternion.Euler(0, 0, -57));
            Filament(ground, p - axis * span * .54f, p + axis * span * .54f, .22f, Fade(new Color(1, .97f, .71f), a * .78f));
        }
    }
}
