using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>外瓣先开，内瓣随后托起人物。瓣根绕椭圆分层，靠镜头的一侧贴近水面。</summary>
    internal static void Lotus(InkLines l, in InkPose p, in Pigment ink)
    {
        var root = p.At - Vector2.up * .49f;
        float t = p.Phase, a = Envelope(t);
        float size = EaseOut(t * 3.2f);
        l.Spot(root, size * 2.1f, ink.Edge, .51f * a, true, .25f);
        for (int ring = 0; ring < 3; ring++)
        {
            int count = 10 - 2 * ring;
            for (int i = 0; i < count; i++)
            {
                float seed = Noise(p.Seed, i + ring * 10);
                float age = t - .05f * seed - .047f * ring;
                if (age <= 0) continue;
                float reach = EaseOut(age * 6) * (.92f + .15f * seed);
                float open = SmoothStep(0, 1, (age - .08f) * 3.2f);
                float curl = Pulse(age, .18f, .26f, .19f);
                float fall = SmoothStep(0, 1, (age - .54f - .09f * seed) * 3.9f);
                float angle = (i + .27f * ring) * (2 * PI / count) + (ring == 1 ? -.48f : .52f) * open;
                float x = Sin(angle), z = Cos(angle);
                bool rear = z > -.12f;
                float radius = .31f + open * (2.14f - .56f * ring) + .19f * curl;
                float lift = 1.93f + .31f * ring - (1.68f - .25f * ring) * open;
                float depth = SmoothStep(0, 1, (z + .34f) / .55f);
                float y = Mathf.Lerp(.27f + z * (.63f - .15f * ring), lift + z * (.33f + .6f * open), depth);
                var origin = root + new Vector2(.18f * x, .15f * z) * reach;
                var tip = new Vector2(x * radius, y + .11f * Sin(10 * age + i)) * reach;
                var fold = new Vector2(x * (.28f - .47f * curl), Mathf.Lerp(-.26f, -.53f * open, depth)) * reach;
                float width = (.22f + .19f * open) * (.7f + .3f * depth) * reach;
                if (fall > 0)
                {
                    // 脱落时瓣根追上瓣尖，轻瓣顺势翻面，离开花托后再下坠。
                    origin += fall * (tip * .66f + new Vector2(.77f * x + .38f * Sin(angle + 5 * fall),
                        3.4f + seed - 3.15f * fall));
                    tip = Vector2.Lerp(tip, Ray(angle + 5 * fall + seed) * .67f, fall);
                    width *= (1 - .42f * fall) * (1 - .76f * Pow(Sin(PI * fall), 2));
                }
                Leaf(l, origin, tip * .5f + fold * (1 - fall), tip, width, ink, a * (1 - fall), rear);
            }
        }
        Glint(l, root, .18f * a, ink, a);
    }

    /// <summary>沿二次曲线分段铺开瓣面，尖端回卷，折线两侧分别保留暗腹和受光面。</summary>
    private static void Leaf(InkLines l, Vector2 root, Vector2 control, Vector2 tip,
        float width, in Pigment ink, float a, bool rear, float facing = 1)
    {
        Vector2 left = root, right = root, vein = root;
        int steps = l.Detail > .5f ? 6 : 3;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            var at = root + 2 * t * (1 - t) * control + t * t * tip;
            var side = Vector2.Perpendicular(at - vein).normalized * (facing * width * Pow(Max(0, Sin(PI * t)), .72f));
            var x = at - side * .76f;
            var y = at + side;
            string shade = t > .66f ? ink.Mid : ink.Base;
            l.Face(left, vein, x, shade, a, rear);
            l.Face(vein, x, at, shade, a, rear);
            l.Face(right, vein, y, ink.Mid, a, rear);
            l.Face(vein, y, at, t > .66f ? ink.Lit : ink.Mid, a, rear);
            l.Line(left, x, .088f, ink.Edge, a, rear);
            l.Line(right, y, .079f, i == steps ? ink.Core : ink.Lit, a, rear);
            if (i > 1) l.Line(vein, at, .074f, ink.Fleck, .64f * a, rear);
            left = x;
            right = y;
            vein = at;
        }
    }

    /// <summary>七柄残兵依次破土，剑格留在脚下，火沿剑脊走向尖端。</summary>
    internal static void Blades(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int i = -3; i <= 3; i++)
        {
            float t = Saturate(p.Phase * 1.3f - Abs(i) * .09f), a = Envelope(t);
            var d = Ray(PI * .5f + .39f * i);
            var s = Vector2.Perpendicular(d);
            var grip = p.At + d * (.77f * a) - Vector2.up * (.32f + .65f * (1 - a));
            var tip = grip + d * ((2.05f - .18f * Abs(i)) * EaseOut(t * 4));
            var shoulder = grip + d * .22f;
            l.Line(grip - d * .45f, grip, .18f, ink.Edge, a, true);
            l.Line(grip - s * .38f, grip + s * .38f, .16f, ink.Edge, a, true);
            l.Line(grip - s * .28f, grip + s * .28f, .078f, ink.Lit, a, true);
            l.Face(grip - s * .17f, grip + s * .17f, tip, ink.Edge, a, true);
            l.Face(shoulder, shoulder + s * .14f, tip, ink.Mid, a, true);
            l.Line(shoulder - s * .11f, tip, .083f, ink.Lit, a, true);
            l.Spot(Vector2.Lerp(shoulder, tip, Repeat(t * 2, 1)), .095f, ink.Core, a, true);
        }
    }

    private delegate void Emblem(InkLines l, Vector2 at, float t, float a, bool rear, in Pigment ink, Vector2 drift);

    /// <summary>前后交错的椭圆轨迹。身后的印记整枚退后，回噬时整圈逐渐收紧。</summary>
    private static void Orbit(InkLines l, in InkPose p, in Pigment ink, Emblem stamp, int count, float turns, bool inward)
    {
        float a = Envelope(p.Phase), r = inward ? 1 - p.Phase * p.Phase : EaseOut(p.Phase * 3);
        for (int i = 0; i < count; i++)
        {
            float theta = PI * 2 * (i / (float)count + turns * p.Phase) + .4f;
            float t = p.Time + i;
            var d = Ray(theta);
            var at = p.At + new Vector2(d.x * 1.84f, .43f + d.y * 1.08f + .19f * Sin(t * 7)) * r;
            var tangent = new Vector2(-d.y * 1.84f, d.x * 1.08f);
            stamp(l, at, t, a, d.y > 0, ink, -tangent * (.61f * turns * r));
        }
    }

    /// <summary>魂火偏向来路，双袖慢半拍，面具朝前探。</summary>
    private static void Mask(InkLines l, Vector2 at, float t, float a, bool rear, in Pigment ink, Vector2 drift)
    {
        float sway = Sin(5 * t);
        var trail = Vector2.ClampMagnitude(drift, 1.18f);
        var neck = at - Vector2.up * .19f;
        var hem = neck + new Vector2(.41f * sway, -1.02f) + trail;
        Taper(l, neck, neck + new Vector2(-.45f * sway, -.66f) + trail * .28f, hem, .53f, ink, a, rear);
        var look = at - trail * .086f;
        for (int side = -1; side <= 1; side += 2)
        {
            var ear = at + new Vector2(.21f * side, .12f);
            var point = ear + new Vector2(.14f * side + .11f * sway, .37f + .11f * Cos(t * 6 + side));
            l.Face(ear - Vector2.right * side * .14f, ear + Vector2.right * side * .1f, point, ink.Edge, a, rear);
            l.Line(ear, point, .083f, ink.Lit, a, rear);
            var cuff = neck + new Vector2(side * .57f + .13f * sway, -.61f + .21f * Cos(5 * t + side));
            Taper(l, neck, neck + new Vector2(.51f * side, -.05f), cuff + trail * .69f, .2f, ink, a, rear, 4);
            l.Spot(hem + new Vector2(side * .13f, -.18f), .065f, ink.Lit, .72f * a, rear);
        }
        l.Spot(at, .36f, ink.Edge, a, rear, 1.18f);
        l.Spot(look, .29f, ink.Base, a, rear, 1.16f);
        l.Face(look + new Vector2(-.28f, .18f), look + new Vector2(.28f, .18f),
            look - Vector2.up * .05f, ink.Lit, a, rear);
        l.Face(look + new Vector2(-.28f, .18f), look + new Vector2(.28f, .18f),
            look + Vector2.up * .41f, ink.Mid, a, rear);
        for (int side = -1; side <= 1; side += 2)
            l.Line(look + new Vector2(side * .085f, -.14f), look + new Vector2(side * .22f, -.06f),
                .086f, ink.Core, a, rear);
        l.Spot(look + Vector2.up * .17f, .07f, ink.Core, a, rear, 1.55f);
    }

    /// <summary>符纸有折角、朱砂篆和一道封印。</summary>
    private static void Seal(InkLines l, Vector2 at, float t, float a, bool rear, in Pigment ink, Vector2 drift = default)
    {
        var d = Ray(PI * .5f + .3f * Sin(t * 4));
        var s = Vector2.Perpendicular(d);
        var top = at + d * .41f;
        var low = at - d * .46f;
        l.Line(top, low, .59f, ink.Edge, a, rear);
        l.Line(top, low, .44f, ink.Lit, a, rear);
        l.Line(top + s * .15f, low + s * .15f, .075f, ink.Core, a, rear);
        l.Line(top - s * .16f, top + s * .16f, .11f, ink.Fleck, a, rear);
        for (int i = 0; i < 3; i++)
        {
            var step = at + d * (.21f - i * .2f);
            l.Line(step + s * .12f, step - s * .12f - d * .08f, .08f, ink.Fleck, a, rear);
        }
        l.Line(top - d * .12f, low, .08f, ink.Fleck, a, rear);
        l.Face(low - s * .21f, low + s * .21f, low + s * .3f - d * .43f, ink.Base, a, rear);
    }

    /// <summary>虫身随转向倾斜，薄翅沿背甲两边拍动，红点指明头部。</summary>
    private static void Wings(InkLines l, Vector2 at, float t, float a, bool rear, in Pigment ink, Vector2 drift = default)
    {
        var axis = new Vector2(-drift.x, .52f - .24f * drift.y).normalized;
        var across = Vector2.Perpendicular(axis);
        float flap = Sin(31 * t);
        float size = .97f + .15f * Cos(3 * t);
        for (int side = -1; side <= 1; side += 2)
        {
            var tip = at + (across * (side * (.45f - .1f * flap * flap)) + axis * (.1f + .32f * flap)) * size;
            l.Face(at, tip, tip - axis * (.18f * size), ink.Core, .88f * a, rear);
            l.Line(at, tip, .076f, ink.Edge, a, rear);
        }
        l.Line(at - axis * .12f, at + axis * .1f, .36f * size, ink.Edge, a, rear);
        l.Line(at - axis * .12f, at + axis * .06f, .21f * size, ink.Lit, a, rear);
        l.Line(at + across * .05f - axis * .11f, at + axis * .08f, .08f, ink.Base, a, rear);
        l.Spot(at + axis * .17f, .093f, ink.Fleck, a, rear);
    }

    internal static void Wraiths(InkLines l, in InkPose p, in Pigment ink) => Orbit(l, p, ink, Mask, 3, .76f, false);
    internal static void Returning(InkLines l, in InkPose p, in Pigment ink) => Orbit(l, p, ink, Mask, 4, -1, true);
    internal static void Talismans(InkLines l, in InkPose p, in Pigment ink) => Orbit(l, p, ink, Seal, 5, .31f, false);
    internal static void Swarm(InkLines l, in InkPose p, in Pigment ink) => Orbit(l, p, ink, Wings, 6, 1.32f, false);

    private static readonly Vector2[] Dipper =
    {
        new(-2.15f, 1.5f), new(-1.62f, .57f), new(-.56f, .88f), new(-.8f, 1.78f),
        new(.08f, 2.16f), new(1.08f, 2.02f), new(2, 1.45f)
    };

    /// <summary>七星逐一亮起，斗柄随最后一枚方孔钱落下。</summary>
    internal static void Constellation(InkLines l, in InkPose p, in Pigment ink)
    {
        var last = p.At;
        float a = Envelope(p.Phase);
        for (int i = 0; i < Dipper.Length; i++)
        {
            float t = Saturate(p.Phase * 2.6f - i * .22f);
            if (t <= 0) break;
            var at = p.At + Dipper[i] * EaseOut(t * 2);
            if (i > 0) l.Line(last, at, .088f, ink.Core, a, true);
            if (i == 3) l.Line(at, p.At + Dipper[0], .088f, ink.Lit, a, true);
            Glint(l, at, .14f + .1f * Sin(PI * t), ink, a);
            last = at;
        }
        var coin = p.At + Vector2.up * (1.26f - SmoothStep(0, 1, (p.Phase - .68f) * 3));
        l.Spot(coin, .46f, ink.Edge, a);
        l.Spot(coin, .4f, ink.Lit, a);
        l.Spot(coin, .31f, ink.Mid, a);
        l.Line(coin - Vector2.up * .06f, coin + Vector2.up * .06f, .23f, ink.Core, a);
        l.Spot(coin, .12f, ink.Edge, a);
    }
}
