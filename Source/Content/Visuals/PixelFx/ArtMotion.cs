using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>同一套笔画组成常驻、运功和实作。时间、笔顺和每一段的落点在登记时确定。</summary>
internal static class ArtMotion
{
    /// <summary>随身本命物随步伐滞后，起手时向外让位。副件围绕本命物，不占人物的脸。</summary>
    internal static InkPattern Carry(ArtPart body, float width, ArtPart? companion = null,
        float size = .38f, float span = .49f, float height = .5f, float speed = 1.8f, float tilt = 0)
        => (InkLines l, in InkPose p, in Pigment ink) =>
        {
            if (body.Reel != null)
            {
                body.Reel.Carry(l, p, ink);
                return;
            }
            float fade = 1 - p.Working;
            if (fade <= .01f) return;
            float s = p.Scale, t = p.Time * speed;
            float effort = p.ActionAge < 0 ? 0 : Sin(PI * Clamp01(p.ActionAge / 1.4f));
            Vector2 at = p.At + p.X * .18f + new Vector2(.87f + width * .11f + .1f * effort,
                .77f + .078f * Sin(t) + .17f * effort) * s;
            float turn = tilt + .043f * Sin(t * .74f);
            at += new Vector2(-.81f, .82f) * (p.Working * s);
            float sway = Sin(t * .73f) - p.X.x * .31f + .26f * effort;
            float hover = Clamp01((at.y - p.Ground) / 1.9f);
            l.Spot(new Vector2(at.x, p.Ground), width * s * (.36f - .13f * hover),
                ink.Edge, fade * (.32f - .23f * hover), true, .32f);
            body.Draw(l, at, width * s, turn, fade, sway);
            if (l.Detail >= .34f)
            {
                // 一缕灵息沿器底流动，回到掌心，随近景预算淡出。
                float w = Repeat(.34f * p.Time, 1);
                Vector2 hand = p.At + new Vector2(.22f, .36f) * s;
                Vector2 last = hand;
                for (int i = 1; i <= 8; i++)
                {
                    float u = i * .125f;
                    Vector2 here = Vector2.Lerp(hand, at, u) + Vector2.down * (Sin(u * PI) * .31f * s);
                    l.Line(last, here, .055f, ink.Lit, fade * (.16f + .5f * Exp(-72 * (w - u) * (w - u))), true);
                    last = here;
                }
            }
            if (companion == null || l.Detail < .06f) return;
            float depth = Sin(t);
            var head = at + new Vector2((span + .18f) * Cos(t), height + .19f - .16f * depth) * s;
            companion.Value.Draw(l, head, s * size * (.86f + .12f * depth), .26f * Sin(t * 1.8f), .96f * fade, Cos(t), depth < 0);
        };

    /// <summary>高境主相在人物背后展出。两翼随呼吸开合，小境随身物照常保留。</summary>
    internal static InkPattern Canopy(ArtPart body, ArtPart attendant) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = p.Scale, t = p.Time * .92f;
            var at = p.At + new Vector2(0, 2.32f + .12f * Sin(t)) * s;
            body.Draw(l, at, 1.74f * s, 0, .85f, Sin(t), true, p.Time);
            if (body.Reel != null) return;
            for (int i = 0; i < 4; i++)
            {
                float a = t + i * PI * .5f;
                var side = new Vector2(1.72f * Cos(a), .53f * Sin(a) - .38f) * s;
                attendant.Draw(l, at + side, (.43f - .1f * Sin(a)) * s, .24f * Cos(a), 1, Cos(a), Sin(a) > 0, p.Time);
            }
        };

    /// <summary>相位限定在本段内，进出渐隐。整件沿二次曲线运动，转动和大小独立。</summary>
    internal static InkPattern Move(ArtPart image, float width, float x, float y, float endX, float endY,
        float begin = 0, float end = 1, float arc = 0, float angle = 0, float turn = 0, float growth = 1,
        float sway = 0, float cycles = 1, bool rear = false) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float u = (p.Phase - begin) / (end - begin);
            if (u <= 0 || u >= 1) return;
            float f = u * u * (3 - 2 * u), wave = Sin(u * 2 * PI * cycles);
            float a = SmoothStep(0, 1, Min(u * 6, (1 - u) * 6));
            Vector2 delta = new(Lerp(x, endX, f), Lerp(y, endY, f) + arc * 4 * u * (1 - u) + sway * wave);
            image.Draw(l, p.At + delta * p.Scale, width * p.Scale * Lerp(1, growth, f),
                angle + turn * f, a, .72f * Sin(PI * (p.Phase - .5f)), rear, p.Time);
        };

    /// <summary>局部静物，保留微小呼吸。</summary>
    internal static InkPattern Rest(ArtPart image, float width, float x = 0, float y = 1.22f,
        float begin = 0, float end = 1, float tilt = 0) =>
        Move(image, width, x, y, x, y + .09f, begin, end, angle: tilt, sway: .04f);

    /// <summary>落点、诊脉、送药与交割都沿真实两端行进。独行时只在掌上收束。</summary>
    internal static InkPattern Exchange(ArtPart item, float width, float lift = .63f, bool pulse = false) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float u = p.Phase, a = Sin(PI * u);
            Vector2 source = p.At - p.X;
            if (p.X.sqrMagnitude < .12f) source += new Vector2(-1.07f, .73f);
            Vector2 target = p.At + Vector2.up * .43f;
            Vector2 last = source;
            int count = l.Detail < .35f ? 9 : 23;
            for (int i = 1; i <= count; i++)
            {
                float v = i / (float)count;
                float offset = v - u;
                float wave = pulse ? .37f * Cos(offset * 38) * Exp(-110 * offset * offset) : 0;
                Vector2 to = Vector2.Lerp(source, target, v) + Vector2.up * (4 * lift * v * (1 - v) + wave);
                l.Line(last, to, .08f, offset < 0 ? ink.Lit : ink.Mid, a * .87f, true);
                last = to;
            }
            var point = Vector2.Lerp(source, target, u) + Vector2.up * (4 * lift * u * (1 - u));
            item.Draw(l, point, width, .18f * Sin(u * 6.28f), Min(1, 3 * a), 2 * u - 1, time: p.Time);
        };

    /// <summary>有方向的几缕气流逐段生灭。可从炉口上升、从檐下滴落或从两侧收回。</summary>
    internal static InkPattern Wisps(float x, float y, float reach, float drift = .24f, int count = 3,
        float begin = 0, float end = 1) => (InkLines l, in InkPose p, in Pigment ink) =>
    {
        float u = (p.Phase - begin) / (end - begin);
        if (u <= 0 || u >= 1 || l.Detail < .06f) return;
        for (int j = 0; j < count; j++)
        {
            float side = j - (count - 1) * .5f;
            Vector2 start = p.At + new Vector2(x + side * .18f, y) * p.Scale;
            var last = start;
            for (int k = 1; k <= 8; k++)
            {
                float f = k / 8f;
                float angle = 6 * f - 10 * u + j * 1.7f;
                var next = start + new Vector2(f * (drift * Sin(angle) + side * .17f), f * reach) * p.Scale;
                l.Line(last, next, .12f - .063f * f, j % 2 == 0 ? ink.Lit : ink.Core,
                    Sin(PI * u) * (1 - .65f * f) * (.64f + .3f * Cos(angle)), true);
                last = next;
            }
        }
    };

    /// <summary>从双手引出灵息，器物成形时沿边缘放出几枚星芒。远景可整组略去。</summary>
    internal static void Breath(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, weight = Sin(PI * t);
        for (int side = -1; side <= 1; side += 2)
        {
            var last = p.At + new Vector2(side * .25f, 0);
            for (int i = 1; i <= 11; i++)
            {
                float u = i / 11f;
                Vector2 here = p.At + new Vector2(side * (.25f + .67f * Sin(u * 2.31f) + .073f * Cos(t * 9 + u * 7)),
                    1.65f * u);
                float a = weight * (.22f + .54f * Pow(Max(0, Cos(8 * u - t * 10)), 4));
                l.Line(last, here, .07f * p.Scale, ink.Lit, a, true);
                last = here;
            }
        }
        for (int i = 0; i < 5; i++)
        {
            float u = Repeat(t * 2 + .37f * i, 1);
            float w = Sin(u * PI) * weight;
            Vector2 point = p.At + new Vector2((i % 2 == 0 ? -1 : 1) * (.64f + .51f * u), .81f + 1.25f * u);
            l.Line(point - Vector2.up * (.15f * w), point + Vector2.up * (.15f * w), .062f, ink.Fleck, w);
            l.Line(point - Vector2.right * (.11f * w), point + Vector2.right * (.11f * w), .063f, ink.Core, w);
        }
    }

    /// <summary>沿环逐件点亮，先定方位再合拢。旋转范围由排盘、归穴或落花的画稿给出。</summary>
    internal static InkPattern Orbitals(ArtPart image, int count, float width, float radius,
        float spin, float gather, float flat = .52f, float lift = 1.26f, float begin = 0, float end = 1) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float u = (p.Phase - begin) / (end - begin);
            if (u <= 0 || u >= 1) return;
            for (int i = 0; i < count; i++)
            {
                float a = spin * u + i * (2 * PI / count);
                float f = SmoothStep(0, 1, u);
                float r = radius * Lerp(1, gather, f);
                var pos = new Vector2(Cos(a) * r, lift + Sin(a) * flat * r);
                float alpha = Clamp01((u - .21f * i / count) * 8) * Clamp01((1 - u) * 7);
                image.Draw(l, p.At + pos * p.Scale, width * p.Scale, .18f * Cos(a), alpha, Cos(a), Sin(a) > 0, p.Time);
            }
        };
    /// <summary>按折点先后描线。阵纹、棋路、经脉与星图共用沿线游走的亮芯。</summary>
    internal static InkPattern Trace(float begin, float end, params Vector2[] nodes) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float u = (p.Phase - begin) / (end - begin);
            if (u <= 0 || u >= 1) return;
            float part = Min(1, u * 1.42f) * (nodes.Length - 1);
            float a = Clamp01((1 - u) * 6);
            Vector2 last = p.At + nodes[0] * p.Scale;
            for (int i = 1; i < nodes.Length && i - 1 < part; i++)
            {
                var to = p.At + Vector2.Lerp(nodes[i - 1], nodes[i], part - i + 1) * p.Scale;
                l.Line(last, to, .125f * p.Scale, ink.Edge, a, true);
                l.Line(last, to, .063f * p.Scale, ink.Lit, a);
                l.Spot(last, .068f * p.Scale, ink.Core, a);
                last = to;
            }
            l.Spot(last, .11f * p.Scale, ink.Core, a);
        };

    /// <summary>吊线下的部件先随横木受力再回摆，线端始终接到两侧。</summary>
    internal static InkPattern Suspend(ArtPart cross, ArtPart body, int strings) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float t = p.Phase, a = Clamp01(Min(t, 1 - t) * 7);
            float turn = .22f * Sin(t * 13), sway = Sin(t * 13 - .9f);
            Vector2 top = p.At + new Vector2(.24f * Sin(t * 6), 2.18f + .12f * Cos(t * 13));
            Vector2 foot = top + new Vector2(.33f * sway, -1.04f + .09f * sway);
            for (int i = 0; i < strings; i++)
            {
                float x = 2f * i / (strings - 1) - 1;
                l.Line(top + new Vector2(x * .67f, x * turn * .67f),
                    foot + new Vector2(.36f * x, .27f - .17f * Abs(x) - .08f * x * sway), .06f, ink.Lit, a);
            }
            cross.Draw(l, top, 1.57f, turn, a, sway);
            body.Draw(l, foot, .91f, -.21f * sway, a, sway);
        };
}
