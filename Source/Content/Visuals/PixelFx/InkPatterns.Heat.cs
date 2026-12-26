using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>一条从根部卷起、向梢头收尖的火舌。断口随燃尽进度往外走。</summary>
    private static void Tongue(InkLines l, Vector2 root, Vector2 reach, Vector2 side,
        float turn, float cut, in Pigment ink, float opacity, bool rear)
    {
        int steps = 3 + (int)(3 * l.Detail);
        Vector2 left = root, right = root;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float t = cut + (1 - cut) * u;
            var centre = root + reach * t + side * (Sin(t * 6 - turn) * t * .71f + t * t * Sin(turn));
            float width = (1 - u) * (.72f + .48f * Sin(PI * u)) * (1 - cut);
            Vector2 a = centre - side * width, b = centre + side * width;
            if (i != 0)
            {
                Panel(l, left, right, b, a, u > .73f ? ink.Base : ink.Mid, opacity, rear);
                Panel(l, Vector2.Lerp(left, right, .29f), Vector2.Lerp(left, right, .81f),
                    Vector2.Lerp(a, b, .76f), Vector2.Lerp(a, b, .37f), u > .67f ? ink.Mid : ink.Lit, opacity, rear);
            }
            left = a;
            right = b;
        }
    }

    /// <summary>迎风面包住一颗滚动的亮核，两侧火舌交替拉长。小火核只保留主焰和迎风边。</summary>
    internal static void Comet(InkLines l, in InkPose p, in Pigment ink)
    {
        float r = p.Scale, clock = p.Time * 21 + (p.Seed & 31);
        float wake = p.Phase;
        bool rear = p.Behind;
        float detail = l.Detail * Saturate(r * 2);
        var foot = p.At + p.Extrusion;
        l.Spot(foot, .93f * r, "#462533", .29f, true, .43f);
        l.Spot(foot, 1.42f * r, ink.Mid, .18f, true, .48f);
        l.Spot(p.At, r * 1.18f, ink.Mid, .22f, rear);
        if (wake > .04f)
        {
            for (int i = -1; i <= 1; i++)
            {
                float phase = clock * (1 + .13f * i) + i * 2.2f;
                float length = wake * ((i == 0 ? 1.04f : .76f) + .15f * Cos(phase));
                var root = p.Point(-.26f, i * .56f);
                var tip = -p.X * length + p.Y * (i * .29f + Sin(phase * .74f) * .59f);
                float spread = i == 0 ? .72f : .46f;
                l.Face(root + p.Y * spread, root - p.Y * spread, root + tip * 1.06f, ink.Edge, .86f, rear);
                Tongue(l, root, tip, p.Y * spread, phase, 0, ink, 1, rear);
            }
        }

        // 迎风端的亮边压薄，背风面的缺口与尾部热流保持相连。
        int n = 10 + (int)(8 * detail);
        for (int i = 0; i < n; i++)
        {
            float a = i * 2 * PI / n, b = (i + 1) * 2 * PI / n;
            Vector2 va = Ray(a), vb = Ray(b);
            float u = 1 + .12f * Sin(3 * a - clock) * (1 - va.x);
            float v = 1 + .12f * Sin(3 * b - clock) * (1 - vb.x);
            Vector2 x = p.Point(va.x * u, va.y * u), y = p.Point(vb.x * v, vb.y * v);
            float hot = .64f + .17f * Sin(a * 3 - clock) + .07f * va.x;
            float next = .64f + .17f * Sin(b * 3 - clock) + .07f * vb.x;
            l.Face(p.At, x, y, va.y < -.43f ? ink.Base : ink.Mid, 1, rear);
            if (va.x > -.52f || wake < .3f)
                l.Line(x, y, Min(.13f, r * .17f), va.y < .23f ? ink.Edge : ink.Base, .96f, rear);
            var lip = p.Point(.18f, .05f);
            Vector2 e = p.Point(va.x * hot + .11f, va.y * hot), f = p.Point(vb.x * next + .11f, vb.y * next);
            l.Face(lip, e, f, ink.Lit, 1, rear);
            if (va.x > -.74f)
                l.Face(lip, Vector2.Lerp(lip, e, .63f), Vector2.Lerp(lip, f, .63f), ink.Core, 1, rear);
            if (va.x > 0 && va.y > -.12f)
                l.Line(Vector2.Lerp(p.At, x, .84f), Vector2.Lerp(p.At, y, .84f), .085f, ink.Fleck, .96f, rear);
        }
        // 热流从亮芯卷到两侧，过了肩部再拉成不等长的细线。
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float turn = clock * .62f + sign * 1.63f;
            Vector2 last = p.Point(.54f, sign * .14f);
            for (int j = 1; j <= 8; j++)
            {
                float u = j / 8f;
                float lean = .13f + .49f * Sin(PI * u) + .22f * Sin(8 * u - turn) * u;
                Vector2 tip = p.Point(.54f - u * (1.07f + wake * (.58f + .12f * Sin(turn))), sign * lean);
                float width = (.29f - .23f * u) * Min(1.3f, r);
                l.Line(last, tip, width, j < 6 ? ink.Lit : ink.Mid, .95f, rear);
                if (j < 6) l.Line(last, tip, width * .46f, j < 4 ? ink.Core : ink.Fleck, .94f, rear);
                last = tip;
            }
        }
        int count = (int)(detail * Min(18, 8 + 8 * r));
        for (int i = 0; i < count; i++)
        {
            float key = Noise(p.Seed, i);
            float u = Repeat(p.Time * (2.8f + key) + Noise(i, p.Seed + 7), 1);
            float drift = (i % 2 == 0 ? 1 : -1) * (.82f + .85f * key) + .16f * Sin(clock - 7 * u);
            var chip = p.Point(.19f - u * (1 + 1.3f * wake), drift);
            l.Line(chip, chip - p.X * (.13f + .31f * key), .107f, u < .45f ? ink.Fleck : ink.Base, Sin(PI * u), rear);
        }
    }

    /// <summary>冲击从实触处向外翻卷，第一拍亮芯退去后露出人物，外围保留真实扩张半径。</summary>
    internal static void Flashover(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, fade = 1 - t, pulse = Saturate(1 - p.Time / .13f);
        float front = p.Scale * Clamp(p.Time / .10f, .13f, 1);
        var ground = p.At + p.Extrusion;
        l.Spot(ground, front, ink.Edge, .19f * fade, true);
        l.Spot(ground, front * .72f, ink.Mid, .26f * fade, true);
        l.Spot(ground, front * .46f, ink.Lit, .34f * fade * fade, true);
        if (pulse > 0) Glint(l, p.At, Min(front, .73f) * pulse, ink, pulse);
        int n = Clamp(4 + (int)(p.Scale * (.74f + 1.1f * l.Detail)), 5, 13);
        for (int i = 0; i < n; i++)
        {
            float grain = Noise(p.Seed, i);
            float angle = (i + .79f * grain) * 2 * PI / n;
            float speed = Noise(p.Seed + 53, i);
            float life = Saturate((t - .12f * speed) / (.45f + .43f * grain));
            if (life >= 1 || life <= 0) continue;
            float arc = Sin(life * PI);
            var dir = Ray(angle);
            var side = Vector2.Perpendicular(dir);
            var root = Vector2.Lerp(p.At, ground, life) + dir * (front * (.025f + .53f * life) * speed);
            var rise = Vector2.up * (arc * (.61f + .29f * front) * (.68f + grain));
            var flow = dir * (front * (.16f + .47f * speed)) + rise + p.X * (.18f * front * (1 - life));
            float width = Min(.93f, front * .31f) * (.57f + .76f * grain);
            var cross = Vector2.Perpendicular(flow.normalized) * width;
            float intensity = Saturate(1.56f - life * 1.62f);
            bool rear = dir.y > .15f || life > .32f;
            var head = root + flow;
            l.Spot(root + flow * .61f, width * (1 - life), ink.Base, .76f * intensity, rear);
            Tongue(l, root, flow, cross, angle - life * 7, life * life, ink, intensity, rear);
            if (l.Detail > .3f)
            {
                var turn = cross * (speed > .5f ? 1 : -1);
                l.Face(root, head - turn * .24f, root + flow * .36f + turn * .41f, ink.Core, intensity * (1 - life), rear);
                l.Line(head, head + turn * .32f - flow * .21f, .09f, ink.Lit, intensity, rear);
            }
            var edge = ground + dir * front;
            l.Line(edge, ground + Ray(angle + (3.4f - life * 2) / n) * front,
                .114f, grain > .46f ? ink.Lit : ink.Mid, fade * fade, true);
            if (l.Detail < .2f) continue;
            var chip = ground + dir * (front * (.48f + .5f * speed)) + rise * .77f;
            l.Line(chip, chip - dir * (.12f + .22f * grain), .10f, ink.Fleck, arc);
            l.Spot(chip + side * .22f, .083f, ink.Mid, arc);
            for (int j = 0; j < 4; j++)
            {
                float ember = Noise(i + 21, j);
                var delta = Ray(angle + .84f * ember) * (front * (.18f + .79f * ember));
                var at = ground + delta * EaseOut(life) + Vector2.up * (arc * (.36f + 1.36f * speed));
                l.Line(at, at - delta * (.105f * fade), .108f, j % 2 == 0 ? ink.Lit : ink.Mid, arc);
                l.Spot(at, .075f, ink.Core, arc);
            }
        }
    }
}
