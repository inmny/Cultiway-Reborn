using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Crafting;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>旗首显示已注入的材质。金刃、水涡、青叶、赤焰与岩峰共用同一明暗层次。</summary>
    private static void Aspect(PixelWorldCanvas c, Vector2 p, string material, Ink ink, float r, float time)
    {
        if (r < .5f) return;
        c.Disc(p, r * 1.15f, r * 1.15f, ink.Deep, .21f);
        c.Disc(p, r * .86f, r * .86f, ink.Face, .26f);
        for (int j = 0; j < 3; j++)
        {
            float a = j * PI * 2 / 3 + time;
            var head = Radial(a);
            var edge = Radial(a + 1.72f);
            Sweep(c, p + head * r, p + edge * r, -.35f * r, 1.6f, ink, .87f, time);
        }
        if (material == Earth)
        {
            for (int i = -1; i <= 1; i++)
                EarthSpikeDrawing.Slab(c, p + new Vector2(i * .42f, .49f) * r,
                    r * .69f, r * (i == 0 ? 1.36f : .86f), i * r * .21f, 0, 1);
            return;
        }
        if (material == Water)
        {
            for (int i = 0; i < 3; i++)
            {
                var dir = Radial(i * 2 * PI / 3 - time * 2);
                Sweep(c, p + dir * r * .76f, p, r * .43f, r * .25f, ink, 1, time);
            }
            c.Disc(p, r * .18f, r * .18f, ink.Flash, .96f);
            return;
        }
        for (int n = -1; n <= 1; n++)
        {
            bool blade = material == Metal;
            bool flame = material == Fire;
            float lean = flame ? .24f * Sin(time * 7 + n) : 0;
            var axis = new Vector2(n * (blade ? .42f : .87f) + lean, -1).normalized;
            var side = Vector2.Perpendicular(axis);
            var root = p + Vector2.up * r * .47f;
            float length = r * (1.32f - Abs(n) * .37f + lean);
            float width = (blade ? .146f : .247f) * r;
            var shoulder = root + axis * length * .36f;
            var tip = root + axis * length;
            c.Poly(ink.Deep, 1, root, shoulder + side * (width + 2), tip, shoulder - side * (width + 2));
            c.Poly(ink.Face, 1, root, shoulder + side * width, tip, shoulder - side * width);
            c.Poly(ink.Ridge, 1, root, shoulder - side * width, tip);
            c.Bar(root, tip, 1, ink.Wisp);
            if (blade) c.Bar(shoulder - side * width * 1.42f, shoulder + side * width * 1.42f, 1, ink.Flash);
            if (flame) Shard(c, shoulder, axis * r * .37f, side * width * .54f, ink.Flash, .93f);
        }
    }

    /// <summary>空中收束的光核与放行时的同心震波。近侧遮住光轴，远侧露出暗缘。</summary>
    private static void Corona(PixelWorldCanvas c, Vector2 p, Vector2 axis, float r, float light, float time)
    {
        if (light <= .01f) return;
        var across = Vector2.Perpendicular(axis);
        Vector2 last = p + axis * r * .44f;
        for (int n = 1; n <= 36; n++)
        {
            float a = n * PI / 18;
            var dir = axis * (.44f * Cos(a)) + across * Sin(a);
            var next = p + dir * r;
            float pulse = light * (.71f + .29f * Sin(time * 4 + a * 5));
            c.Bar(last, next, 3.7f, "#bd6e30", pulse);
            c.Bar(last, next, 1.7f, "#fff1a6", light);
            if (n % 3 == 0)
                Shard(c, next, dir * 9, Vector2.Perpendicular(dir) * 3.2f, "#fffac7", pulse);
            last = next;
        }

    }

    /// <summary>同一贯穿带内的色层先合拢，亮芯压住交界，余光分丝散开。两端来自真实作用段。</summary>
    private static void DrawRay(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d, ArrayEcho echo, float age)
    {
        var from = Pixel(echo.From);
        var to = Pixel(echo.Point);
        float t = Clamp01(age / (float)(echo.End - echo.Begin));
        float alpha = 1 - SmoothStep(0, 1, InverseLerp(.42f, 1, t));
        float pulse = 1 - SmoothStep(0, 1, InverseLerp(.035f, .36f, t));
        var axis = (to - from).normalized;
        var side = Vector2.Perpendicular(axis);
        float r = echo.Radius * Density;
        float beam = r * (.74f + .26f * pulse + .05f * Cos(51 * t));
        // 侧光用渐窄的半影贴地，两端留出旗杆，避免投影形成一整块矩形。
        var mid = (from + to) * .5f;
        var shaft = (to - from) * .5f;
        for (int layer = 0; layer < 4; layer++)
        {
            float size = r * (1.03f + .21f * layer);
            var offset = side * size;
            floor.Poly(layer == 3 ? "#514365" : "#ffd68f", (.34f - .06f * layer) * alpha,
                from - offset * .31f, mid - shaft * .59f - offset * .93f, mid - offset,
                mid + shaft * .63f - offset * .91f, to - offset * .23f, to + offset * .23f,
                mid + shaft * .63f + offset * .91f, mid + offset, mid - shaft * .59f + offset * .93f, from + offset * .31f);
        }
        int count = d.Pattern.Steps;
        for (int i = 0; i < count; i++)
        {
            int node = i + 1;
            var ink = d.Colors[i] switch
            {
                Metal => new Ink("#28314b", "#596779", "#9cabc9", "#e9faff", "#e0feff", "#ffffff"),
                Earth => Palette(Yang),
                Wood => new Ink("#103c33", "#186b4b", "#28ca70", "#57f69a", "#a7ff9e", "#edffca"),
                _ => NodeInk(d, node)
            };
            var foot = Pixel(d.Field.Points[node]);
            var stamp = Vector2.Lerp(Pixel(d.Field.Points[0]), foot, .79f);
            if (t < .43f)
            {
                float returnLight = 1 - t / .43f;
                Sweep(floor, stamp, from, 38, 7, ink, returnLight * returnLight, t * 9 + i);
                Aspect(floor, stamp, d.Colors[i], ink, 19 * returnLight, t);
            }
            // 各色在同一束中并行，前后边缘共用透视和脉冲，避免画成五条平行直线。
            float band = (2f * i + 1) / count - 1;
            Vector2 last = from + side * (.32f * beam * band);
            float lastW = .32f * beam;
            for (int n = 1; n <= 26; n++)
            {
                float u = n / 26f;
                float envelope = .32f + .68f * Pow(Max(0, Sin(u * PI)), .52f);
                float flare = .5f + .5f * Sin(14 * u - t * 27 + band);
                float drift = (1 - alpha) * r * (Sin(8 * u + i) + 1.64f * band);
                float w = beam * envelope * (1 + .13f * flare + .07f * Sin(u * 10 - t * 20));
                Vector2 p = Vector2.Lerp(from, to, u) + side * (w * band + drift);
                float half = (w + lastW) * .56f / count;
                sky.Bar(last, p, half + 2.5f, ink.Belly, alpha);
                sky.Bar(last, p, half + .7f, ink.Face, alpha);
                sky.Bar(last, p, half * (.32f + .34f * flare), ink.Ridge, alpha);
                sky.Bar(last, p, .55f + half * .28f * flare, ink.Wisp, alpha);
                // 掠过的碎光顺光轴拉长，远离光芯时散成变窄的丝。
                if (n % 3 == 1)
                {
                    float trail = Repeat(t * 1.97f + PixelMotion.Noise(i * 27, n), 1);
                    var start = Vector2.Lerp(from, to, trail);
                    float outward = (i % 2 == 0 ? -1 : 1) * (1.04f + .71f * PixelMotion.Noise(n, i));
                    var tip = start + side * (outward * r * Sin(PI * trail));
                    float opacity = alpha * Sin(trail * PI);
                    Shard(sky, tip, axis * (17 + 32 * opacity), side * 1.7f, ink.Wisp, opacity);
                }
                last = p;
                lastW = w;
            }
            // 冲开时从两侧抛出各自的碎屑，错时落回地表。
            for (int j = 0; j < 12; j++)
            {
                int seed = i * 97 + j;
                float grain = PixelMotion.Noise(seed, 9);
                float life = Clamp01((t - grain * .19f) / (.57f + .24f * grain));
                float arc = Sin(PI * life);
                if (arc <= .001f) continue;
                var launch = Vector2.Lerp(from, to, PixelMotion.Noise(seed, 14));
                float sign = j % 2 == 0 ? -1 : 1;
                var push = axis * (17 + 29 * grain) + side * sign * r * (.96f + grain * 1.4f);
                var at = launch + push * PixelMotion.EaseOut(life) + Vector2.down * (r * arc);
                var direction = (push + Vector2.down * (r * Cos(PI * life))).normalized;
                Shard(sky, at, direction * (4 + 16 * arc), Vector2.Perpendicular(direction) * 3, ink.Face, arc);
                Shard(sky, at, direction * (3 + 14 * arc), Vector2.Perpendicular(direction) * 1.4f, ink.Flash, arc);
            }
        }
        // 白炽中心只占窄缝，最亮的一瞬沿同一光路扫出。
        Shard(sky, mid, shaft, side * (r * (.045f + .072f * pulse)), "#fffce0", alpha * .84f);
        sky.Bar(from, to, .85f + pulse * .83f, "#ffffff", alpha);
        for (int j = 0; j < 3; j++)
        {
            float u = Clamp01(t * 2.6f - j * .29f);
            if (u <= 0 || u >= 1) continue;
            Corona(sky, Vector2.Lerp(from, to, u), axis, r * (1.2f + .77f * u), Sin(PI * u), t * 5);
        }
        for (int sideIndex = 0; sideIndex < 2; sideIndex++)
        {
            var p = sideIndex == 0 ? from : to;
            for (int k = 0; k < 14; k++)
            {
                float grain = PixelMotion.Noise(sideIndex + 12, k);
                var dir = Radial(k * PI / 7 + grain * .3f);
                var spike = dir * r * (.18f + .67f * grain) * (pulse + .63f);
                Shard(sky, p + spike * .7f, spike, Vector2.Perpendicular(dir) * 3, "#fff1ae", alpha * .83f);
            }
            sky.Disc(p, r * .91f, r * .91f, "#ffce69", alpha * .35f);
            sky.Disc(p, r * (.3f + .24f * pulse), r * (.3f + .24f * pulse), "#fffce3", alpha);
            Shard(sky, p, side * (r * (1.1f + 1.19f * pulse)), axis * 5, "#fff4bb", alpha);
        }
    }
}
