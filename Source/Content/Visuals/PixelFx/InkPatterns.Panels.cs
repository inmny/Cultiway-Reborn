using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>护面的横轴始终沿真实地面挡线，纵轴是投影高度，厚度沿面法线。前后两层各自留空。</summary>
internal static partial class InkPatterns
{
    /// <summary>用两片同色三角面组成一段面片。</summary>
    private static void Panel(InkLines l, Vector2 a, Vector2 b, Vector2 c, Vector2 d, string color, float alpha, bool rear)
    {
        l.Face(a, b, c, color, alpha, rear);
        l.Face(c, d, a, color, alpha, rear);
    }

    /// <summary>真实挡面的一小段。两条柱脚、半厚与投影后的竖边分开保留。</summary>
    private readonly struct Bay(Vector2 left, Vector2 right, Vector2 depth, Vector2 up,
        float key, float age, float opacity, int number, int count)
    {
        internal readonly Vector2 A = left, B = right, D = depth, H = up;
        internal readonly float Key = key, Age = age, Alpha = opacity;
        internal readonly int Index = number, Count = count;
        internal Vector2 Mid => (A + B) * .5f;
        internal float Span => (A - B).magnitude;
        internal float Clock => Age * 5 - Index * .81f;
    }

    /// <summary>以挡面的真实半厚确定朝近侧的法线。侧立时仍可画出搭接的两道棱。</summary>
    private static Vector2 HalfDepth(Vector2 across, float radius)
    {
        Vector2 normal = Vector2.Perpendicular(across.normalized);
        return normal * (normal.y > 0 ? -radius : radius);
    }

    /// <summary>几乎沿着屏障看过去时，沿两道真棱分开上下缘。收势时顶沿随原材质一起向下退。</summary>
    internal static InkPattern Standing(InkPattern surface)
    {
        return (InkLines l, in InkPose p, in Pigment c) =>
        {
            if (p.Y.y <= .001f) return;
            float fade = 1 - p.Phase;
            float rise = fade * (2 - fade);
            float side = Mathf.Clamp01(1 - Abs(p.X.normalized.x) * 2.1f);
            var thick = HalfDepth(p.X, Min(p.Scale, p.Y.y * .26f)) * (side * rise * .87f);
            var baseAt = p.At + thick;
            var face = new InkPose(baseAt, p.X, p.Y * rise - thick * 2, p.Time, 0, p.Scale, p.Seed,
                extrusion: thick*2, ground: p.Ground, working: p.Working * fade,
                section: p.Section - thick, tension: p.Tension);
            int start = l.Marks.Count;
            surface(l, face, c);
            if (fade < 1) l.FadeFrom(start, fade);
        };
    }

    /// <summary>只决定单段的材质，不再换算挡面位置和尺寸。</summary>
    private delegate void FinishBay(InkLines lines, in Bay cell, in Pigment ink);

    /// <summary>先取真实底面，再由远及近铺开。顶沿跨越前后两边，侧视时仍能看见端面。</summary>
    private static void Screen(InkLines l, in InkPose p, in Pigment ink, FinishBay finish,
        float spacing, float body, float cap)
    {
        float alpha = 1 - p.Phase;
        if (alpha < .01f || p.Y.y <= .001f) return;
        Vector2 x = p.X.y > 0 ? -p.X : p.X;
        Vector2 d = HalfDepth(x, p.Scale);
        int n = Clamp(CeilToInt(2 * x.magnitude / spacing), 5, 44);
        Vector2 up = p.Y * (alpha * (2 - alpha));
        Vector2 left = p.At - x;
        for (int i = 0; i < n; i++)
        {
            Vector2 right = p.At + x * (2f * (i + 1) / n - 1);
            var cell = new Bay(left, right, d, up, Noise(p.Seed, i), p.Time, alpha, i, n);
            float offset = cell.Mid.y - p.At.y;
            l.Part(offset);
            Panel(l, left - d, right - d, right + d, left + d, ink.Edge, .23f * alpha, false);
            Vector2 a = left + up, b = right + up;
            if (cap > 0)
            {
                l.Part(offset - d.y);
                Panel(l, a - d, b - d, b + d, a + d, ink.Lit, cap * alpha, false);
                l.Line(a - d, b - d, .086f, ink.Fleck, cap * alpha);
            }
            l.Part(offset + d.y);
            if (body > 0)
            {
                Panel(l, left + d, right + d, b + d, a + d, ink.Base, body * alpha, false);
                if (i == n - 1 || i == 0 && Abs(x.y) < .01f)
                {
                    var edge = i == 0 ? left : right;
                    Panel(l, edge - d, edge + d, edge + up + d, edge + up - d, ink.Mid, .71f * alpha, false);
                    l.Line(edge - d, edge + up - d, .1f, ink.Edge, .8f * alpha);
                    l.Line(edge + d, edge + up + d, .09f, ink.Lit, alpha);
                }
            }
            finish(l, cell, ink);
            left = right;
        }
    }

    /// <summary>冰柱的切顶交错，棱线在裂隙处折断，亮面固定朝左上。</summary>
    internal static void CrystalWall(InkLines l, in InkPose p, in Pigment ink) =>
        Screen(l, p, ink, IceFacet, .76f, .45f, .22f);

    private static void IceFacet(InkLines l, in Bay b, in Pigment c)
    {
        float a = b.Alpha;
        var foot = b.Mid + b.D;
        var crown = b.Mid + b.H * (.82f + .28f * b.Key);
        var cut = b.A + b.D + b.H * (.57f + .31f * b.Key);
        var corner = b.B + b.D + b.H * (.89f - .22f * b.Key);
        var rim = crown - b.D * (.8f + .56f * b.Key);
        var peak = crown + b.D * (.2f + .62f * b.Key);
        l.Face(b.A + b.D, cut, peak, c.Mid, .73f * a);
        l.Face(foot, peak, corner, c.Edge, .48f * a);
        Panel(l, cut, rim, corner, peak, c.Lit, .88f * a, false);
        l.Line(cut, rim, .103f, c.Fleck, a);
        l.Line(rim, corner, .082f, c.Core, a);
        l.Line(cut, Vector2.Lerp(peak, foot, .71f), .086f, c.Lit, .77f * a);
        l.Line(b.A + b.D, b.B + b.D, .135f, c.Edge, a);
        if (l.Detail < .27f) return;
        float flash = Pow(.5f + .5f * Sin(b.Clock), 6);
        var frost = Vector2.Lerp(foot, peak, .52f);
        l.Line(frost, peak, .106f, c.Fleck, a * flash);
        l.Line(frost, Vector2.Lerp(cut, b.A + b.D, .61f), .075f, c.Core, .56f * a);
        l.Spot(peak, .093f, c.Fleck, flash * a);
    }

    /// <summary>水从浪头翻过来，泡沫卷到近侧落下。相邻两段共享同一个波峰。</summary>
    internal static void Cascade(InkLines l, in InkPose p, in Pigment ink) =>
        Screen(l, p, ink, Curtain, .49f, .32f, 0);

    private static void Curtain(InkLines l, in Bay b, in Pigment c)
    {
        float a = b.Alpha, clock = b.Clock;
        float CrestAt(float t) => .94f + .076f * Sin(t) + .037f * Sin(t * 2.7f);
        var u = b.A + b.H * CrestAt(clock) + b.D * (.22f * Sin(clock));
        var v = b.B + b.H * CrestAt(clock - .81f) + b.D * (.22f * Sin(clock - .81f));
        Panel(l, u - b.D, v - b.D, v + b.D, u + b.D, c.Mid, .85f * a, false);
        l.Line(u - b.D, v - b.D, .12f, c.Lit, .81f * a);
        l.Line(u + b.D, v + b.D, .133f, c.Fleck, a);
        var crest = (u + v) * .5f;
        float drop = Repeat(b.Age * (1.3f + .64f * b.Key) + b.Key, 1);
        var foot = b.Mid + b.D * (1 + .45f * b.Key);
        var turn = Vector2.Lerp(crest, foot, drop * drop) + b.D * (1 - drop * drop);
        l.Face(u + b.D, v + b.D, foot, c.Mid, .58f * a);
        l.Line(turn, Vector2.Lerp(turn, foot, .24f), .11f, c.Core, a * (.62f + .36f * b.Key));
        l.Spot(foot, .24f, c.Lit, .82f * a, false, .41f);
        if (l.Detail > .25f)
        {
            l.Spot(foot + b.D * drop + Vector2.up * (drop * (1 - drop) * 1.46f), .077f, c.Fleck, a * (1 - drop));
            float foam = .5f + .5f * Cos(clock);
            l.Spot(crest - b.D * .38f, .11f + .14f * foam, c.Fleck, a * foam, false, .6f);
            l.Spot(crest + Vector2.up * (.34f * drop), .1f * b.Key, c.Core, a * (1 - drop));
            l.Line(foot, foot + b.D * (.76f * drop), .09f, c.Core, a * (1 - drop));
        }
    }

    /// <summary>火脚连成一线，焰身错拍弯折，亮芯从炭红的背焰内抽起。</summary>
    internal static void EmberWall(InkLines l, in InkPose p, in Pigment ink) =>
        Screen(l, p, ink, Tongue, .45f, 0, 0);

    private static void Tongue(InkLines l, in Bay b, in Pigment c)
    {
        float a = b.Alpha, t = b.Age * (8.2f + 3.4f * b.Key) - b.Index * .79f + b.Key * 4;
        var drift = (b.B - b.A) * .54f + b.D * .76f;
        var root = b.Mid + b.D * .36f;
        var tip = b.Mid + b.H * (.68f + .2f * b.Key + .16f * Sin(t) + .11f * Sin(2.31f * t)) + drift * Sin(t - 1);
        var waist = Vector2.Lerp(root, tip, .48f) + drift * (.65f * Sin(t));
        l.Line(b.A, b.B, b.D.magnitude * 1.72f, c.Edge, a);
        l.Line(root, waist, b.Span * 1.33f, c.Base, a);
        l.Face(b.A - b.D, waist, tip, c.Mid, .87f * a);
        l.Face(b.B + b.D, tip, waist, c.Lit, .93f * a);
        l.Between(ArtTiles.Fire, waist, tip, b.Span * 1.39f, .94f * a);
        l.Between(ArtTiles.Fire, root, waist + b.H * .18f, b.Span * 1.19f, a);
        l.Line(root, Vector2.Lerp(root, waist, .63f + .33f * Cos(t)), .115f, c.Core, a);
        if (l.Detail <= .29f) return;
        float flake = Repeat(b.Age * 1.68f + b.Key, 1);
        l.Spot(tip + drift * Cos(t) + Vector2.up * (.67f * flake), .084f, c.Fleck, a * (1 - flake));
    }

    /// <summary>回风障的亮丝从远沿绕向近沿，卷起的叶片沿涡心翻转。</summary>
    internal static void GustWall(InkLines l, in InkPose p, in Pigment ink) =>
        Screen(l, p, ink, Curl, .54f, .1f, .13f);

    private static void Curl(InkLines l, in Bay b, in Pigment c)
    {
        float t = b.Age * 10.7f - b.Index * .56f;
        for (int j = 0; j < 4; j++)
        {
            float theta = t + j * PI * .5f;
            var u = b.A + b.H * (.5f + .45f * Sin(theta)) + b.D * Cos(theta);
            float next = theta - .56f;
            var v = b.B + b.H * (.5f + .45f * Sin(next)) + b.D * Cos(next);
            float strength = .51f + .35f * Cos(theta);
            var tint = j % 2 == 0 ? c.Lit : c.Fleck;
            var height = b.H * (.054f * (1 + Cos(theta)));
            l.Line(u, v, .098f, tint, strength * b.Alpha);
            l.Face(u, v, u - height, c.Mid, .6f * strength * b.Alpha);
            l.Face(v, u - height, v - height, c.Mid, .44f * strength * b.Alpha);
            if (j == 0 && l.Detail > .26f)
            {
                var mid = (u + v) * .5f;
                var leaf = Vector2.Perpendicular(v - u).normalized * (.13f * Sin(theta));
                l.Face(u, mid + leaf, v, "#bce885", b.Alpha);
                l.Face(u, mid - leaf, v, c.Base, b.Alpha);
            }
        }
    }

    /// <summary>灵幕以双沿接住透光菱格，金玉扣沿受力脉络依次明灭。</summary>
    internal static void Lattice(InkLines l, in InkPose p, in Pigment ink) =>
        Screen(l, p, ink, Knotwork, 1.53f, .18f, .37f);

    private static void Knotwork(InkLines l, in Bay b, in Pigment c)
    {
        float a = b.Alpha, wave = Pow(.5f + .5f * Cos(b.Clock), 4);
        var u = b.A + b.D;
        var v = b.B + b.D;
        var m = (u + v) * .5f;
        l.Line(u, v, .14f, c.Edge, a);
        l.Line(u + b.H, v + b.H, .11f, c.Lit, a);
        int n = Clamp(RoundToInt(b.H.y / 2), 1, 6);
        for (int j = 0; j < n; j++)
        {
            var rise = b.H / n;
            var bottom = m + rise * j;
            var top = bottom + rise;
            var left = u + rise * (j + .5f);
            var right = v + rise * (j + .5f);
            float glow = a * (.31f + .51f * wave);
            l.Line(bottom, left, .082f, c.Mid, glow);
            l.Line(bottom, right, .082f, c.Fleck, glow);
            l.Line(top, right, .082f, c.Lit, glow);
            l.Line(top, left, .082f, c.Core, glow);
            l.Spot(bottom, .093f, c.Core, glow);
        }
        // 由侧面看，缠绳从一侧翻到另一侧。符结顺着顶沿传力，不把遮挡范围画宽。
        float tilt = Abs((b.B - b.A).normalized.y);
        var crown = b.Mid + b.H;
        if (tilt > .18f)
        {
            var first = b.A + b.H;
            var last = b.B + b.H;
            var d = b.D * .92f;
            float glow = a * tilt;
            l.Part(crown.y - b.H.y - l.Ground);
            l.Line(first - d, last + d, .14f, c.Base, glow);
            l.Line(first + d, last - d, .101f, c.Lit, glow);
            l.Line(first, crown, .087f, c.Fleck, glow);
            if (b.Index == b.Count - 1)
            {
                for (int j=0; j<n; j++)
                {
                    var rise = b.H / n;
                    var q = b.B + rise * j;
                    l.Line(q-d, q+rise+d, .138f, c.Edge, glow);
                    l.Line(q+d, q+rise-d, .091f, c.Core, glow);
                }
            }
        }
        l.Picture(ArtTiles.JadeKnot, crown + b.D * (1-tilt), .27f + .19f * wave + .22f * tilt, 0, a);
        if (b.Index == 0 || b.Index == b.Count - 1)
        {
            var end = b.Index == 0 ? u : v;
            l.Line(end, end + b.H, .18f, "#ce9145", a);
            l.Line(end, end + b.H, .086f, "#ffe294", a);
            l.Picture(ArtTiles.BronzeFinial, end + b.H, .76f, 0, a);
        }
    }
}
