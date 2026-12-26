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
        var start = Pixel(from);
        var end = Pixel(to);
        var axis = (end - start).normalized;
        var centre = Pixel(points[0]);
        float half = focus.Width * Density;
        float span = (end - start).magnitude;
        float charge = Clamp01((paid + progress) / steps);
        // 旗阵首拍需要等待供力。只预示首个出口，不提前点亮下一行。
        int visible = Max(paid, 1);
        for (int i = 0; i < visible; i++)
        {
            var foot = Pixel(points[i + 1]);
            var ink = Radiance(colors[i]);
            var source = Vector2.Lerp(centre, foot, .79f);
            float open = paid == 0 ? .45f * progress : i + 1 == paid ? SmoothStep(0, 1, progress * 4) : 1;
            float current = i + 1 == paid ? 1 - progress : 0;
            float size = Min(19, (source - centre).magnitude * .39f) * open * (.74f + .35f * current);
            if (size < .5f) continue;
            Mote(floor, sky, source, (foot - centre).normalized, size, clock + i, ink, 1 - closing);
            if (paid == 0) continue;

            // 闭合的五行环沿原旗位相接。只让前端的光逐段传过去，已走过的边缘转暗。
            var next = Vector2.Lerp(centre, Pixel(points[(i + 1) % steps + 1]), .79f);
            float link = i + 1 < paid ? 1 : PixelMotion.EaseOut(progress);
            float bend = Min(36, (next - source).magnitude * .19f);
            Ribbon(floor, source, next, -bend, 1.8f + current, ink,
                link, (.46f + .49f * current) * (1 - closing), clock * 5 + i);
            // 每份已经入阵的颜色在光脊上留下流动的余光，下一行沿着它生长。
            if (paid > 1 && i + 1 < paid)
                Afterglow(floor, start, axis, span, half, i, clock, closing, ink);
            if (closing > 0) FeedRay(floor, centre, foot, start, ink, i, closing, 1);
        }
        if (paid == 0) return;

        // 用同一条光轴经历开锋、内卷、分流、升温与锁定。两侧始终以真实半宽取点。
        var silver = Radiance(Metal);
        float lead = paid == 1 ? PixelMotion.EaseOut(Clamp01(progress * 1.35f)) : 1;
        float flash = Sin(progress * PI);
        var tip = Vector2.Lerp(start, end, lead);
        if (paid == 1)
        {
            var tail = Vector2.Lerp(start, tip, progress * .63f);
            var blade = (tip - tail) * .5f;
            var side = Vector2.Perpendicular(axis);
            Shard(floor, tip - blade, blade, side * (half * .35f), silver.Face, flash);
            Shard(floor, tip - blade, blade, side * (half * .14f), silver.Wisp, flash);
            Glare(sky, tip, axis, Min(14, half * .6f), silver, flash);
        }
        if (paid == 2) DrawPull(floor, Pixel(target), radius * Density, progress, clock);
        var active = Radiance(colors[paid - 1]);
        float power = .32f + .28f * charge;
        floor.Bar(start, tip, 1.36f, silver.Deep, power * .79f);
        if (paid < 3)
        {
            var side = Vector2.Perpendicular(axis);
            float light = paid == 1 ? flash : 1 - progress;
            Shard(floor, (start + tip) * .5f, (tip - start) * .5f, side * (half * .57f), silver.Face, light * .33f);
            for (int i = 0; i < 12; i++)
            {
                float u = Repeat(clock * .93f + i * .618f, 1);
                float phase = Sin(PI * u);
                var normal = side * (i % 2 == 0 ? 1 : -1);
                var at = Vector2.Lerp(start, tip, u) + normal * (half * phase * (.35f + .65f * PixelMotion.Noise(i, 1)));
                Shard(floor, at, axis * (phase * 13), side * 1.4f, silver.Wisp, phase * light);
            }
        }
        floor.Bar(start, tip, .79f, silver.Wisp, power);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var normal = Vector2.Perpendicular(axis) * sign;
            var edge = start + normal * half;
            // 木行从阵心发出两股青光。火行沿已建立的两股光向内翻卷。
            if (paid >= 3 && closing < 1)
                DrawCurrent(floor, start, axis, normal, span, half, focus.Locked ? 1 : progress, clock, paid >= 4, closing);
            if (focus.Locked)
                DrawBoundary(floor, edge, axis, normal, span, closing, active);
        }
        // 各行的亮面沿共同的光脊扫过，放行前收紧出口，亮度峰值留给真正贯穿的一拍。
        if (!focus.Locked)
        {
            float u = paid == 2 ? 1 - progress : progress;
            float length = Min(span * Min(u, 1 - u), Density * 2.7f);
            Shard(floor, Vector2.Lerp(start, tip, u), axis * length, Vector2.Perpendicular(axis) * 2.3f,
                active.Wisp, flash);
        }
        else
        {
            Corona(sky, start, axis, half * (1.03f - .77f * closing), closing, clock);
            Glare(sky, start, axis, 4 + 15 * closing, active, closing * closing);
            float gather = SmoothStep(0, 1, closing);
            var spine = axis * (Min(54, span * .21f) * gather);
            Shard(sky, start + spine, spine, Vector2.Perpendicular(axis) * 3, active.Flash, gather);
        }
    }

    /// <summary>供力点与贯穿后的余光共用同一条回流曲线，放行时不会跳回旗底。</summary>
    private static void FeedRay(PixelWorldCanvas c, Vector2 centre, Vector2 foot, Vector2 start,
        Ink ink, int index, float closing, float fade)
    {
        var source = Vector2.Lerp(centre, foot, .79f);
        float turn = Min(28, (source - start).magnitude * .42f);
        float run = SmoothStep(0, 1, Clamp01(closing * 1.56f - index * .077f));
        Ribbon(c, source, start, turn, 3.3f, ink, run, closing * fade * fade, closing * 6 + index);
    }

    /// <summary>移动的光梭由暗侧、本色和短亮边构成。尖端跟随进度，收尾留出断口。</summary>
    private static void Ribbon(PixelWorldCanvas c, Vector2 a, Vector2 b, float bend, float width,
        Ink ink, float run, float light, float phase)
    {
        if (light <= .015f || run <= .001f) return;
        var side = Vector2.Perpendicular((b - a).normalized);
        var last = a;
        int n = Clamp(CeilToInt((b - a).magnitude * run / 6), 4, 18);
        for (int j = 1; j <= n; j++)
        {
            float u = j / (float)n;
            float t = u * run;
            float peak = .5f + .5f * Cos(t * 9 - phase);
            var p = Vector2.Lerp(a, b, t) + side * (bend * Sin(PI * t));
            float w = .6f + width * Sin(PI * u) * (.35f + .74f * peak);
            c.Bar(last, p, w + .83f, ink.Deep, .66f * light);
            c.Bar(last, p, w, ink.Face, light);
            c.Bar(last, p, Max(.58f, w * .54f), peak > .79f ? ink.Wisp : ink.Ridge, light);
            last = p;
        }
        if (run < .99f) Glare(c, last, (b - a).normalized, 5.6f, ink, light);
    }

    /// <summary>聚光只在尖端短暂见白。光芒的粗细沿用画布像素。</summary>
    private static void Glare(PixelWorldCanvas c, Vector2 at, Vector2 axis, float reach, Ink ink, float light)
    {
        if (light < .02f || reach < .6f) return;
        var side = Vector2.Perpendicular(axis);
        c.Disc(at, reach * .68f, reach * .68f, ink.Face, .21f * light);
        Shard(c, at, axis * reach, side * 2.2f, ink.Ridge, light);
        Shard(c, at, side * reach * .81f, axis * 1.4f, ink.Wisp, light);
        c.Disc(at, 1.7f, 1.7f, ink.Flash, light);
    }

    /// <summary>在供力点上沿切线卷出一枚光羽，细小的离体亮片沿同一方向运行。</summary>
    private static void Mote(PixelWorldCanvas floor, PixelWorldCanvas sky, Vector2 point, Vector2 normal,
        float size, float clock, Ink ink, float fade)
    {
        var axis = Vector2.Perpendicular(normal);
        float shift = .76f + .15f * Sin(clock * 7);
        var tail = point - axis * size;
        var head = point + axis * (shift * size);
        floor.Disc(point, size * .84f, size * .72f, ink.Face, fade * .23f);
        floor.Disc(point, size * .55f, size * .46f, ink.Ridge, fade * .24f);
        Ribbon(floor, tail, head, size * .42f, size * .27f, ink, 1, fade, clock * 5);
        Shard(sky, point, axis * (.92f * size), normal * (.27f * size), ink.Face, fade);
        Shard(sky, point, axis * (.83f * size), normal * (.13f * size), ink.Wisp, fade);
        Glare(sky, point, axis, size * .61f, ink, fade);
        for (int j = 0; j < 3; j++)
        {
            float t = Repeat(clock * .94f + .33f * j, 1);
            var at = Vector2.Lerp(tail, head, t) + normal * (size * (.28f + .42f * Sin(PI * t)));
            Shard(sky, at, axis * (size * .24f), normal * 1.28f, ink.Ridge, Sin(t * PI) * fade);
        }
    }

    /// <summary>亮梭前端随来向变窄，暗侧铺底。飞散的亮屑从脊线脱开，避免把轮廓画成连续等宽线。</summary>
    private static void Streak(PixelWorldCanvas c, Vector2 at, Vector2 arm, Vector2 side, Ink ink, float light)
    {
        if (light <= .035f || arm.sqrMagnitude < 1) return;
        Shard(c, at, arm, side, ink.Face, light * .83f);
        Shard(c, at + arm * .18f, arm * .82f, side * .61f, ink.Ridge, light);
        c.Bar(at + arm * .14f, at + arm * .81f, .69f, ink.Wisp, light);
    }

    /// <summary>各行亮屑先沿光路前行，锁定时沿原方向反卷入光口。</summary>
    private static void Afterglow(PixelWorldCanvas floor, Vector2 start, Vector2 axis, float span,
        float half, int index, float clock, float closing, Ink ink)
    {
        var side = Vector2.Perpendicular(axis);
        float speed = .63f + .17f * index;
        float recoil = 1 - closing * closing;
        for (int i = 0; i < 6; i++)
        {
            float q = PixelMotion.Noise(index + 3, i);
            float u = Repeat(i * .618f + speed * clock + q, 1);
            float envelope = Sin(PI * u);
            float turn = 5 * u + clock * 4 + i * 2.4f + index;
            float lift = half * envelope * (.27f + q * .5f) * Cos(turn);
            var at = start + (axis * (span * u) + side * lift) * recoil;
            var blade = axis * (Min(span * .091f, 10 + 18 * q) * envelope) + side * (3 * Sin(turn));
            float shine = envelope * (.56f + .39f * closing);
            Streak(floor, at, blade * recoil, side * (1.7f + 2.4f * q), ink, shine);
        }
    }

    /// <summary>由牵引外缘向真实瞄点压入。长短不同的水光内卷，碎沫落在涡线的外侧。</summary>
    private static void DrawPull(PixelWorldCanvas floor, Vector2 aim, float radius, float progress, float clock)
    {
        var ink = Radiance(Water);
        float light = SmoothStep(0, 1, progress * 7) * (1 - InverseLerp(.63f, 1, progress));
        for (int i = 0; i < 3; i++)
        {
            float phase = i * PI * 2 / 3 - clock * 3;
            float size = radius * (1 - .76f * progress) * (1 - i * .128f);
            var last = aim + Radial(phase) * size;
            for (int j = 1; j <= 19; j++)
            {
                float u = j / 19f;
                var normal = Radial(phase - u * (3.2f + .56f * i));
                var point = aim + normal * (size * (1 - u * .96f));
                float peak = Sin(PI * u);
                float w = .62f + Min(6, size * .14f) * peak * (.72f + .28f * Sin(15 * u - clock * 14));
                floor.Bar(last, point, w + .84f, ink.Deep, .67f * light);
                floor.Bar(last, point, w, ink.Face, light);
                floor.Bar(last, point, w * .64f, ink.Ridge, light);
                if (j % 5 < 3) floor.Bar(last, point, .76f, ink.Flash, peak * light);
                if (j % 2 == 0)
                {
                    var tangent = (point - last).normalized;
                    float grain = PixelMotion.Noise(i, j);
                    var foam = point + normal * (w + size * grain * .28f);
                    Streak(floor, foam, tangent * (3 + 8 * grain), normal * 1.84f, ink, light * peak);
                    floor.Disc(foam + normal * 4, 1.4f, 1.4f, ink.Wisp, peak * light);
                }
                last = point;
            }
        }
    }

    /// <summary>木行从两侧抽出青光，火行沿原来的青光翻卷。让透光处和高亮处交替滑过。</summary>
    private static void DrawCurrent(PixelWorldCanvas c, Vector2 start, Vector2 axis, Vector2 normal,
        float length, float half, float progress, float clock, bool heated, float closing)
    {
        var green = Radiance(Wood);
        var fire = Radiance(Fire);
        int n = Clamp(CeilToInt(length / 8), 14, 44);
        float reach = heated ? 1 - SmoothStep(0, 1, closing) : PixelMotion.EaseOut(progress);
        float fade = 1 - closing;
        if (reach < .01f) return;
        var last = start;
        var lip = start;
        float turn = normal.y * 1.7f + normal.x * .91f;
        for (int j = 1; j <= n; j++)
        {
            float f = j / (float)n;
            float u = f * reach;
            float flow = clock * 10 - u * 17 + turn;
            float heat = heated ? Clamp01((progress * 1.3f - u) * 4) : 0;
            float peak = .5f + .5f * Sin(flow);
            float curve = Sin(PI * f);
            float envelope = (.9f - .45f * closing) * Sqrt(Max(0, curve));
            float fold = .14f * Cos(flow * .53f) + .08f * heat * Sin(flow * 1.64f);
            var p = start + axis * (u * length) + normal * (half * envelope * (.85f + fold));
            float w = .94f + (3.4f + heat * 2.2f) * peak * curve;
            var ink = heat > .5f ? fire : green;
            var inner = p - normal * (half * envelope * (.16f + .31f * peak));
            float opacity = fade * (.44f + .56f * peak);
            c.Triangle(last, lip, inner, ink.Face, opacity * .51f);
            c.Triangle(inner, p, last, ink.Face, opacity * .51f);
            c.Bar(last, p, w + .8f, ink.Deep, opacity * .76f);
            c.Bar(last, p, w, ink.Face, opacity);
            c.Bar(last, p, Max(.67f, w * .57f), peak > .78f ? ink.Wisp : ink.Ridge, opacity);
            if (peak > .53f) c.Bar(lip, inner, .83f, ink.Ridge, opacity);
            float grain = PixelMotion.Noise(j, 47);
            if (grain > .38f)
            {
                var drift = normal * ((.18f + .28f * grain) * half * curve);
                var along = axis * (Min(length * .055f, 18) * grain * curve) - normal * (4 * Cos(flow));
                Streak(c, p + drift, along, normal * 1.96f, ink, curve * opacity);
                c.Disc(inner + drift * .53f, 1.35f, 1.35f, ink.Flash, curve * peak * fade);
            }
            last = p;
            lip = inner;
        }
        Glare(c, last, axis, 9, heated ? fire : green, fade * Sin(reach * PI));
    }

    /// <summary>土行以两条实边固定最终宽度。琥珀色折光向出口退去，边界保留至放行。</summary>
    private static void DrawBoundary(PixelWorldCanvas c, Vector2 start, Vector2 axis, Vector2 normal,
        float length, float progress, Ink ink)
    {
        var end = start + axis * length;
        c.Bar(start, end, 1.64f, ink.Deep, .83f);
        c.Bar(start, end, .85f, ink.Wisp, .91f);
        int count = Clamp(CeilToInt(length / 21), 5, 19);
        for (int j = 0; j < count; j++)
        {
            float u = (j + .5f) / count;
            float intensity = Clamp01(1 - Abs(u + progress * 1.4f - 1.2f) * 3);
            var at = start + axis * (length * u);
            var along = axis * (length * .48f / count);
            float grain = PixelMotion.Noise(j, 51);
            var flicker = at - normal * (6 + grain * 9) * intensity;
            Streak(c, flicker, along * (1.18f + grain), normal * 2.7f, ink, intensity);
            var side = normal * (1.6f + 6 * intensity);
            Shard(c, at, along, side, ink.Face, .38f + .62f * intensity);
            Shard(c, at, along * .91f, side * .51f, ink.Wisp, .54f + .46f * intensity);
        }
        Glare(c, end, axis, 8, ink, 1 - .54f * progress);
    }
}
