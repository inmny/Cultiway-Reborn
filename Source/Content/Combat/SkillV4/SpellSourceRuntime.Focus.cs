using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Crafting;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using Art = Cultiway.Content.Visuals.PixelFx.ArtifactAreaDrawing;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>每面旗都有独立的升起、交接和归位。收束时以已锁定的贯穿带为准。</summary>
    private static void DrawFocus(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d, double now, float clock)
    {
        var field = d.Field;
        var focus = d.Focus;
        if (focus == null)
        {
            foreach (var echo in field.Echoes)
                if (echo.Burst) DrawRay(floor, sky, field.Points, d.Colors, d.Pattern.Steps, echo.From,
                    echo.Point, echo.Radius, (float)((now - echo.Begin) / (echo.End - echo.Begin)));
            return;
        }
        DrawWeave(floor, sky, focus, field.Points, d.Colors, d.Momentum, d.AimPoint,
            field.BeamFrom, field.BeamTo, d.Pattern.BurstRadius, now, clock);
    }

    /// <summary>同一组供力点既可来自阵旗，也可来自法体本次展开的阵位。</summary>
    private static void DrawWeave(PixelWorldCanvas floor, PixelWorldCanvas sky, SpellConfluence focus,
        Vector2[] points, string[] colors, int paid, Vector2 target, Vector2 from, Vector2 to, float radius,
        double now, float clock)
    {
        int steps = SpellConfluence.Cycle.Length;
        if (from == to) return;
        float progress = Clamp01((float)((now - focus.Start) / System.Math.Max(.01, focus.End - focus.Start)));
        float closing = focus.Locked ? progress : 0;
        float load = Clamp01((paid + progress) / steps);
        var start = Pixel(from);
        var end = Pixel(to);
        var axis = (end - start).normalized;
        var across = Vector2.Perpendicular(axis);
        float half = focus.Width * Density;
        var centre = Pixel(points[0]);
        var aim = Pixel(target);
        // 逐片压暗有旗的区域，留出可辨的地皮。阵线只在连通的端点间传光。
        for (int i = 1; i <= steps; i++)
        {
            var foot = Pixel(points[i]);
            int next = i % steps + 1;
            var other = Pixel(points[next]);
            floor.Poly("#151c38", load * .37f, centre, foot, other);
            float charged = Clamp01(paid + progress - i + 1);
            if (charged <= 0) continue;
            var ink = Palette(colors[i - 1]);
            float glow = .75f + .25f * Sin(clock * 3 + i);
            float current = Clamp01(1 - Abs(paid + progress - i));
            float ready = focus.Locked ? 1 : SmoothStep(0, 1, InverseLerp(.57f, 1, charged));
            var source = Vector2.Lerp(centre, foot, .79f);
            var raised = source + Vector2.down * (12 + 5 * glow);
            if (ready > 0)
            {
                float reach = focus.Locked || paid > i ? 1 : Clamp01((paid + progress - i + .22f) * 2.5f);
                if (reach > 0)
                    Sweep(floor, foot, Vector2.Lerp(foot, other, reach), 10, 1.4f + 2.4f * current,
                        ink, ready, clock * 2 + i);
            }
            // 旗首不压住阵眼，锁定后随光流一起回收。
            float spacing = (source - centre).magnitude;
            float size = SmoothStep(0, 1, charged) * Min(spacing * .42f, 13 + 5 * current + 2 * glow) *
                (1 - .63f * closing);
            floor.Disc(source, size * 1.1f, size * .44f, ink.Deep, .58f * charged);
            // 临近交接时，五种材质从自己的旗首汇向同一个发光点。
            float join = focus.Locked ? closing : current * .62f;
            if (join > 0)
            {
                var endpoint = focus.Locked ? start : aim;
                var lead = Vector2.Lerp(raised, endpoint, SmoothStep(0, 1, Clamp01(join * 1.65f)));
                Sweep(floor, raised, lead, Min(26, spacing * .45f), 1.5f + 2.2f * join, ink, join, clock * 3 + i);
            }
            Aspect(sky, raised, colors[i - 1], ink, size, clock + i);
        }

        // 同一道锋线先受牵引、再发枝、入火、落岩。两道预警边之间才是实际受击带。
        if (paid > 0)
        {
            var gold = Palette(Metal);
            float a = .43f + .31f * load;
            floor.Bar(start, end, 2 + 3 * load, gold.Belly, a * .64f);
            floor.Bar(start, end, 1.1f, gold.Wisp, a);
            if (paid == 1)
            {
                // 金锋沿将要成形的光轴掠过。脊线较厚，刃口有短促的白光。
                float thrust = PixelMotion.EaseOut(Clamp01(progress * 1.37f));
                float shine = Sin(progress * PI);
                var head = Vector2.Lerp(start, end, thrust);
                var tail = Vector2.Lerp(start, head, progress * .65f);
                var shoulder = Vector2.Lerp(tail, head, .22f);
                var shoulderWidth = across * (half * .46f);
                floor.Poly(gold.Deep, shine, tail, shoulder - shoulderWidth, head, shoulder + shoulderWidth);
                floor.Poly(gold.Ridge, shine, tail, shoulder - shoulderWidth * .72f, head, shoulder + shoulderWidth * .32f);
                sky.Bar(shoulder, head, 2, gold.Flash, shine);
                Shard(sky, head, across * 24, axis * 3, gold.Wisp, shine);
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var offset = across * (half * sign);
                float span = (end - start).magnitude;
                if (paid >= 3)
                    Tendril(floor, start + offset, end + offset, sign, paid == 3 ? progress : 1,
                        clock, 1 - closing);
                if (paid >= 4)
                {
                    for (int k = 0; k < 9; k++)
                    {
                        float u = (k + .45f) / 9;
                        float grain = PixelMotion.Noise(k, sign + 2);
                        float fire = (focus.Locked ? 1 - closing : Clamp01(progress * 2.3f - u)) * (.55f + .45f * grain);
                        var branch = offset + across * sign * (8 * Sin(26 * u + clock * 1.3f));
                        var anchor = Vector2.Lerp(from, to, u) + new Vector2(branch.x, -branch.y) / Density;
                        Art.Flame(floor, anchor, .53f * fire, (.77f + 1.11f * grain) * fire, sign * .37f,
                            clock + grain * 3, fire, WorldSpellBrush.Density);
                    }
                }
                if (!focus.Locked) continue;
                var edge = start + offset;
                floor.Bar(edge, end + offset, 2.4f, "#4c2d1d", .84f);
                floor.Bar(edge, end + offset, 1.25f, "#ffe4a1", 1);
                for (int k = 0; k < 8; k++)
                {
                    float u = (k + .5f) / 8;
                    float h = SmoothStep(0, 1, Clamp01(5 * closing - u * 3));
                    if (h <= 0) continue;
                    var rock = edge + axis * (span * u) + across * (sign * 9);
                    EarthSpikeDrawing.Slab(floor, rock, Min(14, span / 18), h * (12 + 8 * PixelMotion.Noise(k, sign + 7)),
                        sign * 6, .25f, h);
                }
            }
        }
        if (paid == 2) Whirlpool(floor, aim, radius * Density, progress, clock);
        if (focus.Locked) Corona(sky, start, axis, half * (1.03f - .77f * closing), closing, clock);
    }

    /// <summary>一道有厚薄变化的弧光，亮沿只在光头经过时短暂露白。</summary>
    private static void Sweep(PixelWorldCanvas c, Vector2 a, Vector2 b, float bend, float width, Ink ink, float light, float phase)
    {
        var side = Vector2.Perpendicular((b - a).normalized);
        var last = a;
        for (int n = 1; n <= 18; n++)
        {
            float u = n / 18f;
            float curve = Sin(u * PI);
            float peak = Pow(.5f + .5f * Cos(u * 6.28f - phase), 4);
            var p = Vector2.Lerp(a, b, u) + side * (bend * curve * (1 - .34f * u));
            float w = width * curve * (.72f + .43f * peak);
            c.Bar(last, p, w + 1.6f, ink.Deep, light * .85f);
            c.Bar(last, p, w, ink.Face, light);
            c.Bar(last + side * w * .31f, p + side * w * .31f, w * .55f, ink.Ridge, light);
            c.Bar(last, p, .7f + w * .26f, ink.Flash, light * (.5f + .5f * peak));
            last = p;
        }
    }

    /// <summary>水势随牵引向内卷，外缘的白沫先裂开、后回流。</summary>
    private static void Whirlpool(PixelWorldCanvas c, Vector2 centre, float reach, float u, float clock)
    {
        var water = Palette(Water);
        float a = SmoothStep(0, 1, Clamp01(u * 8)) * (1 - InverseLerp(.64f, 1, u));
        for (int k = 0; k < 7; k++)
        {
            float angle = k * 2 * PI / 7 - clock * 2;
            float r = reach * (1 - .67f * u);
            var p = centre + Radial(angle) * r;
            var tip = centre + Radial(angle - 1.24f) * r * .36f;
            Sweep(c, p, tip, -r * .32f, r * .1f, water, a, k + clock * 4);
            var curl = Radial(angle - .62f);
            Cultiway.Content.Visuals.PixelFx.PixelMistFold.Draw(c, centre + curl * (r * .74f),
                Vector2.Perpendicular(-curl) * (r * .19f), curl * (r * .13f), -curl * (r * .058f),
                water.Belly, water.Ridge, water.Flash, a, .5f + .41f * Sin(k + clock * 3));
            for (int j = 0; j < 6; j++)
            {
                float q = Repeat(j * .618f + clock, 1);
                var drop = centre + Radial(angle - .72f * q) * (r * (1 - .26f * q));
                c.Disc(drop, 2, 2 + 3 * q, water.Wisp, a * Sin(PI * q));
            }
        }
    }

    /// <summary>叶片只在藤梢通过以后长出，叶面和叶脉分层。</summary>
    private static void Tendril(PixelWorldCanvas c, Vector2 from, Vector2 to, float sign, float growth, float clock, float fade)
    {
        var ink = Palette(Wood);
        var forward = (to - from).normalized;
        var side = Vector2.Perpendicular(forward) * sign;
        var last = from;
        for (int i = 1; i <= 32; i++)
        {
            float u = i / 32f;
            float open = Clamp01((growth * 1.22f - u) * 7);
            if (open <= 0) break;
            var p = Vector2.Lerp(from, to, u) + side * (8 * Sin(u * 26 + clock * 1.3f));
            c.Bar(last, p, 4.2f, ink.Deep, fade);
            c.Bar(last + side, p + side, 2.3f, ink.Face, fade);
            c.Bar(last + side * 2, p + side * 2, .8f, ink.Ridge, fade);
            if (i % 2 == 0)
            {
                var leaf = (side * (i % 4 == 0 ? 1 : -.7f) + forward * .7f) * open;
                var edge = Vector2.Perpendicular(leaf);
                Shard(c, p + leaf * 8, leaf * 10, edge * 5, ink.Belly, fade);
                Shard(c, p + leaf * 9 + edge, leaf * 9, edge * 3.6f, ink.Ridge, fade);
                c.Bar(p, p + leaf * 15, .75f, ink.Wisp, fade);
            }
            last = p;
        }
    }
}
