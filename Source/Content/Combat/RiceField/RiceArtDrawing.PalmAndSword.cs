using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.RiceField;

internal static partial class RiceArtDrawing
{
    internal static readonly Vector2 PalmOrigin = P(82, 85);
    internal static readonly Vector2 SwordOrigin = P(52, 88);
    internal static readonly Vector2 PalmContact = P(103, 85);
    internal static readonly Vector2 SwordEnd = P(143, 85);
    private const float SwordLength = 65f, SwordAngle = .39f;

    /// <summary>蓄劲、前送与收势共同决定真实脚步和二维人物姿态。</summary>
    internal static (float X, float Lean, float Crouch) PalmBody(float t)
    {
        float age = t - Impact;
        float coil = Ease(t, .34f, 1.24f) * (1f - Ease(t, 1.43f, Impact));
        float jab = Pow(Between(t, 1.43f, Impact), 2.2f);
        float follow = Ease(age, .05f, .33f);
        float recovery = Ease(age, .40f, 1.13f);
        return (82f - 4f * coil + 6f * jab + 4f * follow - 2f * recovery,
            .38f * jab * (1f - Ease(age, .19f, .48f)) - .28f * coil,
            3f * coil + 2f * follow * (1f - recovery));
    }

    /// <summary>掌劲紧贴人物前缘，击中才从确认位置推出裂土。</summary>
    internal static void Palm(PixelWorldCanvas ground, PixelWorldCanvas front, float t, bool hit)
    {
        float age = t - Impact;
        var body = PalmBody(t);
        float coil = Ease(t, .34f, 1.24f) * (1f - Ease(t, 1.43f, Impact));
        float jab = Pow(Between(t, 1.43f, Impact), 2.2f);
        float follow = Ease(age, .05f, .33f);
        float recovery = Ease(age, .40f, 1.13f);
        Vector2 hand = P(Lerp(body.X + 4 - 8 * coil + 11 * jab + 1.8f * follow, body.X + 3, recovery),
            73 + coil * 2 + recovery * 2);
        Vector2 contact = P(PalmContact.x, 73);
        Vector2 frontEdge = age >= 0f && age <= .054f ? contact : hand;

        if (coil > .22f && t < 1.48f)
        {
            Glow(front, hand, 7, 6, "#d49640", .68f * coil);
            if (t > 1.1f) Spark(front, hand, 2, "#ffe49a");
        }

        if (t > 1.46f && age < .25f)
        {
            float push = Ease(age, 0f, .18f);
            float open = (.33f + .67f * jab) * (1f - Ease(age, .085f, .25f));
            Vector2 center = frontEdge + P(push * 18, -push * 1.5f);
            float x = center.x, y = center.y;
            float spread = open * (8 + push * 15);
            float back = frontEdge.x - 10 * open;
            float lip = age < 0f ? Min(contact.x, frontEdge.x + 1) : float.PositiveInfinity;
            Vector2 Edge(float px, float py) => P(Min(px, lip), py);
            front.Poly("#79513d", 1f, P(back - 6, y), P(x - 3, y - spread * .72f),
                Edge(x + 6, y - spread), Edge(x + 9, y - spread * .52f), Edge(x + 4, y - spread * .17f),
                Edge(x + 9, y + spread * .1f), Edge(x + 5, y + spread * .62f),
                P(x - 4, y + spread), P(x - 9, y + spread * .48f));
            front.Poly("#db9655", 1f, P(back, y + 1), Edge(x + 2, y - spread * .64f),
                Edge(x + 7, y - spread * .83f), Edge(x + 3, y - 1),
                Edge(x + 7, y + spread * .22f), P(x - 4, y + spread * .55f));
            front.Poly("#fff0b4", 1f, P(x - 9, y), Edge(x + 2, y - spread * .51f),
                Edge(x + 6, y - spread * .62f), Edge(x + 1, y + 1), Edge(x + 4, y + spread * .25f));
            Glow(front, center, 19 * open + 3, 13 * open + 2, "#e09947", 1.1f * open);
        }

        if (!hit || age < 0f) return;
        Fracture(ground, front, P(107, 85), age - .078f, 95, 30, Earth, 67);
        if (age < .092f) Spark(front, contact, Lerp(7f, 2f, age / .092f), "#ffffd7");
        Chips(ground, front, P(111, 85), age - .052f, 37, 83, Earth, 1.04f);
        Chips(ground, front, P(143, 84), age - .29f, 19, 31, Earth, .83f);
    }

    /// <summary>三处都用同一剑柄、角度和剑尖，斩痕沿这条实际曲线留下。</summary>
    internal static (Vector2 Grip, float Angle, Vector2 Tip) BladePose(float t)
    {
        float attack = Pow(Between(t, 1.31f, Impact), 2.18f);
        float ready = Ease(t, .91f, 1.28f);
        float angle = Lerp(-1.49f - ready * .13f, SwordAngle, attack);
        Vector2 endGrip = SwordEnd - P(Cos(SwordAngle), Sin(SwordAngle)) * SwordLength;
        Vector2 grip = Vector2.Lerp(P(94 - 7 * ready, 83 - 15 * ready), endGrip, attack);
        return (grip, angle, grip + P(Cos(angle), Sin(angle)) * SwordLength);
    }

    /// <summary>同一柄剑的暗面、剑脊和护手随挥动转向。</summary>
    private static void Blade(PixelWorldCanvas canvas, Vector2 grip, float angle, float size, float alpha)
    {
        float c = Cos(angle), s = Sin(angle);
        void Shape(string color, params Vector2[] outline)
        {
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 point = outline[i];
                outline[i] = grip + P(c * point.x - s * point.y, s * point.x + c * point.y) * size;
            }

            canvas.Poly(color, alpha, outline);
        }

        Shape(Steel[0], P(-.2f,-.022f), P(-.14f,-.037f), P(.014f,-.024f), P(.022f,-.115f), P(.088f,-.09f),
            P(.08f,-.043f), P(.22f,-.082f), P(.82f,-.057f), P(1,0), P(.82f,.057f), P(.22f,.082f),
            P(.08f,.043f), P(.088f,.09f), P(.022f,.115f), P(.014f,.024f), P(-.14f,.037f), P(-.2f,.022f));
        Shape(Steel[2], P(.09f,-.028f), P(.23f,-.065f), P(.83f,-.044f), P(1,0), P(.18f,-.007f));
        Shape("#608095", P(.092f,.029f), P(.18f,-.007f), P(1,0), P(.83f,.041f), P(.24f,.062f));
        Shape(Steel[3], P(.17f,-.036f), P(.28f,-.055f), P(.83f,-.041f), P(1,0), P(.78f,-.023f));
        Shape("#ab8249", P(-.011f,-.068f), P(.049f,-.096f), P(.053f,-.051f), P(.035f,.082f), P(.006f,.094f));
        Shape("#574940", P(-.179f,-.013f), P(-.141f,-.024f), P(.02f,-.009f), P(.013f,.014f), P(-.152f,.024f));
        if (size > 27) Shape("#c9fff4", P(.09f,-.009f), P(.14f,-.031f), P(.197f,-.005f), P(.143f,.023f));
    }

    /// <summary>小剑从地上回拢，主刃才下压并把余力留在落点。</summary>
    internal static void Sword(PixelWorldCanvas ground, PixelWorldCanvas front, float t)
    {
        float age = t - Impact;
        float gather = Ease(t, .57f, 1.18f);
        var pose = BladePose(t);
        Fracture(ground, front, SwordEnd, age, 62, 19, Earth, 125);
        Shade(ground, P(124, 85), 44, 5, .58f * gather * (1f - Ease(age, .78f, 1.28f)));

        for (int i = 0; i < 11; i++)
        {
            float progress = Ease(t, .12f + i % 4 * .11f, .98f + i % 3 * .12f);
            Vector2 origin = P(26 + i * 14, 85 + (Noise(i, 108) - .5f) * 35);
            Vector2 tip = Vector2.Lerp(origin, P(88 + i % 4 * 5, 55 - i % 3 * 4), progress);
            tip.y -= Sin(progress * PI) * (9 + Noise(i, 15) * 27);
            float angle = (Noise(i, 21) - .5f) * .55f - 1.4f - progress * 4.7f;
            float alpha = 1f - Ease(progress, .64f, 1f);
            if (alpha > 0f) Blade(front, tip, angle, 9 + i % 3 * 2.5f, alpha);
        }

        float start = Max(1.32f, t - .15f - Ease(age, 0, .22f) * .15f);
        float end = Min(Impact, t);
        float arc = 1f - Ease(age, .055f, .27f);
        if (end > start && arc > 0f)
        {
            var dark = new Vector2[26];
            var bright = new Vector2[26];
            for (int i = 0; i <= 12; i++)
            {
                var cut = BladePose(Lerp(start, end, i / 12f));
                Vector2 inside = Vector2.Lerp(cut.Tip, cut.Grip, (.17f + .09f * arc) * Sin(i / 12f * PI));
                dark[i] = bright[i] = cut.Tip;
                dark[25 - i] = inside;
                bright[25 - i] = Vector2.Lerp(cut.Tip, inside, .29f);
            }

            front.Poly("#4c8d9b", arc, dark);
            front.Poly("#d9fff6", arc, bright);
        }

        float vanish = Ease(age, .64f, 1.46f);
        if (gather > 0f && vanish < 1f)
        {
            Blade(front, pose.Grip + P(0, 1.6f * Ease(age, 0, .23f)), pose.Angle,
                Lerp(15f, SwordLength, gather), gather * (1f - vanish));
            if (t > 1.11f && t < 1.35f) Spark(front, pose.Tip, 3, "#c2f7f1");
        }

        if (age < 0f) return;
        Chips(ground, front, SwordEnd, age, 24, 542, Earth, 1.2f);
        Chips(ground, front, SwordEnd, age - .017f, 24, 771, Steel, 1.27f, true);
        Glow(front, SwordEnd, 20, 11, "#64d9e2", 1f - Ease(age, .03f, .25f));
        if (age < .13f) Spark(front, SwordEnd, 8f - 3f * age / .13f, "#f5fff2");
    }
}
