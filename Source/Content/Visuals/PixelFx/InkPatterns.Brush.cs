using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    // 将永字的点、折、钩、撇和捺依落笔顺序写出，起落粗细不同。
    private static readonly Vector2[] Ductus =
    {
        new(-.18f,.98f),new(.12f,.76f),new(-.45f,.49f),new(.08f,.59f),
        new(.08f,.59f),new(.07f,-.68f),new(.07f,-.68f),new(-.23f,-.48f),
        new(-.87f,.12f),new(-.34f,.2f),new(-.34f,.2f),new(-.55f,-.25f),
        new(-.55f,-.25f),new(-.94f,-.55f),new(.79f,.41f),new(.26f,.01f),
        new(.09f,.22f),new(.49f,-.35f),new(.49f,-.35f),new(.96f,-.56f)
    };

    /// <summary>常驻墨迹和随身笔锋。</summary>
    internal static void Calligraphy(InkLines l, in InkPose p, in Pigment ink)
    {
        float time = p.Time;
        float flow = p.ActionAge >= 0 ? Clamp01(p.ActionAge * 1.6f) : 1;
        Character(l, p.At + new Vector2(-.83f, .95f + .09f * Sin(time * 2)), .63f * p.Scale, flow, 1, ink);
        Vector2 nib = p.At + new Vector2(.76f, .37f + .1f * Sin(time * 2.5f));
        Vector2 tilt = new Vector2(.35f + .16f * Sin(time * 1.4f), 1) * p.Scale;
        l.Line(nib, nib + tilt, .15f, ink.Edge);
        l.Line(nib + tilt * .15f, nib + tilt * .97f, .092f, ink.Fleck);
        l.Line(nib, nib + tilt * .25f, .19f, ink.Core);
        l.Spot(nib, .094f, ink.Base);
    }

    /// <summary>按实际动作进度描出永字。</summary>
    private static void Character(InkLines l, Vector2 center, float radius, float fraction, float alpha, in Pigment ink)
    {
        for (int i = 0; i < Ductus.Length; i += 2)
        {
            float a = Clamp01((Ductus.Length * fraction - i) * .5f);
            if (a <= 0) break;
            var start = center + Ductus[i] * radius;
            var end = Vector2.Lerp(start, center + Ductus[i + 1] * radius, a);
            l.Line(start, end, .2f * radius, ink.Edge, alpha);
            l.Line(start, end, .096f * radius, ink.Lit, alpha);
            if (a < 1) Glint(l, end, .12f, ink, alpha);
        }
    }

    /// <summary>笔锋走完后钤印收势。</summary>
    internal static void Tablet(InkLines l, in InkPose p, in Pigment ink)
    {
        float a = Clamp01(4 * (1 - p.Phase));
        var at = p.At + Vector2.up * 1.56f;
        Character(l, at, 1.08f, p.Phase * 1.45f, a, ink);
        l.Spot(at + new Vector2(.98f, -.98f), .17f, "#e53824", a);
    }

    /// <summary>画轴舒展，三叠山脊先后显现。虚景不提交碰撞。</summary>
    private static void Ridges(InkLines l, Vector2 at, float s, float u, float a, in Pigment ink)
    {
        Vector2 axis = Vector2.right * (s * u * 1.65f);
        l.Line(at - axis, at + axis, s * .97f, "#ffefc9", a * .82f, true);
        for (int n = 0; n < 3; n++)
        {
            Vector2 last = default;
            for (int j = 0; j <= 20; j++)
            {
                float x = (j - 10) * .1f;
                float y = -.29f + n * .09f + (.28f + .18f * n) * (1 - Abs(Sin(5 * x + .8f * n)));
                Vector2 cur = at + axis * x + Vector2.up * (s * y);
                if (j > 0) l.Line(last, cur, .11f * s, n == 0 ? ink.Edge : n == 1 ? ink.Mid : ink.Base, a, true);
                last = cur;
            }
        }
        for (int k = -1; k <= 1; k += 2)
        {
            var end = at + axis * k;
            l.Line(end - Vector2.up * s * .61f, end + Vector2.up * s * .61f, .14f * s, ink.Fleck, a);
            l.Spot(end + Vector2.up * s * .65f, .11f * s, ink.Core, a);
        }
    }

    /// <summary>身侧画轴随人物呼吸舒卷。</summary>
    internal static void Handscroll(InkLines l, in InkPose p, in Pigment ink) =>
        Ridges(l, p.At + Vector2.up * (1.31f + .09f * Sin(p.Time * 2)), p.Scale * .74f, .88f + .12f * Sin(p.Time * 2), .93f, ink);
    /// <summary>行功时将画轴向两侧展开。</summary>
    internal static void Panorama(InkLines l, in InkPose p, in Pigment ink) =>
        Ridges(l, p.At + Vector2.up * 1.95f, 1.22f, SmoothStep(0, 1, p.Phase * 2.5f), Clamp01((1 - p.Phase) * 4), ink);
}
