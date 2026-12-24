using Cultiway.Content.Crafting;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>由实际旗脚向内卷入。渐变的带宽与移动的亮脊标出每一股流向。</summary>
    private static void Spiral(PixelWorldCanvas c, Vector2 source, Vector2 sink, Ink ink,
        float travel, float twist, float width, float opacity)
    {
        Vector2 delta = source - sink;
        float angle = Atan2(delta.y, delta.x);
        float length = delta.magnitude;
        Vector2 last = source;
        for (int n = 1; n <= 28; n++)
        {
            float u = n / 28f;
            float ridge = Clamp01(1 - Abs(u - travel) * 3.7f);
            float arc = angle + twist * u * (.45f + u);
            var p = sink + Radial(arc) * (length * (1 - u));
            float span = width * (.16f + Sin(u * PI) * (.47f + .55f * ridge));
            c.Bar(last, p, span + 2, ink.Deep, .38f * opacity);
            c.Bar(last, p, span, ink.Face, .76f * opacity);
            c.Bar(last, p, span * .56f, ink.Ridge, opacity);
            c.Bar(last, p, span * (.13f + ridge * .24f), ink.Flash, (.53f + ridge * .47f) * opacity);
            if (ridge > .4f && n % 3 == 0)
            {
                var outwards = Radial(arc);
                Shard(c, p + outwards * (span + 5), (p - last) * .81f,
                    outwards * 2.6f, ink.Wisp, opacity * ridge);
            }
            last = p;
        }
    }

    /// <summary>同一股净灵从真实支路卷向阵心，随后从莲心升到高处，停止供给便自然消散。</summary>
    private static void DrawInflow(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d, double now, float clock)
    {
        float age = (float)(now - d.LastSupply);
        if (age < 0 || age >= 1.7f || d.SupplyPath == 0) return;
        var f = d.Field;
        var origin = Pixel(f.Points[0]);
        float start = SmoothStep(0, 1, Clamp01((float)(now - d.OpensAt) * 2));
        float power = start * (1 - SmoothStep(0, 1, InverseLerp(1.28f, 1.7f, age)));
        float beat = Sin(PI * Clamp01(age / 1.5f));
        Ink jade = new("#0b3738", "#11675c", "#19ac8a", "#63e4ae", "#eaff97", "#fffccd");
        foreach (int i in f.Ring)
        {
            if ((f.Sources & 1 << i) == 0 || (d.SupplyPath & d.Edge(i)) == 0) continue;
            var root = Pixel(f.Points[d.Parents[i]]);
            var foot = Pixel(f.Points[i]);
            Spiral(floor, foot, root, jade, age, 1.45f + .22f * beat, 12 + beat * 5, power);
            float lift = Clamp01(1 - age * 1.2f);
            sky.Bar(foot, foot + Vector2.down * (66 * lift), 5, jade.Ridge, .5f * lift);
            Crystal(sky, foot + Vector2.down * (45 + lift * 19), 9 + 4 * lift, 1.5f, jade, power);
        }
        // 莲瓣低处合围，高处两股灵流反向转过晶核，前后交替遮挡。
        float span = Min(100, f.Extent * Density * .38f) * (.83f + .17f * beat);
        for (int n = 0; n < 12; n++)
        {
            float a = n * PI / 6 + clock * .52f;
            var axis = Radial(a);
            var mid = origin + axis * span * .55f;
            var side = Vector2.Perpendicular(axis) * (.17f * span);
            Shard(floor, mid, axis * span * .51f, side, jade.Deep, power);
            Shard(floor, mid, axis * span * .46f, side * .85f, jade.Ridge, power);
            Shard(floor, mid, axis * span * .39f, side * .6f, jade.Belly, power);
            Shard(floor, mid + axis * span * .29f, axis * 12, side * .3f, jade.Wisp, power);
        }
        var top = origin + Vector2.down * (span * 1.46f * start);
        sky.Bar(origin, top, 16, jade.Face, .26f * power);
        sky.Bar(origin, top, 5, jade.Wisp, .53f * power);
        for (int k = 0; k < 2; k++)
        {
            Vector2 last = origin;
            for (int n = 1; n <= 32; n++)
            {
                float u = n / 32f;
                float phase = k * PI + u * PI * 3 - clock * 4;
                float width = Sin(PI * u);
                var p = Vector2.Lerp(origin, top, u) + Radial(phase, .23f) * (width * span * (.72f - .42f * u));
                sky.Bar(last, p, 1 + 5 * width, jade.Belly, .82f * power);
                sky.Bar(last, p, 1 + 3 * width, jade.Ridge, power);
                sky.Bar(last, p, 1, jade.Flash, power);
                last = p;
            }
        }
        sky.Disc(top, 26, 22, jade.Face, .39f * power);
        Crystal(sky, top, 17 + 5 * beat, 1.33f, jade, power);
        for (int n = 0; n < 24; n++)
        {
            float u = Repeat(clock * .64f + n * .618f, 1);
            var p = Vector2.Lerp(origin, top, u) + Radial(n * 2.4f + u * 4, .35f) * span * (1.2f - .69f * u);
            Shard(sky, p, Vector2.down * (4 + 6 * u), Vector2.right * 2.2f, jade.Wisp, power * Sin(u * PI));
        }
    }

    /// <summary>每片承力面沿真实边缘升起，受击时亮纹从中间散开。缺少一端便整片撤掉。</summary>
    private static void DrawCurtain(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d, double now, float clock)
    {
        var f = d.Field;
        float rise = SmoothStep(0, 1, Clamp01((float)(now - d.OpensAt) * 1.8f));
        float energy = Clamp01(d.Charge / Max(.01f, d.Capacity));
        var lift = Vector2.down * (d.Pattern.Height * Density * rise);
        Ink ink = Palette(SpellV4Decorations.Water);
        foreach (int i in f.Ring)
        {
            if (f.Next[i] == 0) continue;
            float shock = d.BlockUntil == null ? 0 : Clamp01((float)(d.BlockUntil[i] - now) * 2);
            if (shock <= 0 && energy <= 0) continue;
            var a = Pixel(f.Points[i]);
            var b = Pixel(f.Points[f.Next[i]]);
            float power = rise * (.45f + .55f * energy);
            // 以青金护脊压住透明护面，内外两层山纹共用当前的受力时钟。
            floor.Poly(ink.Deep, (.36f + .24f * shock) * power, a, a + lift, b + lift, b);
            var last = a;
            for (int n = 1; n <= 24; n++)
            {
                float u = n / 24f;
                var foot = Vector2.Lerp(a, b, u);
                float crest = .29f + .16f * Cos(6 * PI * u) + .12f * Cos(14 * PI * u) + .06f * Sin(clock * 2 + n);
                var tip = foot + lift * (crest + .26f * shock);
                var prior = Vector2.Lerp(a, b, (n - 1) / 24f);
                floor.Poly(ink.Face, .53f * power, prior, last, tip, foot);
                floor.Bar(last, tip, 1, ink.Ridge, power);
                float wave = Clamp01(1 - Abs(Abs(2 * u - 1) - (1 - shock)) * 3);
                if (shock > 0) sky.Bar(foot, foot + lift, 7, ink.Wisp, wave * Sqrt(shock) * .74f);
                if (n % 3 == 0)
                {
                    var axis = (b - a) * .0625f;
                    var mid = foot - axis + lift * .51f;
                    Shard(floor, mid, lift * .45f, axis, ink.Ridge, power * (.32f + shock * .55f));
                    Shard(floor, mid, lift * .39f, axis * .83f, ink.Deep, power * .65f);
                    Shard(floor, mid, lift * .16f, axis * .31f, "#ffe498", power);
                }
                last = tip;
            }
            floor.Bar(a + lift, b + lift, 4.2f, ink.Deep, power);
            floor.Bar(a + lift, b + lift, 2, ink.Wisp, power);
            floor.Bar(a + lift * .92f, b + lift * .92f, 1.1f, "#f4ce7e", power);
            var heart = (a + b + lift) * .5f;
            Seal(floor, heart, (20 + shock * 13) * rise, .96f, clock, power, ink, shock);
            if (shock > 0)
            {
                var mid = (a + b) * .5f;
                sky.Bar(mid, mid + lift, 10 * shock, ink.Flash, shock);
                for (int n = 0; n < 14; n++)
                {
                    var dir = Radial(n * 2.4f);
                    var p = heart + dir * (35 + 64 * (1 - shock));
                    Shard(sky, p, dir * 11, Vector2.Perpendicular(dir) * 2, ink.Wisp, shock);
                }
            }
        }
    }
}
