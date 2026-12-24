using PixelFx;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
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
                Daylight(light, sky, centre, fade);
            if (rule.Draw(Figure.Conjunction) || rule.Has(Gift.Insight) && rule.Draw(Figure.Veil))
                Current(ground, air, light, sky, phase, time, fade);
            if (storm || rain && rule.Draw(Figure.Veil))
            {
                Banks(air, light, sky, phase, time, fade);
                light.Add(centre, sky.Cross, radius, radius * sky.Depth, new Color(.66f, .71f, .85f), fade);
            }
            if (rain) Rain(ground, air, sky, phase, time, fade);
            if (tear)
            {
                // 裂隙悬在影子上方，同一条弯折中线在地面收暗，避免画出真正的地裂。
                float span = radius * (.35f + .5f * Mathf.Sin(phase * Mathf.PI));
                light.Add(centre, sky.Cross, radius, radius * .39f, new Color(.72f, .46f, .82f), fade);
                var hue = new Color(.73f, .45f, 1);
                Fissure(ground, centre, span, time * .32f, new Color(.16f, .08f, .29f), fade * .57f, false, sky.Cross);
                Fissure(air, centre + Vector2.up * 3, span, time * .32f, hue, fade, false, sky.Cross);
                for (int k = 0; k < 68; k++)
                {
                    float u = Mathf.Repeat(k * .618f + time * .6f, 1);
                    float x = PixelMotion.Noise(sky.Seed, k) * 2 - 1;
                    float y = (1 - u) * (1 - u) * 8 * (k % 2 == 0 ? 1 : -1);
                    var at = centre + sky.Cross * (x * span) + sky.Direction * y + Vector2.up * (3 * u);
                    air.Stamp(Star, at, .79f, Fade(hue, Mathf.Sin(u * Mathf.PI) * fade));
                }
            }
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
            light.Add(centre, sky.Direction, r, r, new Color(1.13f, .47f, .58f), fade, .32f);
            light.Add(centre, sky.Cross, r * .61f, r * .48f, new Color(.89f, .8f, .81f), fade);
            return;
        }
        bool dual = rule.Draw(Figure.Moon) && rule.Draw(Figure.Disk);
        if (rule.Draw(Figure.Disk))
            light.Add(centre - sky.Direction * (dual ? r * .42f : 0), sky.Cross, r, r * .78f, new Color(1.53f, 1.19f, .73f), fade, .21f);
        if (rule.Draw(Figure.Moon))
            light.Add(centre + sky.Direction * (dual ? r * .42f : 0), sky.Cross, r, r * sky.Depth, new Color(.64f, .84f, 1.39f), fade, .27f);
    }

    /// <summary>气带沿自己的横轴成片照亮山河。五色汇聚时每束有各自稳定的颜色与波峰。</summary>
    private static void Current(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light,
        Sky sky, float phase, float time, float fade)
    {
        bool stars = sky.Rule.Draw(Figure.Conjunction);
        bool curtains = sky.Rule.Draw(Figure.Veil);
        int count = curtains ? 48 : 5;
        float r = sky.Radius;
        for (int j = 0; j < count; j++)
        {
            float x = (j + .5f) * 2 / count - 1;
            float wave = Mathf.Sin(7 * x + time * .54f);
            float bend = .19f * wave + .09f * Mathf.Sin(x * 14 - time * .48f);
            var at = sky.At(phase, x, bend);
            float peak = fade * (1 - x * x * .73f) * (.81f + .19f * Mathf.Sin(time * 1.3f + x * 12));
            var hue = curtains ? Color.Lerp(new Color(.63f, .43f, 1), stars ? new Color(.16f, 1, .77f) : new Color(1, .72f, .89f), .5f + .5f * wave) : ElementColor(j);
            float w = curtains ? r * .13f : r * .27f;
            var tint = new Color(.55f + hue.r, .55f + hue.g, .55f + hue.b);
            light.Add(at, sky.Direction, w * 2, w, tint, peak * (curtains ? .42f : 1));
            float degrees = sky.Angle * Mathf.Rad2Deg;
            if (curtains)
            {
                float h = (.13f + .043f * Mathf.Sin(j * .61f - time)) * r;
                air.Add(Curtain, at + sky.Direction * (h * .28f), new Vector2(r * .156f, h), Fade(hue, .42f * peak),
                    Quaternion.Euler(0, 0, degrees - 90 + 14 * wave));
                ground.Stamp(Stream, at, w * .7f, Fade(hue, .48f * peak), degrees + 90);
            }
            else
            {
                // 光柱照在地面，保留物体遮挡，远处能看出五处不同的照亮区。
                ground.Add(Shade, at, new Vector2(r * .34f, r * .34f), Fade(hue, .44f * peak), Quaternion.identity);
                for (int k = 0; k < 11; k++)
                {
                    float u = Mathf.Repeat(k * .618f + time * .24f, 1);
                    var p = at + sky.Cross * (w * .21f * Mathf.Sin(k * 4.7f)) + sky.Direction * ((u - .5f) * w * 1.5f);
                    air.Add(Shade, p, new Vector2(w * .48f, w * .037f), Fade(hue, .38f * peak * Mathf.Sin(u * Mathf.PI)), Quaternion.Euler(0, 0, degrees));
                }
            }
            float f = Mathf.Repeat(j * .41f + time * .32f, 1);
            air.Stamp(Star, at + sky.Direction * (w * f), curtains ? .63f : 1.8f, Fade(Color.Lerp(hue, Color.white, .7f), peak * Mathf.Sin(f * Mathf.PI)));
        }
    }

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
                air.Add(Stream, dot, new Vector2(1.36f, .14f), Fade(tint, alpha * .87f), Quaternion.Euler(0, 0, 72));
                if (u < .09f && tile.Type.liquid) ground.Add(Stream, foot, new Vector2(.72f, .14f), Fade(Color.white, alpha), Quaternion.identity);
            }
            else
            {
                air.Stamp(Shade, dot, 1.8f, Fade(tint, alpha * .62f));
                air.Stamp(Star, dot, .62f, Fade(tint, alpha));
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
                Fade(storm ? new Color(.83f, .87f, 1) : Color.white, opacity * (storm ? .72f : .43f)),
                Quaternion.Euler(0, 0, angle + 90 + 21 * Mathf.Sin(i)));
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
        if (rule.Has(Gift.Impact)) return;
        int stride = map ? Mathf.Max(3, Mathf.CeilToInt(span / 70)) : 1;
        int top = Mathf.Min(MapBox.height, Mathf.CeilToInt(eye.y + half + 2));
        int right = Mathf.Min(MapBox.width, Mathf.CeilToInt(eye.x + span + 2));
        int bottom = Mathf.Max(0, (int)(eye.y - half - 3)) / stride * stride;
        int left = Mathf.Max(0, (int)(eye.x - span - 2)) / stride * stride;
        Vector2 origin = sky.Center(phase), direction = sky.Direction, cross = sky.Cross;
        var tint = shade && !eclipse ? new Color(1, .26f, .19f) : heat ? Gold : open ? new Color(.76f, .59f, 1) : new Color(.78f, .92f, 1);
        for (int y = bottom; y < top; y += stride)
            for (int x = left; x < right; x += stride)
            {
                var tile = World.world.GetTile(x, y);
                int seed = (x * 7639 ^ y * 2371) & 65535;
                bool house = !map && tile.building is { } b && b.current_tile == tile && b.asset.city_building;
                if (!house && seed % 7 != 0) continue;
                var p = new Vector2(x + .5f, y + .5f);
                float strength = sky.StrengthAt(p - origin, cross, direction) * fade;
                if (strength < .01f) continue;
                if (house && shade)
                {
                    float night = Mathf.SmoothStep(0, 1, (strength - .68f) * 4);
                    if (night <= .03f) continue;
                    float glow = night * (.9f + .1f * Mathf.Sin(t * 6 + seed));
                    air.Stamp(Shade, p, 3.4f, Fade(new Color(1, .51f, .09f), glow * .42f));
                    air.Stamp(Star, p, .56f, Fade(Gold, glow));
                }
                else if (tile.Type.liquid && !tile.Type.lava)
                {
                    float intensity = Mathf.Max(0, Mathf.Sin(t * 2 + seed + y * .4f));
                    float rim = eclipse ? Mathf.Clamp01(1 - Mathf.Abs(strength - .57f) * 3) : strength;
                    if (intensity * rim > .02f)
                        ground.Add(Stream, p, new Vector2(1.12f, .19f), Fade(tint, rim * intensity), Quaternion.identity);
                    if (heat && !map && seed % 3 == 0)
                    {
                        float u = Mathf.Repeat(t * .68f + seed * .71f, 1);
                        air.Stamp(Shade, p + new Vector2(.32f * u, u * 1.62f), .63f + u, Fade(Color.white, strength * Mathf.Sin(u * Mathf.PI) * .33f));
                    }
                }
                else if (!map && tile.building?.asset.flora == true && (wet || rule.Has(Gift.Growth)))
                {
                    float a = Mathf.Max(0, Mathf.Sin(t * 2 + seed));
                    air.Stamp(Star, p + Vector2.up * 1.3f, .38f, Fade(wet ? Color.white : Gold, strength * a));
                }
            }
    }
}
