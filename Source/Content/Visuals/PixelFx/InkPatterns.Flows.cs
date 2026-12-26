using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>沿实际两端分层放电。先画枝杈，再叠暗缘、亮面和瞬时白芯。</summary>
    internal static void Branch(InkLines l, in InkPose p, in Pigment ink)
    {
        float length = p.X.magnitude;
        if (length < .06f) return;
        float t = p.Phase, power = Sqrt(Min(6f, p.Scale));
        int n = Clamp((int)(length * (1.4f + 3 * l.Detail)), 5, 64);
        float flicker = 1 - .39f * Sin(t * 12) * Sin(t * 12);
        float fade = Saturate((1 - t) * 1.8f) * flicker;
        Vector2 previous = p.At;
        // 一条连续主路上的分叉始终附着于相同节点。弧芯先退，后半段只留零星游弧。
        for (int i = 1; i <= n; i++)
        {
            float u = (float)i / n;
            float offset = (Noise(p.Seed, i) - .5f) * .43f + .096f * Sin(22 * u + t * 17);
            offset += .12f * Sin(11 * u - t * 6);
            Vector2 at = p.Point(u, i == n ? 0 : offset * power * Min(1, Min(u, 1 - u) * 9));
            float width = (.125f + .046f * Cos(i * 1.3f)) * power;
            float life = fade * Saturate((.8f + .2f * Noise(p.Seed, i + 94) - t) * 6);
            if (i < n && Noise(p.Seed + 6, i) < .29f * power * l.Detail)
            {
                float sign = (i & 1) == 0 ? 1 : -1;
                Vector2 along = p.X / length;
                Vector2 branch = at;
                for (int j = 0; j < 4; j++)
                {
                    Vector2 next = branch + (along * (.27f * Noise(p.Seed + i, j)) +
                        p.Y * (sign * (.09f + .15f * Noise(p.Seed - i, j)))) * power;
                    l.Line(branch, next, .085f, j == 0 ? ink.Core : ink.Lit, life * (1 - j * .18f));
                    branch = next;
                }
            }
            if (l.Detail > .25f) l.Line(previous, at, width * 3.4f, ink.Base, life * .34f);
            l.Line(previous, at, width * 1.85f, ink.Mid, life);
            l.Line(previous, at, width, ink.Lit, life);
            l.Line(previous, at, .09f, ink.Core, Saturate((.7f - t) * 4) * life);
            l.Spot(at, width * .52f, ink.Lit, life);
            previous = at;
        }
        Glint(l, p.At + p.X, .25f * power, ink, fade);
    }

    /// <summary>受压的内芯先喷出，随后外层卷起、断开、变暗。路径由真实喷口和前沿给出。</summary>
    internal static void Plume(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, length = p.X.magnitude;
        if (length < .02f || t >= 1) return;
        Vector2 axis = p.X / length;
        float power = Sqrt(Min(5, p.Scale));
        int count = Clamp((int)(length * (1.3f + 4.8f * l.Detail)), 5, 68);
        float fade = Saturate((1 - t) * 2);
        // 用同一条主流的连续切面铺底，轮廓、热流和白芯分层落笔。
        float cut = t * .96f;
        Vector2 side = Vector2.Perpendicular(axis);
        float turn = Vector2.Dot(p.Y, side) < 0 ? -1 : 1;
        float open = p.Y.magnitude;
        if (t < .6f)
            l.Line(p.Point(t, 0), p.Point(.9f, 0), .65f * power, ink.Mid, .13f * fade, true);
        for (int pass = 0; pass < 4; pass++)
        {
            float limit = 1 - pass * (.14f + t * .18f);
            if (cut >= limit) break;
            string color = pass == 0 ? ink.Edge : pass == 1 ? ink.Mid : pass == 2 ? ink.Lit : ink.Core;
            Vector2 upper = p.Point(cut, 0), lower = upper;
            int sections = Max(4, count / 2);
            for (int i = 0; i <= sections; i++)
            {
                float u = cut + (limit - cut) * i / sections;
                float wave = Sin(19 * u - 32 * p.Time + p.Seed % 19);
                float curl = Sin(8 * u - 18 * p.Time + p.Seed % 7);
                float spread = Sin(PI * u) * (.63f + .25f * curl);
                float r = (.078f * power + open * spread * (.66f + .21f * wave))
                    * (1 - .235f * pass) * Saturate((limit - u) * 6) * (1 - t);
                Vector2 at = p.Point(u, spread * (.45f * curl + .13f * wave)) +
                    Vector2.up * ((.15f * u + .53f * t) * u * power);
                Vector2 a = at + side * (r * (1 + .22f * wave) * turn);
                Vector2 b = at - side * (r * turn);
                if (i > 0)
                {
                    l.Face(upper, lower, a, color, fade);
                    l.Face(lower, a, b, color, fade);
                }
                upper = a;
                lower = b;
            }
        }
        // 从主体拉出有尖端的自由火舌，暗部之间留空。退焰由根部开始，前沿只剩离体余火。
        for (int i = 0; i < count; i++)
        {
            float seed = Noise(p.Seed, i);
            float u = Repeat((i + seed * .67f) / count + p.Time * (1.72f + seed * .61f), 1);
            if (u < cut || u < .08f) continue;
            float width = Sin(PI * u);
            float swirl = (.8f * Sin(9 * u - 16 * p.Time + i) + seed - .5f) * width;
            Vector2 at = p.Point(u, swirl) + Vector2.up * ((.22f * u + t * .71f) * seed * power);
            float r = (.055f + (.07f + .16f * seed) * width) * power * (1 - t * .5f);
            float heat = Saturate(1.05f - .78f * u + .38f * (seed - .5f) - t);
            Vector2 tip = at + (axis * (1 + seed) + Vector2.up * (.55f + u)) * r;
            Vector2 root = at - axis * (.75f * r);
            Vector2 flank = side * r;
            l.Face(root - flank, root + flank, tip, heat < .48f ? ink.Base : ink.Mid, fade);
            l.Line(root, at, r, heat < .34f ? ink.Mid : ink.Lit, fade);
            if (heat > .58f) l.Line(root, Vector2.Lerp(at, tip, .45f), r * .59f, ink.Core, fade);
            if (l.Detail > .22f && i % 2 == 0)
            {
                Vector2 ember = tip + p.Y * ((seed - .5f) * width * 1.24f) + Vector2.up * (.31f * seed);
                l.Line(ember, ember + axis * (.08f + .17f * seed), .08f, ink.Fleck, fade);
            }
            if (u > .65f && l.Detail > .35f && i % 2 == 0)
                l.Spot(tip + Vector2.up * (.24f + t * .56f), r * 1.45f, "#664956", .33f * fade, true);
        }
    }
}
