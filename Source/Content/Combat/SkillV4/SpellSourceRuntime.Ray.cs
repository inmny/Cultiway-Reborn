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

    /// <summary>光口由几段随供力收紧的弧构成，中间留给施术者和光锋。</summary>
    private static void Corona(PixelWorldCanvas c, Vector2 p, Vector2 axis, float r, float light, float time)
    {
        if (light <= .01f) return;
        var across = Vector2.Perpendicular(axis);
        for (int n = 0; n < 30; n++)
        {
            if (n % 6 == 5) continue;
            float a = n * PI / 15 + time * 2;
            var start = p + (axis * (.5f * Cos(a)) + across * Sin(a)) * r;
            a += PI / 15;
            var end = p + (axis * (.5f * Cos(a)) + across * Sin(a)) * r;
            c.Bar(start, end, 1.7f, "#aa582b", light);
            c.Bar(start, end, .8f, n % 6 < 2 ? "#ffffda" : "#ffcc6e", light);
        }
    }

    /// <summary>合光保留各行的辨识色。金取银白，土取琥珀，木取青绿，避免亮面同时泛黄。</summary>
    private static Ink Radiance(string material) => material switch
    {
        Metal => new("#313249", "#606581", "#8994c5", "#c0d2fa", "#e6f7ff", "#ffffff"),
        Water => new("#182857", "#144d93", "#2677d1", "#44cee9", "#97ffff", "#e4ffff"),
        Wood => new("#143c32", "#1c7855", "#1daa63", "#48e883", "#aeffc3", "#e3ffe1"),
        Fire => new("#681f36", "#b5352f", "#f43a21", "#ff722e", "#ffd07a", "#ffefbd"),
        Earth => Palette(Yang),
        _ => Palette(material)
    };

    /// <summary>沿同一道光脊铺出有厚薄、有缺口的折光面。主光到达后，余色才从脊线上散开。</summary>
    private static void Strand(PixelWorldCanvas floor, PixelWorldCanvas sky, Vector2 from, Vector2 span,
        Vector2 side, float radius, float band, float t, float alpha, Ink ink)
    {
        int steps = Clamp(CeilToInt(span.magnitude / 8), 14, 44);
        float flash = 1 - SmoothStep(0, 1, InverseLerp(.05f, .49f, t));
        float phase = band * 5.3f;
        float motion = t * 31 + phase;
        var previous = from;
        Vector2 left = from, right = from;
        for (int n = 1; n <= steps; n++)
        {
            float u = n / (float)steps;
            float taper = Sqrt(Max(0, Sin(PI * u)));
            float crest = .5f + .5f * Sin(18 * u - motion);
            float flow = .5f + .5f * Sin(u * 7 - t * 10 + phase);
            float lift = band * (.32f + .26f * flash + .32f * (1 - alpha));
            float ripple = .08f * Sin(u * 11 - motion * .46f) + .035f * Sin(29 * u - motion);
            var at = from + span * u + side * (radius * taper * (lift + ripple));
            float w = (.7f + radius * (.045f + .19f * flow * crest + .054f * flash)) * taper * alpha;
            Vector2 a = at - side * w, b = at + side * w;
            float opacity = alpha * (.52f + .48f * flow);
            // 底色始终在人后，亮片随局部波峰穿到前面，避免五股光各有一圈实线。
            floor.Triangle(left, right, b, ink.Face, opacity);
            floor.Triangle(b, a, left, ink.Face, opacity);
            var layer = crest > .36f ? sky : floor;
            layer.Bar(previous, at, Max(.6f, w * .62f), ink.Ridge, opacity);
            if (crest > .47f)
                layer.Bar(previous, at, Max(.62f, w * .21f), crest > .83f ? ink.Flash : ink.Wisp, alpha);
            left = a;
            right = b;
            previous = at;
        }
    }

    /// <summary>共用实际首尾和半宽。地面标出完整贯穿带，五色汇成一线，散场时先断开亮芯。</summary>
    private static void DrawRay(PixelWorldCanvas floor, PixelWorldCanvas sky, Vector2[] points,
        string[] colors, int count, Vector2 origin, Vector2 target, float width, float t)
    {
        if (origin == target || t >= 1 || count <= 0) return;
        t = Clamp01(t);
        var from = Pixel(origin);
        var to = Pixel(target);
        var span = to - from;
        var axis = span.normalized;
        var side = Vector2.Perpendicular(axis);
        float r = width * Density;
        float alpha = 1 - SmoothStep(0, 1, InverseLerp(.32f, .98f, t));
        float pulse = 1 - SmoothStep(0, 1, InverseLerp(.02f, .27f, t));
        var mid = (to + from) * .5f;
        // 外侧留一段可透视的底影，边线只在爆发之初闪一下。
        // 暗沿跟随光身，不能在余光下面留下完整的菱形底板。
        for (int n = 0; n < 18; n++)
        {
            float f = (n + .5f) / 18;
            float edge = Sin(PI * f) * (.57f + .14f * Sin(f * 16 - t * 24));
            floor.Bar(from + span * (n / 18f), from + span * ((n + 1) / 18f), r * edge,
                "#382746", alpha * .23f);
        }
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var edge = side * (r * sign);
            for (int k = 0; k < 11; k++)
            {
                float f = (k + .5f) / 11f;
                float lit = .5f + .5f * Sin(f * 18 - t * 27);
                Shard(floor, from + span * f + edge, span * .041f, side * (1 + 1.2f * lit),
                    "#ffdd8f", alpha * (.22f + .65f * pulse) * lit);
            }
        }
        for (int i = 0; i < count; i++)
        {
            var ink = Radiance(colors[i]);
            float phase = 2 * PI * i / count;
            if (t < .28f)
            {
                float fading = 1 - t / .28f;
                var stamp = Vector2.Lerp(Pixel(points[0]), Pixel(points[i + 1]), .79f);
                Sweep(floor, stamp, from, Min(23, (stamp - from).magnitude * .41f), 3 * fading, ink, fading, phase);
            }
            // 五行按相生次序到达，向两侧交错铺开，防止中间一行始终藏在亮芯下。
            float band = (i % 2 == 0 ? -1 : 1) * (1 - i / (float)count);
            Strand(floor, sky, from, span, side, r, band, t, alpha, ink);
            // 碎光沿光路滑行，长度和密度不随阵图半径无限增长。
            for (int j = 0; j < 8; j++)
            {
                float key = PixelMotion.Noise(i + 31, j);
                float u = Repeat(key + t * (1.16f + .65f * key), 1);
                float wave = Sin(PI * u);
                float sign = j % 2 == 0 ? 1 : -1;
                var at = from + span * u + side * (r * sign * (.42f + .64f * key) * Sqrt(wave));
                var streak = axis * Min(span.magnitude * Min(u, 1 - u), 5 + (10 + 17 * key) * wave * (1 - t));
                streak += side * (sign * 3 * Cos(PI * u) * wave);
                Shard(sky, at, streak, side * (1.35f + 1.7f * key), ink.Face, alpha * wave);
                Shard(sky, at, streak * .72f, side * 1.1f, ink.Wisp, alpha * wave);
            }
        }

        // 光轴在确认贯穿的那一拍就到达末端，后续流光只表示余势。
        float core = 1 - SmoothStep(0, 1, InverseLerp(.24f, .69f, t));
        if (core <= 0) return;
        float half = (.047f + .064f * pulse) * r;
        Shard(sky, mid, span * .5f, side * (half + 2), "#f3a646", .93f * core);
        Shard(sky, mid, span * .5f, side * half, "#ffed97", core);
        sky.Bar(from, to, .82f + 1.6f * pulse, "#ffffe7", core);
        // 交错的短锋沿光轴扫过，光核中心始终是一条完整的亮线。
        for (int j = 0; j < 9; j++)
        {
            float u = Repeat(j * .618f + t * (1.45f + .16f * j), 1);
            float intensity = Sin(PI * u) * core;
            var at = from + span * u;
            var wing = side * (r * (.13f + .23f * PixelMotion.Noise(j, 8)) * intensity);
            Shard(sky, at, wing, axis * 1.45f, "#fff9cc", intensity);
            Shard(sky, at, span * (.064f * intensity), side * 2.5f, "#ffffff", intensity);
        }
        Corona(sky, from, axis, r * (.32f + .6f * (1 - pulse)), core, t * 5);
        for (int i = 0; i < 2; i++)
        {
            var at = i == 0 ? from : to;
            float extent = Min(26, r * .76f) * (.55f + .58f * pulse);
            Shard(sky, at, side * extent, axis * 3, "#ffcb55", core);
            Shard(sky, at, axis * extent * 1.24f, side * 2.4f, "#fffddc", core);
            sky.Disc(at, 3 + 3 * pulse, 3 + 3 * pulse, "#ffffff", core);
            for (int n = 0; n < count; n++)
            {
                var dir = Radial(n * PI * 2 / count + t * 3);
                float reach = pulse * extent * (.39f + .5f * PixelMotion.Noise(i, n));
                Shard(sky, at + dir * reach, dir * reach, Vector2.Perpendicular(dir) * 1.5f,
                    Radiance(colors[n]).Wisp, pulse);
            }
        }
    }
}
