using PixelFx;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static UnityEngine.Mathf;
using static Cultiway.Content.Visuals.CultivationInk;

namespace Cultiway.Content.Visuals;

internal static partial class OmenDrawing
{
    /// <summary>同一组世界坐标同时驱动光场、地物和空中画稿。镜头只裁去不可见细节。</summary>
    internal static void Weather(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light,
        OpportunityWorld world, bool map)
    {
        double now = World.world.getCurWorldTime();
        float time = (float)(now % 4096);
        double month = OpportunityWorld.SkyTime;
        foreach (var sky in world.Skies)
        {
            var rule = sky.Rule;
            float phase = Mathf.Clamp01((float)((month - sky.Start) / rule.Months));
            float fade = Mathf.SmoothStep(0, 1, Mathf.Min(phase, 1 - phase) * 9);
            Vector2 centre = sky.Center(phase);
            float radius = sky.Radius;
            if (!SpatialVisualEffects.IsRelevant(centre, radius * 1.38f + 40, true)) continue;
            bool tear = rule.Draw(Figure.Cut) && !rule.Draw(Figure.Disk);
            bool storm = rule.Draw(Figure.Fork) && !tear;
            bool meteor = rule.Draw(Figure.Streak);
            bool rain = rule.Draw(Figure.Rain) && !meteor;

            if (meteor)
            {
                // 高空掠过的碎星只留冷辉和曳光，不向地面补造落点。
                light.Add(centre, sky.Cross, radius, radius * sky.Depth, new Color(.87f, .88f, 1.12f), fade);
                for (int i = 0; i < 22; i++)
                {
                    float f = Mathf.Repeat(time * .63f + PixelMotion.Noise(sky.Seed, i), 1);
                    float tail = Mathf.Sin(f * Mathf.PI) * fade;
                    var at = sky.At(phase, .8f * Mathf.Cos(i * 2.4f), .78f * Mathf.Sin(i * 9.3f)) + new Vector2(13, -9) * (f - .5f);
                    air.Add(Stream, at, new Vector2(4.6f, .15f), Fade(Gold, .64f * tail), Quaternion.Euler(0, 0, -35));
                    air.Stamp(Shade, at + new Vector2(1.6f, -1.12f), .86f, Fade(Gold, .73f * tail));
                }
            }
            if (rule.Draw(Figure.Disk | Figure.Moon))
            {
                Daylight(light, sky, centre, fade);
                WaterLight(ground, sky, phase, time, fade);
                if (rule.Draw(Figure.Disk) && !rule.Draw(Figure.Cut))
                    Sunbreak(ground, sky, phase, time, fade * (rule.Draw(Figure.Moon) ? .52f : 1));
            }
            if (rule.Draw(Figure.Conjunction) && !rule.Draw(Figure.Veil))
                Converge(ground, air, light, sky, phase, time, fade);
            else if (rule.Has(Gift.Insight) && rule.Draw(Figure.Veil))
                Current(ground, air, light, sky, phase, time, fade);
            if (storm || rain && rule.Draw(Figure.Veil))
            {
                Banks(air, light, sky, phase, time, fade);
                light.Add(centre, sky.Cross, radius, radius * sky.Depth, new Color(.66f, .71f, .85f), fade);
            }
            if (rain) Rain(ground, air, sky, phase, time, fade);
            if (tear) Rift(ground, air, light, sky, centre, phase, time, fade);
            if (storm || meteor)
            {
                // 季节由日历推进，短时俯冲和放电不随玩家的长日历变成慢动作。
                float lead = meteor ? 1.2f : .5f;
                int count = sky.Count;
                for (int j = sky.Hits; j < count; j++)
                {
                    double left = sky.SecondsUntil(j, month);
                    if (left > lead) break;
                    float u = Mathf.Clamp01(1 - (float)(left / lead));
                    Vector2 target = sky.Landing(j);
                    if (meteor) Meteor(ground, air, light, target, sky.Seed + j + 1, u);
                    if (!storm) continue;
                    var top = SourceAbove(target, sky.Seed + j + 1);
                    air.Stamp(StormBanks[((sky.Seed + j + 1) & int.MaxValue) % 3], top, 12, Fade(Color.white, Mathf.Sqrt(u) * .71f));
                    air.Stamp(Shade, top, 9, Fade(new Color(.61f, .75f, 1), .66f * u * u));
                }
            }
            Shore(ground, air, sky, phase, time, fade, map);
        }
        Echoes(ground, air, light, world);
    }

    /// <summary>日月改变受光，屋灯随影区出现。两路光以相反的入射方向扫过同一片地形。</summary>
    private static void Daylight(WorldIllumination light, Sky sky, Vector2 centre, float fade)
    {
        var rule = sky.Rule;
        float r = sky.Radius;
        if (rule.Draw(Figure.Disk) && rule.Draw(Figure.Cut))
        {
            light.Add(centre, sky.Direction, r, r, new Color(.51f, .61f, .81f), fade);
            light.Add(centre, sky.Direction, r * .49f, r * .49f, new Color(.76f, .72f, .72f), fade, .35f);
            return;
        }
        if (rule.Has(Gift.Dirty))
        {
            light.Add(centre, sky.Direction, r, r, new Color(1.01f, .72f, .76f), fade, .32f);
            light.Add(centre, sky.Cross, r * .61f, r * .48f, new Color(.94f, .79f, .82f), fade);
            return;
        }
        bool dual = rule.Draw(Figure.Moon) && rule.Draw(Figure.Disk);
        if (rule.Draw(Figure.Disk))
            light.Add(centre - sky.Direction * (dual ? r * .42f : 0), sky.Cross, r, r * .78f, new Color(1.39f, 1.16f, .77f), fade, .21f);
        if (rule.Draw(Figure.Moon))
            light.Add(centre + sky.Direction * (dual ? r * .42f : 0), sky.Cross, r, r * sky.Depth, new Color(.64f, .84f, 1.39f), fade, .27f);
    }

    /// <summary>高处逆风折返成帘，低处沿风向分成有卷首的薄雾。两者都给下方地形留出空隙。</summary>
    private static void Current(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light,
        Sky sky, float phase, float time, float fade)
    {
        Vector2 centre = sky.Center(phase), along = sky.Direction, across = sky.Cross;
        float r = sky.Radius;
        if (!sky.Rule.Draw(Figure.Conjunction))
        {
            light.Add(centre, across, r, r * sky.Depth, new Color(1.14f, .91f, 1.44f), fade);
            // 长风沿同一个方向穿林，远近两股速度不同。越过树木的只有薄薄一层亮丝。
            for (int k = 0; k < 19; k++)
            {
                float seed = PixelMotion.Noise(sky.Seed, k);
                float x = (k - 9 + .61f * (seed - .5f)) / 10f;
                float size = (1.4f + 2.6f * seed) * Sqrt(1 - x * x);
                Vector2 at = centre + across * (x * r);
                float reach = r * sky.Depth * .93f * Sqrt(1 - x * x);
                if (!SpatialVisualEffects.IsRelevant(at, reach + size * 3, true)) continue;
                var hue = Color.Lerp(new Color(.64f, .28f, .94f), new Color(1, .68f, .89f), seed);
                Vector2 last = at;
                for (int i = 0; i <= 68; i++)
                {
                    float u = i / 68f;
                    float spin = u * 17 + seed * 45 - time * .56f;
                    float twist = Sin(spin) + .32f * Sin(spin * 2.35f + seed * 4);
                    float moving = .5f + .5f * Sin(spin * 1.5f - time * .9f);
                    Vector2 p = at + along * ((2 * u - 1) * reach) + across * (size * twist * .62f);
                    float alpha = Sin(u * PI) * fade * (.26f + .63f * moving);
                    if (i > 0)
                    {
                        ground.Add(Shade, p, new Vector2(size * 3.8f, size * 1.53f), Fade(hue, alpha * .19f), Quaternion.Euler(0, 0, sky.Angle * Rad2Deg));
                        Filament(ground, last, p, .57f * size, Fade(hue, .6f * alpha));
                        Filament(ground, last, p, .095f * size, Fade(new Color(1, .81f, 1), alpha * .8f));
                        if (moving > .55f)
                        {
                            var shift = across * (size * .24f);
                            Filament(air, last + shift, p + shift, .14f, Fade(Gold, alpha * (moving - .55f)));
                        }
                    }
                    last = p;
                }
            }
            return;
        }

        // 帘底是一条连续折线。亮峰沿折线游走，帘丝保持在同一条法线方向，不能拼出一排贴片。
        light.Add(centre, across, r, r * .77f, new Color(.53f, .66f, 1.03f), fade);
        int steps = Clamp(CeilToInt(r * 3), 128, 512);
        for (int strand = 0; strand < 2; strand++)
        {
            Vector2 previous = centre;
            float f = strand == 0 ? 1 : .58f;
            for (int k = 0; k <= steps; k++)
            {
                float x = k * 2f / steps - 1;
                float wave = Sin(x * 11 + time * .49f + strand * .93f);
                float fold = Sin(x * 26 - time * .78f);
                float arch = .133f * wave + .036f * fold + .19f * strand - .087f;
                Vector2 foot = centre + across * (x * r) + along * (arch * r * sky.Depth);
                float pulse = .5f + .5f * Cos(x * 18 - time * 1.4f);
                float alpha = fade * (1 - x * x) * f;
                float h = Min(22, r * .183f) * (.49f + .31f * pulse + .24f * PixelMotion.Noise(sky.Seed, k));
                var hue = Color.Lerp(new Color(.10f, 1, .58f), new Color(.65f, .39f, 1), .43f + .41f * wave);
                if (k % 12 == 0) light.Add(foot, along, r * .131f, r * .085f, Color.white + hue, .57f * alpha);
                if (k > 0)
                {
                    Filament(air, previous, foot, .51f, Fade(hue, alpha * .86f));
                    Filament(air, previous, foot, .165f, Fade(Color.white, alpha * (.54f + .45f * pulse)));
                }
                float w = 2 * r / steps;
                air.Add(Curtain, foot + new Vector2(.31f, .95f) * h * .5f, new Vector2(w * 2.65f, h), Fade(hue, alpha * .87f), Quaternion.Euler(0, 0, -18));
                if (k % 3 == 0)
                    Filament(air, foot, foot + new Vector2(.31f, .95f) * (h * .71f), .16f, Fade(Silver, alpha * .74f * pulse));
                previous = foot;
            }
        }
    }

    /// <summary>数处撕口先后张开。边缘、暗腹和流入的星屑取用同一条局部中线。</summary>
    private static void Rift(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light, Sky sky,
        Vector2 centre, float phase, float t, float opacity)
    {
        Vector2 axis = sky.Cross, normal = sky.Direction;
        float r = sky.Radius;
        float extent = r * (.33f + .49f * Sin(phase * PI));
        float opening = SmoothStep(0, 1, Min(phase, 1 - phase) * 3.8f);
        light.Add(centre, axis, r, r * .39f, new Color(.65f, .48f, .85f), opacity);
        var indigo = new Color(.065f, .038f, .14f);
        var lilac = new Color(.72f, .45f, 1);
        int steps = Clamp(CeilToInt(extent * 3.4f), 44, 208);
        var last = centre;
        float oldWidth = 0;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float ridge = Sin(PI * u);
            // 断层的转折点跟随世界种子，张合只移动裂口两侧。
            float knot = u * 32;
            int segment = FloorToInt(knot);
            float fracture = Lerp(PixelMotion.Noise(sky.Seed, segment), PixelMotion.Noise(sky.Seed, segment + 1), knot - segment) - .5f;
            float offset = ridge * (Sin(u * 16 + sky.Seed % 34) * .074f + .027f * Sin(u * 43 + t * .29f) + .062f * fracture);
            Vector2 foot = centre + axis * (extent * (2 * u - 1)) + normal * (extent * offset);
            Vector2 at = foot + Vector2.up * 3;
            float peak = .5f + .5f * Sin(21 * u + 1.34f * t);
            float gap = ridge * (.08f + opening * (.31f + 1.46f * peak * peak + .14f * Sin(u * 62)));
            if (i > 0)
            {
                ground.Stamp(Shade, foot, 3 + gap * 2.6f, Fade(indigo, ridge * opacity * .34f));
                Filament(air, at - normal * gap, at + normal * gap, extent * 3.7f / steps, Fade(indigo, opacity));
                if (i % 3 == 0)
                {
                    float depth = Repeat(i * .713f + t * .16f, 1);
                    air.Stamp(Star, at + normal * ((depth * 2 - 1) * gap), .27f + peak * .31f, Fade(Silver, Sin(depth * PI) * opacity));
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 a = last + normal * (side * oldWidth), b = at + normal * (side * gap);
                    var h = side > 0 ? lilac : Silver;
                    if (peak > .51f) air.Stamp(Shade, b, 1.2f, Fade(h, opacity * (peak - .51f) * .72f));
                    Filament(air, a, b, .55f, Fade(h, .49f * opacity));
                    Filament(air, a, b, .16f, Fade(Color.Lerp(h, Color.white, peak), opacity));
                    if (PixelMotion.Noise(sky.Seed + side * 21, i) < .082f)
                    {
                        Vector2 spur = b + normal * (side * ridge * (1 + peak * 1.7f)) - axis * 1.6f;
                        Filament(air, b, spur, .19f, Fade(h, opacity));
                        Filament(air, spur, spur + normal * side - axis * 2, .09f, Fade(h, .6f * opacity));
                    }
                }
                if (i % 2 == 0)
                {
                    float f = Repeat(i * .739f + t * .47f, 1);
                    float side = i % 4 == 0 ? -1 : 1;
                    Vector2 pos = at + normal * side * (gap + 9 * (1 - f) * (1 - f)) + axis * (1 - f);
                    float strength = opacity * Sin(f * PI) * ridge;
                    Filament(air, pos, pos + normal * side * (1 - f), .15f, Fade(lilac, strength));
                    air.Stamp(Star, pos, .63f, Fade(Color.white, strength));
                }
            }
            last = at;
            oldWidth = gap;
        }
    }

    /// <summary>云中放电只在云瓣之间游走，不连到地面。末端的真实落雷单独读接触回执。</summary>
    private static void SheetLightning(MapSpriteEffects air, Vector2 centre, float radius, int seed, float time, float opacity)
    {
        float cycle = time * .54f + PixelMotion.Noise(seed, 3);
        float f = Repeat(cycle, 1);
        if (f > .22f) return;
        float brightness = opacity * Sin(f * PI / .22f);
        var tint = new Color(.63f, .78f, 1);
        int stroke = seed + FloorToInt(cycle);
        var axis = Orbit(PixelMotion.Noise(stroke, 1) * 6.28f, 1, 1);
        air.Stamp(Shade, centre, radius * 1.4f, Fade(tint, brightness * .48f));
        Vector2 p = centre - axis * radius * .55f;
        for (int i = 1; i <= 13; i++)
        {
            float u = i / 13f;
            float a = brightness * Clamp01(2.4f - Abs(u - f * 6) * 4);
            var q = centre + axis * ((u - .5f) * radius) + Vector2.Perpendicular(axis) * ((PixelMotion.Noise(stroke, i) - .5f) * radius * .23f);
            Filament(air, p, q, .51f, Fade(tint, a * .62f));
            Filament(air, p, q, .139f, Fade(Color.white, a));
            if (i % 4 == 0) Filament(air, p, p - Vector2.Perpendicular(axis) * radius * .25f, .109f, Fade(tint, a));
            p = q;
        }
    }

    /// <summary>露珠在下缘聚成暖色，向上收尖。</summary>
    private static readonly PixelImage Drop = Ink("...3...", "...4...", "..343..", "..444..", ".34443.", ".44444.", ".34443.", "..333..");

    /// <summary>雨丝与落水点共用世界锚。屋顶或树冠截住雨滴时省去穿过它的下段。</summary>
    private static void Rain(MapSpriteEffects ground, MapSpriteEffects air, Sky sky, float phase, float t, float fade)
    {
        bool mist = sky.Rule.Has(Gift.Wet);
        Color tint = mist ? new Color(.69f, .87f, 1) : Gold;
        int count = mist ? 920 : 440;
        Vector2 centre = sky.Center(phase);
        var forward = sky.Direction;
        var across = sky.Cross;
        for (int i = 0; i < count; i++)
        {
            float angle = 2.4f * i + sky.Angle + PixelMotion.Noise(sky.Seed, -i) * .14f;
            float u = Mathf.Repeat(PixelMotion.Noise(sky.Seed, i) - t * (mist ? 1.91f : .67f), 1);
            float radius = Mathf.Sqrt((i + .5f) / count);
            var foot = centre + (across * Mathf.Cos(angle) + forward * (Mathf.Sin(angle) * sky.Depth)) * (radius * sky.Radius);
            var tile = World.world.GetTile(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y));
            if (tile == null) continue;
            float alpha = fade * (1 - radius * radius * .63f);
            float y = u * 7;
            if (tile.hasBuilding() && y < 1.58f) continue;
            var dot = foot + new Vector2(y * .32f, y);
            if (mist)
            {
                float wind = .26f + .11f * Sin(t * 2 + foot.y * .15f);
                var end = dot + new Vector2(wind, 1) * (.75f + .8f * PixelMotion.Noise(sky.Seed, i + 7));
                Filament(air, dot, end, .103f, Fade(tint, alpha * .81f));
                if (u < .09f && tile.Type.liquid) ground.Add(Stream, foot, new Vector2(.72f, .14f), Fade(Color.white, alpha), Quaternion.identity);
            }
            else
            {
                air.Stamp(Shade, dot, 1.8f, Fade(tint, alpha * .62f));
                float power = alpha * Clamp01((1 - u) * 4);
                Filament(air, dot, dot + new Vector2(.26f, .84f), .16f, Fade(tint, power));
                air.Stamp(Drop, dot, .46f, Fade(Gold, power), -15);
                if (u < .15f)
                {
                    float age = 1 - u / .15f;
                    for (int k = 0; k < 3; k++)
                    {
                        var fleck = foot + Orbit(k * 2.1f, age * .77f, .54f) + Vector2.up * (age * (1 - age) * 1.44f);
                        air.Stamp(Star, fleck, .35f, Fade(Gold, power * (1 - age)));
                    }
                }
            }
        }
    }

    /// <summary>每颗流星取同一条有高度的轨迹。飞行、地面投影和碎火都收在已经选中的那一格。</summary>
    private static void Meteor(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light,
        Vector2 target, int seed, float u)
    {
        var slope = new Vector2(14 + PixelMotion.Noise(seed, 0) * 9, -8 - PixelMotion.Noise(seed, 1) * 7);
        Vector2 foot = target - slope * (1 - u);
        float height = 11 * (1 - u * u);
        Vector2 head = foot + Vector2.up * height;
        float glow = Mathf.SmoothStep(0, 1, u * 4);
        Color amber = new(1, .45f, .095f);
        light.Add(foot, Vector2.right, 7, 7, new Color(1.82f, 1.27f, .95f), glow * u);
        var shadow = new PixelShadow(new Vector3(foot.x, foot.y, height), slope, 1.55f, .78f, glow, PixelShadow.Outline.Round);
        var mark = shadow.Project();
        ground.Add(mark.Image, mark.Centre, mark.Size, mark.Tint, mark.Rotation);
        for (int k = 20; k > 0; k--)
        {
            float v = k * .05f, prev = u - v * .43f;
            if (prev < 0) continue;
            var trail = target - slope * (1 - prev) + Vector2.up * (11 * (1 - prev * prev));
            var spark = trail + new Vector2(PixelMotion.Noise(seed, k) - .5f, PixelMotion.Noise(seed, -k) - .5f) * v * 2.5f;
            air.Stamp(Shade, trail, 3.3f + v, Fade(new Color(.37f, .12f, .06f), glow * .34f * (1 - v)));
            if (k > 9)
                air.Stamp(Shade, spark + Vector2.up * (v * .7f), 2.8f * v, Fade(new Color(.22f, .17f, .24f), glow * .36f * (1 - v)));
            air.Stamp(Star, spark, .27f + .48f * (1 - v), Fade(Gold, (1 - v) * glow));
            air.Stamp(Shade, trail, (1 - v) * 1.7f, Fade(Color.Lerp(Color.white, amber, v * 2), glow));
        }
        air.Stamp(Shade, head, 7.6f, Fade(amber, .79f * glow));
        air.Stamp(Cinder, head, 2.46f, Fade(Color.white, glow), seed % 360 + u * 110);
    }

    /// <summary>接触闪光消退后只在真正产生矿物的位置溅起石屑。</summary>
    private static void Impact(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light, in SkyContact hit, float age)
    {
        Vector2 p = hit.Foot;
        float flash = Mathf.Clamp01(1 - age * 3);
        bool wet = (hit.Result & Trace.Water) != 0;
        bool mined = (hit.Result & Trace.Ore) != 0;
        var tone = wet ? new Color(.7f, .9f, 1) : Gold;
        if (wet) Ripples(ground, p, tone, age);
        light.Add(p, Vector2.right, 9, 9, new Color(2, 1.6f, 1.18f), flash);
        air.Stamp(Shade, p, 8.5f, Fade(tone, flash));
        air.Stamp(Shade, p, 2.4f, Fade(Color.white, flash));
        if (!wet && !mined) return;
        for (int k = 0; k < 18; k++)
        {
            float u = age * (1.2f + PixelMotion.Noise(hit.Seed, k));
            if (u >= 1) continue;
            var at = p + Orbit(k * 2.4f, u * (1.8f + PixelMotion.Noise(hit.Seed, -k) * 2.7f), .72f);
            var pos = at + Vector2.up * (u * (1 - u) * 9);
            ground.Stamp(Shade, at, .71f, Fade(Color.black, .34f * (1 - u)));
            air.Stamp(wet ? Star : Pill, pos, .29f + .37f * (1 - u), Fade(Color.Lerp(tone, wet ? tone : new Color(.59f, .34f, .23f), u * 2), 1 - u * u), k * 15 + u * 330);
        }
    }

    /// <summary>沿风带铺开有间隙的云团，云腹和地上半影使用同一组位置和朝向。</summary>
    private static void Banks(MapSpriteEffects air, WorldIllumination light, Sky sky, float phase, float t, float opacity)
    {
        bool storm = sky.Rule.Draw(Figure.Fork);
        float radius = sky.Radius;
        float angle = sky.Angle * Mathf.Rad2Deg;
        for (int i = 0; i < 26; i++)
        {
            float seed = sky.Seed % 997 + i * 2.4f;
            float r = Mathf.Sqrt((i + .5f) / 26);
            float x = Mathf.Cos(seed) * r * .92f;
            float y = Mathf.Sin(seed) * r * .77f + .06f * Mathf.Sin(t * .46f + seed);
            Vector2 foot = sky.At(phase, x, y);
            float width = Mathf.Min(21, radius * .29f) * (1 + .29f * Mathf.Sin(i * 6.94f + phase * 3));
            float height = 2.6f + (i % 5) * .55f;
            Vector2 top = foot + new Vector2(-height * .47f, height);
            light.Add(foot, sky.Cross, width * .76f, width * .51f, new Color(.54f, .59f, .70f),
                opacity * (storm ? .52f : .32f));
            air.Add(StormBanks[i % StormBanks.Length], top, new Vector2(width, width * .72f),
                Fade(storm ? new Color(.8f, .86f, 1) : new Color(1, 1, 1), opacity * (storm ? .65f : .28f)),
                Quaternion.Euler(0, 0, angle + 90 + 21 * Mathf.Sin(i)));
            if (storm && i % 3 == 0)
                SheetLightning(air, top, width * .64f, sky.Seed + i, t, opacity);
        }
    }

    /// <summary>云内亮起的先兆与后续放电共用空间挂点，通道两端分别落在云腹和真实格心。</summary>
    private static Vector2 SourceAbove(Vector2 p, int seed) =>
        p + new Vector2(Mathf.Sin(seed % 631 * 2.4f) * 4 - 1.9f, 5.8f + 1.6f * Mathf.Cos(seed % 943));

    /// <summary>短时回执可跨过最后一拍，暂停时年龄不变。</summary>
    private static void Echoes(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light, OpportunityWorld world)
    {
        double now = World.world.getCurWorldTime();
        foreach (var hit in world.Contacts)
        {
            if (hit.Rule == null) continue;
            float age = (float)(now - hit.Time);
            if (age < 0 || age > 1.25f) continue;
            var p = hit.Foot;
            if ((hit.Result & (Trace.Quenched | Trace.Fed)) != 0)
            {
                bool steam = (hit.Result & Trace.Quenched) != 0;
                float u = age * .8f;
                float a = Mathf.Sin(u * Mathf.PI);
                var dot = p + new Vector2(Mathf.Sin(hit.Seed + u * 4) * .32f, u * 2.4f);
                air.Stamp(Shade, dot, steam ? 1.9f : 2.6f, Fade(steam ? Color.white : Gold, a * .54f));
                if (!steam) air.Stamp(Star, dot, .75f, Fade(Gold, a));
                continue;
            }
            if (hit.Rule.Has(Gift.Wet) && (hit.Result & Trace.Water) != 0) Ripples(ground, p, Color.white, age);
            if (hit.Rule.Has(Gift.Impact)) Impact(ground, air, light, hit, age);
            if ((hit.Result & Trace.Bolt) != 0)
            {
                Vector2 top = SourceAbove(p, hit.Seed), path = top - p;
                float flash = Mathf.Clamp01(1 - age * 2.8f);
                flash *= .65f + .35f * Mathf.Cos(age * 45);
                var ice = new Color(.56f, .74f, 1);
                if (flash > 0)
                {
                    light.Add(p, Vector2.right, 17, 17, new Color(2, 2.28f, 2.65f), flash);
                    air.Stamp(StormBanks[(hit.Seed & int.MaxValue) % 3], top, 12, Fade(Color.white, .71f * Mathf.Clamp01(1 - age * 2.8f)));
                    air.Stamp(Shade, top, 12, Fade(ice, flash * .8f));
                    Fissure(air, (top + p) * .5f, path.magnitude * .5f, hit.Seed % 257 + age, ice, flash, true, path.normalized);
                    air.Stamp(Shade, p, 2.4f, Fade(Color.white, flash));
                }
                if ((hit.Result & Trace.Water) != 0) Ripples(ground, p, ice, age);
            }
        }
    }

    /// <summary>水面波纹由短弧组成，保留原版水面底色。</summary>
    private static void Ripples(MapSpriteEffects ground, Vector2 p, Color color, float age)
    {
        for (int i = 0; i < 3; i++)
        {
            float u = age - i * .13f;
            if (u <= 0 || u >= 1) continue;
            Arc(ground, p, .21f + Mathf.Sqrt(u) * 2.7f, .66f, i * 2.4f, 4.6f, 22, .32f * (1 - u * .7f), Fade(color, .85f * (1 - u)));
        }
    }

    /// <summary>只从镜头内稀疏读取可见水面和真实房屋，房屋按脚点去重。</summary>
    private static void Shore(MapSpriteEffects ground, MapSpriteEffects air, Sky sky, float phase, float t, float fade, bool map)
    {
        var camera = World.world.camera;
        Vector2 eye = camera.transform.position;
        float half = camera.orthographicSize;
        float span = half * camera.aspect;
        var rule = sky.Rule;
        bool shade = rule.Has(Gift.Dirty);
        bool wet = rule.Has(Gift.Wet);
        bool open = rule.Has(Gift.Opening);
        bool heat = rule.Has(Gift.Hot);
        bool eclipse = rule.Draw(Figure.Disk) && rule.Draw(Figure.Cut);
        bool twin = rule.Draw(Figure.Disk) && rule.Draw(Figure.Moon) && !eclipse;
        bool red = shade && !eclipse;
        if (rule.Has(Gift.Impact)) return;
        int stride = map ? Mathf.Max(3, Mathf.CeilToInt(span / 70)) : 1;
        int top = Mathf.Min(MapBox.height, Mathf.CeilToInt(eye.y + half + 7));
        int right = Mathf.Min(MapBox.width, Mathf.CeilToInt(eye.x + span + 7));
        int bottom = Mathf.Max(0, (int)(eye.y - half - 7)) / stride * stride;
        int left = Mathf.Max(0, (int)(eye.x - span - 7)) / stride * stride;
        Vector2 origin = sky.Center(phase), direction = sky.Direction, cross = sky.Cross;
        float r = sky.Radius;
        var tint = red ? Vermilion : heat ? Gold : open ? new Color(.76f, .59f, 1) : Silver;
        for (int y = bottom; y < top; y += stride)
            for (int x = left; x < right; x += stride)
            {
                var tile = World.world.GetTile(x, y);
                int seed = (x * 7639 ^ y * 2371) & 65535;
                var b = tile.building;
                bool rooted = !map && b != null && b.current_tile == tile;
                bool house = rooted && b.asset.city_building;
                bool tree = rooted && b.asset.flora;
                bool water = tile.Type.liquid && !tile.Type.lava;
                if (!house && !tree && !(water && !map) && seed % 7 != 0) continue;
                var p = new Vector2(x + .5f, y + .5f);
                var delta = p - origin;
                float strength = sky.StrengthAt(delta, cross, direction) * fade;
                if (strength < .01f) continue;
                float distance = delta.magnitude / r;
                float dark = eclipse ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.54f, .25f, distance)) * fade : 0;
                if (twin && (house || tree)) TwoShadows(ground, b, p, direction, phase, strength);
                if (tree && eclipse && dark > .08f && dark < .92f)
                {
                    float glow = 2.7f * dark * (1 - dark);
                    Pinhole(ground, p + new Vector2(.78f, -.48f), Vector2.Dot(direction, delta) < 0 ? 1 : -1, glow);
                }
                if (house && shade)
                {
                    float night = eclipse ? dark : Mathf.SmoothStep(0, 1, (strength - .68f) * 4);
                    if (night <= .03f) continue;
                    float glow = night * (.9f + .1f * Mathf.Sin(t * 6 + seed));
                    air.Stamp(Shade, p, 3.1f, Fade(new Color(1, .51f, .09f), glow * .38f));
                    air.Add(ThreadInk, p, new Vector2(.32f, .19f), Fade(Gold, glow), Quaternion.Euler(0, 0, 90));
                }
                if (water)
                {
                    if (twin) Reflection(ground, p, seed, origin, t, strength, Mathf.Min(12, r * .14f), Gold, -1, 0);
                    float power = eclipse ? strength * (1 - dark) : strength;
                    Reflection(ground, p, seed, origin, t, power, Mathf.Min(12, r * .14f), tint, twin ? 1 : 0, dark);
                    if (wet && seed % 8 == 0 && !map)
                    {
                        float u = Mathf.Repeat(t * 1.7f + seed * .713f, 1);
                        if (u < .5f) Arc(ground, p, u * 1.2f, .56f, seed, 5.8f, 11, .21f, Fade(Silver, (1 - 2 * u) * strength));
                    }
                }
                else if (tree && (wet || rule.Has(Gift.Growth)))
                {
                    float a = Mathf.Max(0, Mathf.Sin(t * 2 + seed));
                    air.Stamp(Star, p + Vector2.up * 1.3f, .38f, Fade(wet ? Color.white : Gold, strength * a));
                }
                if (!map && (red && tree || heat && !house && seed % 3 == 0))
                    Updraft(ground, air, p, seed, t, strength, red, water);
            }
    }
}
